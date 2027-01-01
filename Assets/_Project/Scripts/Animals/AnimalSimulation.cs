using System;
using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>
    /// Todos los animales de la partida. Reparte el cálculo según la distancia a la cámara y no sabe nada
    /// de modelos ni de interfaz.
    /// </summary>
    public sealed class AnimalSimulation
    {
        readonly Dictionary<string, SpeciesDefinition> _species;
        readonly INavigation _navigation;
        readonly SimulationSettings _settings;
        readonly IWorldGround _ground;
        readonly AnimalBehaviour _behaviour;
        readonly List<Animal> _animals = new List<Animal>();
        int _nextId = 1;
        double _now;

        public AnimalSimulation(IEnumerable<SpeciesDefinition> species, IWorldGround ground, INavigation navigation, FacilityRegistry facilities, SimulationSettings settings, Func<Vector2, bool> hasGrass)
        {
            _species = species.ToDictionary(s => s.id);
            _ground = ground;
            _navigation = navigation;
            _settings = settings;
            Facilities = facilities;
            _behaviour = new AnimalBehaviour(navigation, facilities, hasGrass, _animals);
            facilities.SlotLost += id =>
            {
                if (TryGet(id, out Animal animal))
                    _behaviour.Interrupt(animal);
            };
        }

        public IReadOnlyList<Animal> Animals => _animals;
        public IEnumerable<SpeciesDefinition> Species => _species.Values;
        public FacilityRegistry Facilities { get; }

        /// <summary>Animal seleccionado: se calcula siempre con todo detalle.</summary>
        public int FocusedId { get; set; }

        public event Action<Animal> Added;
        public event Action<Animal> Removed;
        /// <summary>Madre y crías recién nacidas.</summary>
        public event Action<Animal, IReadOnlyList<Animal>> Born;

        public bool TryGet(int id, out Animal animal)
        {
            animal = _animals.Find(a => a.id == id);
            return animal != null;
        }

        public SpeciesDefinition DefinitionOf(Animal animal) => animal.Definition;

        public int AvailableOf(SpeciesDefinition species) => Mathf.Max(0, species.maxOwned - _animals.Count(a => a.species == species.id));

        /// <summary>¿Puede dejarse aquí un animal de esta especie?</summary>
        public bool CanStand(SpeciesDefinition species, Vector2 point, int ignoreId = 0)
        {
            if (!_navigation.IsWalkable(point))
                return false;
            foreach (Animal other in _animals)
            {
                float gap = (species.bodyRadius + other.Definition.bodyRadius) * 0.62f;
                if (other.id != ignoreId && (other.position - point).sqrMagnitude < gap * gap)
                    return false;
            }
            return true;
        }

        /// <summary>¿Hay algún animal en esta zona? Impide construirle encima.</summary>
        public bool IsOccupied(OrientedRect area) => _animals.Any(a => area.Contains(a.position, a.Definition.bodyRadius * 0.7f));

        /// <summary>Añade un adulto comprado.</summary>
        public bool TryAdd(SpeciesDefinition species, Vector2 position, float heading, out Animal animal, bool female = true)
        {
            animal = null;
            if (AvailableOf(species) == 0 || !CanStand(species, position))
                return false;
            animal = Create(species, position, heading, female);
            animal.ageDays = species.maturityDays + animal.NextRandom(2.5f, 6f) * 365f;
            if (species.growthPerDay > 0f)
            {
                animal.ageDays = species.maturityDays;
                animal.weight = Mathf.Round(animal.NextRandom(species.startWeight.x, species.startWeight.y));
            }
            animal.vitals = new Vitals
            {
                food = animal.NextRandom(0.45f, 0.75f),
                water = animal.NextRandom(0.45f, 0.75f),
                energy = animal.NextRandom(0.55f, 0.95f),
                health = 1f,
                product = animal.NextRandom(0f, species.productCapacity * 0.25f) * animal.Productivity,
            };
            Register(animal);
            return true;
        }

        Animal Create(SpeciesDefinition species, Vector2 position, float heading, bool female)
        {
            int id = _nextId++;
            var animal = new Animal
            {
                id = id,
                species = species.id,
                Definition = species,
                female = female,
                position = position,
                heading = heading,
                random = Noise.Hash(id, 77, 4021) | 1u,
            };
            string[] names = female || species.maleNames.Length == 0 ? species.names : species.maleNames;
            string[] free = names.Except(_animals.Select(a => a.name)).ToArray();
            animal.name = free.Length > 0 ? free[(int)(animal.NextRandom() * free.Length)] : $"{species.LabelFor(female, true)} {id}";
            animal.coatSeed = (int)(animal.NextRandom() * 1000f);
            animal.weight = Mathf.Round(animal.NextRandom(species.adultWeight.x, species.adultWeight.y) * 10f) / 10f;
            return animal;
        }

        // ---- Cría ----

        /// <summary>¿Se le puede dar el premio de cría? Sin premio, ningún animal cría.</summary>
        public BreedingIssue CheckBreeding(Animal animal)
        {
            if (!animal.female || animal.Definition.maturityDays <= 0f)
                return BreedingIssue.NotPossible;
            if (!animal.IsAdult)
                return BreedingIssue.TooYoung;
            if (animal.IsPregnant)
                return BreedingIssue.Pregnant;
            if (animal.inSeason)
                return BreedingIssue.AlreadyLooking;
            if (animal.restLeft > 0f)
                return BreedingIssue.Resting;
            if (animal.vitals.health < 0.6f)
                return BreedingIssue.Weak;
            if (!_animals.Any(a => AnimalBehaviour.CanFather(a, animal)))
                return BreedingIssue.NoMale;
            return AvailableOf(animal.Definition) == 0 ? BreedingIssue.HerdFull : BreedingIssue.None;
        }

        public bool GiveBreedingTreat(int id)
        {
            if (!TryGet(id, out Animal animal) || CheckBreeding(animal) != BreedingIssue.None)
                return false;
            animal.inSeason = true;
            animal.RetryPartnerAt = 0.0;
            return true;
        }

        void Deliver(Animal mother)
        {
            SpeciesDefinition species = mother.Definition;
            int count = Mathf.Min(mother.expected, AvailableOf(species));
            var litter = new List<Animal>();
            for (int i = 0; i < count; i++)
            {
                float angle = (mother.heading + 120f + i * 45f) * Mathf.Deg2Rad;
                Vector2 place = mother.position + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * (species.bodyRadius * 0.95f);
                if (!_navigation.TryFindNearestWalkable(place, 3f, out place))
                    place = mother.position;
                Animal baby = Create(species, place, mother.heading + mother.NextRandom(-60f, 60f), mother.NextRandom() < 0.5f);
                baby.mother = mother.id;
                baby.father = mother.mate;
                if (species.growthPerDay > 0f)
                    baby.weight = species.birthWeight;
                baby.vitals = new Vitals { food = 0.8f, water = 0.8f, energy = 0.9f, health = 1f };
                Register(baby);
                // Nace tumbada y se pone en pie al rato.
                _behaviour.LieDown(baby, baby.NextRandom(8f, 14f));
                litter.Add(baby);
            }
            mother.expected = 0;
            mother.restLeft = species.recoveryDays;
            _behaviour.LieDown(mother, 16f);
            if (litter.Count > 0)
                Born?.Invoke(mother, litter);
        }

        public bool Remove(int id)
        {
            if (!TryGet(id, out Animal animal))
                return false;
            _behaviour.Release(animal);
            _behaviour.LeaveCompanion(animal);
            _animals.Remove(animal);
            if (FocusedId == id)
                FocusedId = 0;
            Removed?.Invoke(animal);
            return true;
        }

        public bool TryMove(int id, Vector2 position)
        {
            if (!TryGet(id, out Animal animal) || !CanStand(animal.Definition, position, id))
                return false;
            animal.position = position;
            animal.RetryFacilityAt = 0;
            _behaviour.Interrupt(animal);
            return true;
        }

        public void Tick(float seconds, Vector3 viewer)
        {
            if (seconds <= 0f)
                return;
            _now += seconds;
            Facilities.Advance(seconds / SimulationClock.SecondsPerHour);
            foreach (Animal animal in _animals)
            {
                var place = new Vector3(animal.position.x, _ground.GetHeight(animal.position.x, animal.position.y), animal.position.y);
                animal.Level = animal.id == FocusedId ? DetailLevel.Near : _settings.LevelFor(Vector3.Distance(place, viewer), animal.Level);
                animal.Pending += seconds;
                if (animal.Pending < _settings.IntervalFor(animal.Level))
                    continue;
                float elapsed = animal.Pending;
                animal.Pending = 0f;
                KeepOffObstacles(animal);
                _behaviour.Advance(animal, elapsed, _now);
            }
            // Los nacimientos amplían la lista, así que esperan a que termine el recorrido.
            if (_behaviour.Due.Count == 0)
                return;
            foreach (Animal mother in _behaviour.Due.ToArray())
                Deliver(mother);
            _behaviour.Due.Clear();
        }

        public HerdSnapshot Capture() => new HerdSnapshot { nextId = _nextId, animals = _animals.ToArray(), facilities = Facilities.Capture() };

        /// <returns>Cuántos animales se han omitido porque su especie ya no existe.</returns>
        public int Restore(HerdSnapshot snapshot)
        {
            foreach (Animal animal in _animals.ToArray())
            {
                Remove(animal.id);
            }
            Facilities.Restore(snapshot.facilities);
            _nextId = snapshot.nextId;
            int skipped = 0;
            foreach (Animal animal in snapshot.animals)
            {
                if (!_species.TryGetValue(animal.species, out animal.Definition))
                {
                    skipped++;
                    continue;
                }
                if (animal.vitals.milk > 0f)
                {
                    animal.vitals.product = animal.vitals.milk;
                    animal.vitals.milk = 0f;
                }
                _nextId = Mathf.Max(_nextId, animal.id + 1);
                Register(animal);
            }
            return skipped;
        }

        void Register(Animal animal)
        {
            // El desfase reparte entre fotogramas distintos a los animales que se calculan de tarde en tarde.
            animal.Pending = 0.37f * animal.id % 1f * _settings.farInterval;
            _animals.Add(animal);
            _behaviour.Interrupt(animal);
            Added?.Invoke(animal);
        }

        /// <summary>Si han construido a su lado y ha quedado dentro de un obstáculo, sale al punto libre más próximo.</summary>
        void KeepOffObstacles(Animal animal)
        {
            // Arrimado a un comedero es normal pisar su margen.
            if (animal.Slot == null && !_navigation.IsWalkable(animal.position) && animal.Activity != Activity.Walking && _navigation.TryFindNearestWalkable(animal.position, 6f, out Vector2 free))
            {
                animal.position = free;
                _behaviour.Interrupt(animal);
            }
        }
    }
}
