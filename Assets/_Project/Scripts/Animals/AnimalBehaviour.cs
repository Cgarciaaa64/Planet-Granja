using System;
using System.Collections.Generic;
using ImperioAnimal.Construction;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>
    /// Decide qué hace cada animal y lo ejecuta. <see cref="Advance"/> acepta cualquier duración: encadena
    /// tantas actividades como quepan, de modo que un animal lejano vive lo mismo que uno cercano.
    /// </summary>
    sealed class AnimalBehaviour
    {
        const float Full = 0.97f;
        const float ReachForFacilities = 60f;
        const float RetrySeconds = 15f;
        public const float CourtSeconds = 11f;
        const float NurseSeconds = 12f;
        /// <summary>Hasta dónde busca pareja una hembra o madre una cría.</summary>
        public const float ReachForPartners = 60f;

        readonly INavigation _navigation;
        readonly FacilityRegistry _facilities;
        readonly Func<Vector2, bool> _hasGrass;
        readonly IReadOnlyList<Animal> _herd;
        readonly List<Vector3> _crowd = new List<Vector3>();
        readonly List<FacilitySlot> _candidates = new List<FacilitySlot>();
        readonly List<Animal> _partners = new List<Animal>();

        /// <summary>Madres que han cumplido la gestación; los partos se atienden al terminar el recorrido del rebaño.</summary>
        public readonly List<Animal> Due = new List<Animal>();

        double _now;

        public AnimalBehaviour(INavigation navigation, FacilityRegistry facilities, Func<Vector2, bool> hasGrass, IReadOnlyList<Animal> herd)
        {
            _navigation = navigation;
            _facilities = facilities;
            _hasGrass = hasGrass;
            _herd = herd;
        }

        public void Advance(Animal a, float seconds, double now)
        {
            _now = now;
            float days = seconds / (SimulationClock.SecondsPerHour * 24f);
            a.ageDays += days;
            if (a.Definition.growthPerDay > 0f)
                a.weight = Mathf.Min(a.Definition.adultWeight.y, a.weight + a.Definition.growthPerDay * VitalsModel.ProductionQuality(a.vitals) * days);
            AdvanceBreeding(a, days);
            if (a.Activity == Activity.Walking && a.PathVersion != _navigation.Version)
                Replan(a);

            bool fine = seconds <= 0.5f;
            for (int guard = 0; seconds > 0.0001f && guard < 64; guard++)
            {
                float slice = Mathf.Min(seconds, TimeLeft(a));
                if (a.Activity == Activity.Walking)
                {
                    if (fine && MustWait(a, slice))
                    {
                        a.Speed = 0f;
                        Live(a, slice, Activity.Standing);
                    }
                    else
                    {
                        Live(a, slice, Activity.Walking);
                        Walk(a, slice, fine);
                    }
                }
                else
                {
                    a.Speed = 0f;
                    a.heading = Mathf.MoveTowardsAngle(a.heading, a.TargetHeading, a.Definition.turnSpeed * slice);
                    Live(a, slice, a.Activity);
                    a.Remaining -= slice;
                }
                seconds -= slice;
                if (IsFinished(a))
                    Continue(a);
            }
        }

        /// <summary>Interrumpe lo que hace para que vuelva a decidir.</summary>
        public void Interrupt(Animal a)
        {
            Release(a);
            LeaveCompanion(a);
            a.Path.Clear();
            Do(a, Activity.Standing, a.NextRandom(0.3f, 1.5f));
        }

        public void LieDown(Animal a, float seconds)
        {
            Interrupt(a);
            Do(a, Activity.Lying, seconds);
        }

        public void Release(Animal a)
        {
            if (a.Slot != null && a.Slot.Occupant == a.id)
                a.Slot.Occupant = 0;
            a.Slot = null;
        }

        // ---- Vivir: necesidades y consumo ----

        static VitalRates RatesFor(SpeciesDefinition s, Activity activity) => activity switch
        {
            Activity.Eating => new VitalRates(s.feederGain, -s.waterLoss, -s.energyLoss),
            Activity.Grazing => new VitalRates(s.grazeGain, -s.waterLoss, -s.energyLoss),
            Activity.Drinking => new VitalRates(-s.foodLoss, s.drinkGain, -s.energyLoss),
            Activity.Lying => new VitalRates(-s.foodLoss, -s.waterLoss * 0.7f, s.restGain),
            Activity.Walking => new VitalRates(-s.foodLoss, -s.waterLoss, -s.walkEnergyLoss),
            Activity.Nursing => new VitalRates(s.drinkGain, s.drinkGain, -s.energyLoss),
            _ => new VitalRates(-s.foodLoss, -s.waterLoss, -s.energyLoss),
        };

        void Live(Animal a, float seconds, Activity activity)
        {
            float hours = seconds / SimulationClock.SecondsPerHour;
            VitalsModel.Advance(ref a.vitals, a.Definition, RatesFor(a.Definition, activity), hours, a.Productivity);
            // Una cría come en proporción a su tamaño.
            float appetite = Mathf.Lerp(0.25f, 1f, a.Growth);
            if (activity == Activity.Eating)
                _facilities.Consume(a.Slot.Facility.Id, a.Definition.feederGain * hours * a.Definition.foodCapacity * appetite);
            else if (activity == Activity.Drinking)
                _facilities.Consume(a.Slot.Facility.Id, a.Definition.drinkGain * hours * a.Definition.waterCapacity * appetite);
        }

        float TimeLeft(Animal a)
        {
            SpeciesDefinition s = a.Definition;
            switch (a.Activity)
            {
                case Activity.Walking:
                    return Mathf.Max(0.01f, PathLeft(a) / SpeedOf(a));
                case Activity.Eating:
                    return UntilFull(a, a.vitals.food, s.feederGain, s.foodCapacity);
                case Activity.Drinking:
                    return UntilFull(a, a.vitals.water, s.drinkGain, s.waterCapacity);
                default:
                    return Mathf.Max(0.01f, a.Remaining);
            }
        }

        float UntilFull(Animal a, float level, float gain, float capacity)
        {
            float hours = Mathf.Min((Full - level) / gain, _facilities.AmountIn(a.Slot.Facility.Id) / (gain * capacity));
            return Mathf.Max(0.01f, hours * SimulationClock.SecondsPerHour);
        }

        bool IsFinished(Animal a) => a.Activity switch
        {
            Activity.Walking => a.PathIndex >= a.Path.Count,
            Activity.Eating => a.vitals.food >= Full - 0.001f || _facilities.AmountIn(a.Slot.Facility.Id) <= 0.001f,
            Activity.Drinking => a.vitals.water >= Full - 0.001f || _facilities.AmountIn(a.Slot.Facility.Id) <= 0.001f,
            _ => a.Remaining <= 0.0001f,
        };

        // ---- Caminar ----

        /// <summary>Débil o hambrienta camina más despacio.</summary>
        static float SpeedOf(Animal a) => a.Definition.walkSpeed * Mathf.Lerp(0.5f, 1f, Mathf.Min(a.vitals.health, a.vitals.energy * 3f)) * Mathf.Sqrt(Mathf.Min(1f, a.Scale));

        static float PathLeft(Animal a)
        {
            float length = 0f;
            Vector2 previous = a.position;
            for (int i = a.PathIndex; i < a.Path.Count; i++)
            {
                length += Vector2.Distance(previous, a.Path[i]);
                previous = a.Path[i];
            }
            return length;
        }

        static void Walk(Animal a, float seconds, bool fine)
        {
            float speed = SpeedOf(a), distance = speed * seconds;
            if (fine && a.PathIndex < a.Path.Count)
            {
                float wanted = HeadingTo(a.position, a.Path[a.PathIndex], a.heading);
                a.heading = Mathf.MoveTowardsAngle(a.heading, wanted, a.Definition.turnSpeed * seconds);
                // En las curvas cerradas gira casi en el sitio en lugar de andar de lado.
                float facing = 1f - Mathf.Clamp01((Mathf.Abs(Mathf.DeltaAngle(a.heading, wanted)) - 15f) / 50f);
                distance *= Mathf.Max(0.06f, facing);
                speed *= Mathf.Max(0.06f, facing);
            }
            a.Speed = speed;
            while (distance > 0f && a.PathIndex < a.Path.Count)
            {
                Vector2 target = a.Path[a.PathIndex];
                float gap = Vector2.Distance(a.position, target);
                if (gap <= distance + 0.001f)
                {
                    if (!fine && gap > 0.05f)
                        a.heading = HeadingTo(a.position, target, a.heading);
                    a.position = target;
                    a.PathIndex++;
                    distance -= gap;
                }
                else
                {
                    if (!fine)
                        a.heading = HeadingTo(a.position, target, a.heading);
                    a.position = Vector2.MoveTowards(a.position, target, distance);
                    distance = 0f;
                }
            }
        }

        /// <summary>Espera un momento si otra vaca le corta el paso; si no se aparta, la rodea.</summary>
        bool MustWait(Animal a, float seconds)
        {
            if (a.IgnoreOthersFor > 0f)
            {
                a.IgnoreOthersFor -= seconds;
                return false;
            }
            if (a.PathIndex >= a.Path.Count)
                return false;
            Vector2 forward = (a.Path[a.PathIndex] - a.position).normalized;
            bool blocked = false;
            foreach (Animal other in _herd)
            {
                Vector2 offset = other.position - a.position;
                // Si las dos caminan, cede la de identificador mayor: así nunca esperan ambas.
                if (other != a && offset.sqrMagnitude < Square((a.Definition.bodyRadius + other.Definition.bodyRadius) * 0.8f) && Vector2.Dot(offset.normalized, forward) > 0.6f && (other.Activity != Activity.Walking || other.id < a.id))
                    blocked = true;
            }
            if (!blocked)
            {
                a.Waited = 0f;
                return false;
            }
            a.Waited += seconds;
            if (a.Waited < 2f)
                return true;
            a.Waited = 0f;
            a.IgnoreOthersFor = 4f;
            Replan(a);
            return a.Activity != Activity.Walking;
        }

        void Replan(Animal a)
        {
            if (a.Path.Count > 0 && FindPath(a, a.Goal))
                return;
            Interrupt(a);
        }

        bool FindPath(Animal a, Vector2 target)
        {
            _crowd.Clear();
            foreach (Animal other in _herd)
            {
                if (other != a && other.Activity != Activity.Walking && (other.position - target).sqrMagnitude > Square(other.Definition.bodyRadius))
                    _crowd.Add(new Vector3(other.position.x, other.position.y, other.Definition.bodyRadius));
            }
            bool found = _navigation.TryFindPath(a.position, target, _crowd, a.Path);
            a.PathIndex = 0;
            a.PathVersion = _navigation.Version;
            a.Goal = target;
            if (found && a.Slot != null)
                a.Path.Add(a.Slot.StandFor(a.Definition));
            return found;
        }

        static float Square(float value) => value * value;

        static float HeadingTo(Vector2 from, Vector2 to, float fallback)
        {
            Vector2 offset = to - from;
            return offset.sqrMagnitude < 0.0004f ? fallback : Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
        }

        // ---- Decidir ----

        static void Do(Animal a, Activity activity, float seconds)
        {
            a.Activity = activity;
            a.Remaining = seconds;
            a.TargetHeading = a.Slot != null ? a.Slot.Heading : a.heading;
        }

        /// <summary>Camina hasta un punto y después hace otra cosa.</summary>
        bool GoAndThen(Animal a, Vector2 target, Activity next, float seconds)
        {
            if (!FindPath(a, target))
                return false;
            a.Activity = Activity.Walking;
            a.Next = next;
            a.NextDuration = seconds;
            a.Waited = 0f;
            return true;
        }

        void Continue(Animal a)
        {
            if (a.Activity == Activity.Walking)
            {
                a.Path.Clear();
                if (a.Next == Activity.Courting)
                    BeginCourtship(a);
                else if (a.Next == Activity.Nursing)
                    BeginNursing(a);
                else
                    Do(a, a.Next, a.NextDuration);
                return;
            }
            // Al terminar de comer, beber o descansar, una pausa: los animales no encadenan tareas como máquinas.
            if (a.Activity == Activity.Courting)
                FinishCourtship(a);
            a.Companion = 0;
            bool busy = a.Activity == Activity.Courting || a.Activity == Activity.Nursing || a.Activity == Activity.Eating || a.Activity == Activity.Drinking || a.Activity == Activity.Lying;
            Release(a);
            if (busy)
                Do(a, Activity.Standing, a.NextRandom(2f, 6f));
            else
                Decide(a);
        }

        void Decide(Animal a)
        {
            SpeciesDefinition s = a.Definition;
            float water = a.vitals.water / s.seekWaterBelow, food = a.vitals.food / s.seekFoodBelow, energy = a.vitals.energy / s.seekRestBelow;

            if (Mathf.Min(water, food) < 1f && a.IsNursling && GoToMother(a))
                return;

            // La necesidad más urgente primero; si no hay forma de cubrirla, la siguiente.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                float lowest = Mathf.Min(water, food, energy);
                if (lowest >= 1f)
                    break;
                if (lowest == water)
                {
                    if (GoToFacility(a, FacilityKind.Drinker, Activity.Drinking, 0f))
                        return;
                    water = float.PositiveInfinity;
                }
                else if (lowest == food)
                {
                    if (GoToFacility(a, FacilityKind.Feeder, Activity.Eating, 0f) || Graze(a))
                        return;
                    food = float.PositiveInfinity;
                }
                else
                {
                    Rest(a, (0.95f - a.vitals.energy) / s.restGain * SimulationClock.SecondsPerHour);
                    return;
                }
            }

            if (a.inSeason && GoToPartner(a))
                return;

            float whim = a.NextRandom();
            if (whim < 0.5f && a.vitals.food < 0.98f && Graze(a))
                return;
            if (whim < 0.72f && TryFindSpot(a, 5f, 18f, false, out Vector2 spot) && GoAndThen(a, spot, Activity.Standing, a.NextRandom(4f, 14f)))
                return;
            if (whim > 0.92f)
                Rest(a, a.NextRandom(30f, 80f));
            else
                Do(a, Activity.Standing, a.NextRandom(5f, 16f));
        }

        // ---- Criar ----

        Animal Find(int id)
        {
            if (id == 0)
                return null;
            foreach (Animal other in _herd)
            {
                if (other.id == id)
                    return other;
            }
            return null;
        }

        void AdvanceBreeding(Animal a, float days)
        {
            a.restLeft = Mathf.Max(0f, a.restLeft - days);
            if (!a.IsPregnant)
                return;
            a.gestationLeft -= days;
            if (a.gestationLeft <= 0f)
            {
                a.gestationLeft = 0f;
                Due.Add(a);
            }
        }

        public static bool CanFather(Animal male, Animal female) =>
            male.Definition == female.Definition && !male.female && male.IsAdult && male.vitals.health >= 0.5f
            && (male.position - female.position).sqrMagnitude < ReachForPartners * ReachForPartners;

        /// <summary>La hembra premiada va al encuentro del macho más próximo al que pueda llegar.</summary>
        bool GoToPartner(Animal a)
        {
            if (_now < a.RetryPartnerAt)
                return false;
            _partners.Clear();
            foreach (Animal other in _herd)
            {
                bool free = other.Companion == 0 && other.Slot == null && (other.Activity == Activity.Standing || other.Activity == Activity.Grazing || other.Activity == Activity.Walking);
                if (free && CanFather(other, a))
                    _partners.Add(other);
            }
            bool anyBusy = _partners.Count == 0;
            _partners.Sort((x, y) => (x.position - a.position).sqrMagnitude.CompareTo((y.position - a.position).sqrMagnitude));
            for (int i = 0; i < _partners.Count && i < 3; i++)
            {
                Animal male = _partners[i];
                if (!TryFindMeetingPoint(a, male, out Vector2 spot) || !GoAndThen(a, spot, Activity.Courting, CourtSeconds))
                    continue;
                // Él la espera quieto el tiempo que ella tarde en llegar.
                float wait = PathLeft(a) / SpeedOf(a) * 2f + 15f;
                male.Path.Clear();
                Do(male, Activity.Standing, wait);
                male.Companion = a.id;
                a.Companion = male.id;
                a.RetryPartnerAt = 0.0;
                return true;
            }
            // Si solo estaban ocupados, vuelve a mirar pronto y no se da por inalcanzable.
            a.RetryPartnerAt = anyBusy ? 0.0 : _now + RetrySeconds;
            return false;
        }

        bool TryFindMeetingPoint(Animal female, Animal male, out Vector2 spot)
        {
            float gap = (female.Definition.noseReach * female.Scale + male.Definition.noseReach * male.Scale) * 0.96f;
            for (int i = 0; i < 8; i++)
            {
                // Primero de frente; después, girando a uno y otro lado.
                float angle = (male.heading + (i + 1) / 2 * 45f * (i % 2 == 0 ? 1f : -1f)) * Mathf.Deg2Rad;
                spot = male.position + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * gap;
                if (_navigation.IsWalkable(spot))
                    return true;
            }
            spot = default;
            return false;
        }

        void BeginCourtship(Animal female)
        {
            Animal male = Find(female.Companion);
            float reach = (female.Definition.noseReach + female.Definition.bodyRadius) * 2.2f;
            if (male == null || male.Companion != female.id || (male.position - female.position).magnitude > reach)
            {
                LeaveCompanion(female);
                Do(female, Activity.Standing, 2f);
                return;
            }
            Do(female, Activity.Courting, CourtSeconds);
            Do(male, Activity.Courting, CourtSeconds + 0.5f);
            female.TargetHeading = HeadingTo(female.position, male.position, female.heading);
            male.TargetHeading = HeadingTo(male.position, female.position, male.heading);
        }

        static void FinishCourtship(Animal a)
        {
            if (!a.female || !a.inSeason || a.Companion == 0)
                return;
            SpeciesDefinition s = a.Definition;
            a.inSeason = false;
            a.mate = a.Companion;
            a.gestationLeft = s.gestationDays;
            a.expected = s.litter.x + Mathf.Min(s.litter.y - s.litter.x, (int)(a.NextRandom() * (s.litter.y - s.litter.x + 1)));
        }

        /// <summary>Si uno de los dos se va, el otro deja de esperar.</summary>
        public void LeaveCompanion(Animal a)
        {
            Animal other = Find(a.Companion);
            a.Companion = 0;
            if (other == null || other.Companion != a.id)
                return;
            other.Companion = 0;
            other.Path.Clear();
            Do(other, Activity.Standing, 1f);
        }

        bool GoToMother(Animal a)
        {
            if (_now < a.RetryNursingAt)
                return false;
            Animal nurse = Find(a.mother);
            if (nurse == null)
            {
                // Huérfana: la acepta cualquier hembra adulta de la especie.
                foreach (Animal other in _herd)
                {
                    if (other.Definition == a.Definition && other.female && other.IsAdult && (nurse == null || (other.position - a.position).sqrMagnitude < (nurse.position - a.position).sqrMagnitude))
                        nurse = other;
                }
            }
            a.RetryNursingAt = _now + 5.0;
            if (nurse == null || (nurse.position - a.position).sqrMagnitude > ReachForPartners * ReachForPartners)
                return false;
            float radians = nurse.heading * Mathf.Deg2Rad, radius = nurse.Definition.bodyRadius;
            var forward = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            var side = new Vector2(forward.y, -forward.x);
            foreach (int hand in new[] { a.id % 2 == 0 ? 1 : -1, a.id % 2 == 0 ? -1 : 1 })
            {
                Vector2 spot = nurse.position - forward * (radius * 0.3f) + side * (hand * radius * 0.85f);
                if (!_navigation.IsWalkable(spot) || !GoAndThen(a, spot, Activity.Nursing, NurseSeconds))
                    continue;
                a.Companion = nurse.id;
                return true;
            }
            return false;
        }

        void BeginNursing(Animal a)
        {
            Animal nurse = Find(a.Companion);
            a.Companion = 0;
            a.RetryNursingAt = 0.0;
            if (nurse == null || (nurse.position - a.position).magnitude > nurse.Definition.bodyRadius * 1.8f)
            {
                Do(a, Activity.Standing, 0.5f); // Se ha movido: lo intenta otra vez.
                return;
            }
            Do(a, Activity.Nursing, NurseSeconds);
            a.TargetHeading = HeadingTo(a.position, nurse.position, a.heading);
            // La madre se queda quieta si no estaba haciendo algo importante.
            if (nurse.Companion == 0 && nurse.Slot == null && (nurse.Activity == Activity.Standing || nurse.Activity == Activity.Grazing))
                nurse.Remaining = Mathf.Max(nurse.Remaining, NurseSeconds);
        }

        bool Graze(Animal a)
        {
            float bites = a.NextRandom(9f, 24f);
            return TryFindSpot(a, 1.2f, 7f, true, out Vector2 spot) && GoAndThen(a, spot, Activity.Grazing, bites);
        }

        void Rest(Animal a, float seconds)
        {
            if (a.NextRandom() < 0.6f && GoToFacility(a, FacilityKind.Shelter, Activity.Lying, seconds))
                return;
            if (_navigation.HasClearance(a.position, ClearanceOf(a)) && IsRoomy(a, a.position))
                Do(a, Activity.Lying, seconds);
            else if (!TryFindSpot(a, 2f, 12f, false, out Vector2 spot) || !GoAndThen(a, spot, Activity.Lying, seconds))
                Do(a, Activity.Lying, seconds);
        }

        bool GoToFacility(Animal a, FacilityKind kind, Activity activity, float seconds)
        {
            if (_now < a.RetryFacilityAt && kind != FacilityKind.Shelter)
                return false;
            _candidates.Clear();
            foreach (Facility facility in _facilities.All)
            {
                if (facility.Kind != kind || !facility.Serves(a.Definition) || (facility.Center - a.position).sqrMagnitude > ReachForFacilities * ReachForFacilities)
                    continue;
                if (facility.Capacity > 0f && _facilities.AmountIn(facility.Id) < 1f)
                    continue;
                foreach (FacilitySlot slot in facility.Slots)
                {
                    if (slot.Occupant == 0 && _navigation.IsWalkable(slot.ApproachFor(a.Definition)))
                        _candidates.Add(slot);
                }
            }
            Vector2 from = a.position;
            _candidates.Sort((x, y) => (x.Edge - from).sqrMagnitude.CompareTo((y.Edge - from).sqrMagnitude));
            // Pocos intentos: cada búsqueda sin salida recorre todo el recinto.
            for (int i = 0; i < _candidates.Count && i < 5; i++)
            {
                a.Slot = _candidates[i];
                if (GoAndThen(a, a.Slot.ApproachFor(a.Definition), activity, seconds))
                {
                    a.Slot.Occupant = a.id;
                    return true;
                }
                a.Slot = null;
            }
            a.RetryFacilityAt = _now + RetrySeconds;
            return false;
        }

        bool TryFindSpot(Animal a, float min, float max, bool grass, out Vector2 spot)
        {
            Vector2 pull = HerdPull(a);
            // Una gallina no da paseos de vaca.
            float size = Mathf.Lerp(0.45f, 1f, a.Definition.bodyRadius / 1.3f);
            min *= size;
            max *= size;
            for (int i = 0; i < 14; i++)
            {
                float angle = a.heading * Mathf.Deg2Rad + (a.NextRandom() - 0.5f) * (i < 6 ? 3f : 6.28f), distance = a.NextRandom(min, max);
                spot = a.position + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * distance + pull;
                if (_navigation.HasClearance(spot, ClearanceOf(a)) && (!grass || _hasGrass(spot)) && IsRoomy(a, spot))
                    return true;
            }
            spot = default;
            return false;
        }

        /// <summary>Son animales de rebaño: si se alejan demasiado del grupo, tienden a volver.</summary>
        Vector2 HerdPull(Animal a)
        {
            // Las crías no se separan de su madre.
            if (!a.IsAdult && Find(a.mother) is Animal mother)
            {
                Vector2 away = mother.position - a.position;
                float near = a.Definition.bodyRadius * 3f;
                return away.magnitude < near ? Vector2.zero : Vector2.ClampMagnitude(away, 10f);
            }
            Vector2 sum = Vector2.zero;
            int count = 0;
            foreach (Animal other in _herd)
            {
                if (other == a || other.Definition != a.Definition || (other.position - a.position).sqrMagnitude > 80f * 80f)
                    continue;
                sum += other.position;
                count++;
            }
            if (count == 0)
                return Vector2.zero;
            Vector2 offset = sum / count - a.position;
            return offset.magnitude < 14f ? Vector2.zero : offset.normalized * 4f;
        }

        static float ClearanceOf(Animal a) => Mathf.Max(0.35f, a.Definition.bodyRadius * 0.85f);

        bool IsRoomy(Animal a, Vector2 spot)
        {
            foreach (Animal other in _herd)
            {
                if (other == a)
                    continue;
                Vector2 busy = other.Activity == Activity.Walking && other.Path.Count > 0 ? other.Path[^1] : other.position;
                if ((busy - spot).sqrMagnitude < Square(a.Definition.bodyRadius + other.Definition.bodyRadius))
                    return false;
            }
            return true;
        }
    }
}
