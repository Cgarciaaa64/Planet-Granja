using System;
using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.Core;
using ImperioAnimal.Economy;
using ImperioAnimal.UI;
using UnityEngine;

namespace ImperioAnimal.Game
{
    /// <summary>Lleva a la interfaz el reloj y el estado de los animales.</summary>
    sealed class AnimalHud : IDisposable
    {
        const float RefreshSeconds = 0.2f;
        static readonly float[] Speeds = { 0f, 1f, 3f };

        readonly AnimalSimulation _simulation;
        readonly FarmBusiness _business;
        readonly AnimalTool _tool;
        readonly SimulationClock _clock;
        readonly AnimalPanel _panel;
        readonly BuildPanel _build;
        readonly List<int> _needy = new List<int>();
        readonly HashSet<int> _warned = new HashSet<int>();
        readonly HashSet<int> _warnedFull = new HashSet<int>();
        int _sellConfirmation;
        float _sellConfirmationUntil;
        float _next, _speedBeforePause = 1f;

        public AnimalHud(AnimalSimulation simulation, FarmBusiness business, AnimalTool tool, SimulationClock clock, AnimalPanel panel, BuildPanel build)
        {
            _simulation = simulation;
            _business = business;
            _tool = tool;
            _clock = clock;
            _panel = panel;
            _build = build;
            panel.SpeedClicked += SetSpeed;
            panel.AlertClicked += OnAlertClicked;
            panel.BreedClicked += OnBreedClicked;
            simulation.Born += OnBorn;
            panel.FocusClicked += OnFocusClicked;
            panel.MoveClicked += tool.BeginMovingSelected;
            panel.MilkClicked += OnMilkClicked;
            panel.MilkAllClicked += OnMilkAllClicked;
            panel.SellClicked += OnSellClicked;
            tool.Changed += RefreshNow;
            tool.Rejected += OnRejected;
            clock.SpeedChanged += RefreshNow;
            Refresh();
        }

        /// <summary>El jugador quiere ver a este animal.</summary>
        public event Action<Animal> FocusRequested;

        public void Dispose()
        {
            _panel.SpeedClicked -= SetSpeed;
            _panel.AlertClicked -= OnAlertClicked;
            _panel.BreedClicked -= OnBreedClicked;
            _simulation.Born -= OnBorn;
            _panel.FocusClicked -= OnFocusClicked;
            _panel.MoveClicked -= _tool.BeginMovingSelected;
            _panel.MilkClicked -= OnMilkClicked;
            _panel.MilkAllClicked -= OnMilkAllClicked;
            _panel.SellClicked -= OnSellClicked;
            _tool.Changed -= RefreshNow;
            _tool.Rejected -= OnRejected;
            _clock.SpeedChanged -= RefreshNow;
        }

        public void Tick()
        {
            if (Time.unscaledTime >= _next)
                Refresh();
        }

        public void SetSpeed(int index) => _clock.SetSpeed(Speeds[index]);

        public void TogglePause()
        {
            if (_clock.Speed > 0f)
            {
                _speedBeforePause = _clock.Speed;
                _clock.SetSpeed(0f);
            }
            else
            {
                _clock.SetSpeed(_speedBeforePause);
            }
        }

        void RefreshNow() => _next = 0f;

        void Refresh()
        {
            _next = Time.unscaledTime + RefreshSeconds;
            _panel.SetClock($"Día {_clock.Day}  ·  {_clock.HourOfDay:00}:{_clock.Minute:00}");
            _panel.SetSpeed(Array.IndexOf(Speeds, _clock.Speed));

            _needy.Clear();
            int ready = 0;
            foreach (Animal animal in _simulation.Animals)
            {
                string problem = ProblemOf(animal);
                if (problem != null)
                    _needy.Add(animal.id);
                Warn(animal, problem);
                WarnFull(animal);
                if (_business.HarvestableFrom(animal) > 0f)
                    ready++;
            }
            _panel.SetAlert(_needy.Count == 0 ? null : _needy.Count == 1 ? "1 animal necesita atención" : $"{_needy.Count} animales necesitan atención");
            _panel.SetMilkAll(_simulation.Animals.Count == 0 ? null : ready == 0 ? "Nada que recoger todavía" : $"Recoger de {ready} {(ready == 1 ? "animal" : "animales")}", ready > 0);
            _panel.SetAnimal(_simulation.TryGet(_tool.SelectedId, out Animal selected) ? CardFor(selected) : (AnimalCard?)null);
        }

        /// <summary>Avisa una sola vez de cada problema, hasta que se resuelva.</summary>
        void Warn(Animal animal, string problem)
        {
            if (problem == null)
                _warned.Remove(animal.id);
            else if (_warned.Add(animal.id))
                _build.ShowToast($"{LabelOf(animal)}: {char.ToLower(problem[0])}{problem.Substring(1)}");
        }

        string LabelOf(Animal animal) => _simulation.DefinitionOf(animal).LabelFor(animal.female, animal.IsAdult);

        bool IsFull(Animal animal)
        {
            SpeciesDefinition species = _simulation.DefinitionOf(animal);
            return !string.IsNullOrEmpty(species.product) && animal.vitals.product >= species.productCapacity - 0.01f;
        }

        void WarnFull(Animal animal)
        {
            if (!IsFull(animal))
                _warnedFull.Remove(animal.id);
            else if (_warnedFull.Add(animal.id) && _simulation.DefinitionOf(animal).warnWhenFull)
                _build.ShowToast($"{LabelOf(animal)}: no puede producir más hasta que recojas");
        }

        void OnMilkClicked()
        {
            if (!_simulation.TryGet(_tool.SelectedId, out Animal animal))
                return;
            ResourceDefinition resource = _business.Find(_simulation.DefinitionOf(animal).product);
            float amount = _business.Harvest(animal.id);
            _build.ShowToast(amount > 0f ? $"+{Quantity(resource, amount)} de {resource.displayName.ToLower()}" : $"No cabe más {resource.displayName.ToLower()}: vende o amplía el almacén");
            RefreshNow();
        }

        void OnMilkAllClicked()
        {
            Dictionary<ResourceDefinition, float> totals = _business.HarvestAll();
            string text = string.Join("  ·  ", totals.Select(t => $"{t.Key.displayName} +{Quantity(t.Key, t.Value)}"));
            bool left = _simulation.Animals.Any(a => _business.HarvestableFrom(a) > 0f);
            if (left)
                text += (text.Length > 0 ? ". " : string.Empty) + "Hay almacenes llenos: vende o amplíalos";
            _build.ShowToast(text);
            RefreshNow();
        }

        static string Quantity(ResourceDefinition resource, float amount) => $"{amount.ToString(amount % 1f == 0f ? "F0" : "F1")} {resource.unit}";

        /// <summary>Vender un animal no se puede deshacer: pide un segundo clic.</summary>
        void OnSellClicked()
        {
            if (!_simulation.TryGet(_tool.SelectedId, out Animal animal))
                return;
            if (_sellConfirmation == animal.id && Time.unscaledTime < _sellConfirmationUntil)
            {
                _sellConfirmation = 0;
                _build.ShowToast($"{LabelOf(animal)}, a otro hogar: {Money.Signed(_business.SellAnimal(animal.id))}");
                _tool.Select(0);
            }
            else
            {
                _sellConfirmation = animal.id;
                _sellConfirmationUntil = Time.unscaledTime + 4f;
            }
            RefreshNow();
        }

        bool IsConfirming(Animal animal) => _sellConfirmation == animal.id && Time.unscaledTime < _sellConfirmationUntil;

        AnimalCard CardFor(Animal animal)
        {
            SpeciesDefinition species = _simulation.DefinitionOf(animal);
            Vitals v = animal.vitals;
            int years = (int)(animal.ageDays / 365f);
            bool produces = !string.IsNullOrEmpty(species.product) && animal.Productivity > 0f;
            ResourceDefinition resource = produces ? _business.Find(species.product) : null;
            float harvest = _business.HarvestableFrom(animal);
            var bars = new List<NeedBar> { Percent("Alimento", v.food), Percent("Agua", v.water), Percent("Energía", v.energy), Percent("Salud", v.health) };
            if (produces)
            {
                bars.Add(new NeedBar { Label = species.productLabel, Value = $"{v.product:F1} de {species.productCapacity:F0} {resource.unit}", Level = v.product / species.productCapacity, Neutral = true });
                bars.Add(new NeedBar { Label = "Producción", Value = ProductionOf(animal, species, resource), Level = IsFull(animal) ? 0f : VitalsModel.ProductionQuality(v), Neutral = true });
            }
            if (species.growthPerDay > 0f)
                bars.Add(new NeedBar { Label = "Peso", Value = $"{animal.weight:F0} de {species.adultWeight.y:F0} kg", Level = animal.weight / species.adultWeight.y, Neutral = true });
            if (!animal.IsAdult)
                bars.Add(new NeedBar { Label = "Crecimiento", Value = $"{animal.Growth * 100f:F0} %", Level = animal.Growth, Neutral = true });
            if (animal.IsPregnant)
                bars.Add(new NeedBar { Label = "Gestación", Value = $"faltan {animal.gestationLeft:F1} días", Level = 1f - animal.gestationLeft / species.gestationDays, Neutral = true });
            BreedingIssue breeding = _simulation.CheckBreeding(animal);
            return new AnimalCard
            {
                Name = animal.name,
                Description = $"{LabelOf(animal)}  ·  {species.breed}\n{(animal.female ? "Hembra" : "Macho")}  ·  {AgeOf(animal, years)}  ·  {animal.CurrentWeight.ToString(animal.CurrentWeight < 10f ? "F1" : "F0")} kg",
                Activity = ProblemOf(animal) ?? Describe(animal),
                BreedLabel = breeding == BreedingIssue.NotPossible ? null : DescribeBreeding(animal, breeding),
                CanBreed = breeding == BreedingIssue.None,
                MilkLabel = produces ? $"{species.harvestVerb} ({Quantity(resource, harvest > 0f ? harvest : v.product)})" : null,
                CanMilk = harvest > 0f && _business.Inventory.SpaceFor(resource) >= (species.countable ? 1f : 0.05f),
                SellLabel = IsConfirming(animal) ? "¿Seguro? Pulsa otra vez" : $"Vender ({Money.Text(_business.ResaleValue(animal))})",
                Bars = bars.ToArray(),
            };
        }

        static string AgeOf(Animal animal, int years) =>
            years > 0 ? $"{years} {(years == 1 ? "año" : "años")}" : animal.ageDays < 1f ? "recién nacido" : $"{animal.ageDays:F0} {(animal.ageDays < 1.5f ? "día" : "días")}";

        string DescribeBreeding(Animal animal, BreedingIssue issue) => issue switch
        {
            BreedingIssue.None => $"Premio de cría ({Money.Text(_business.TreatPrice(_simulation.DefinitionOf(animal)))})",
            BreedingIssue.TooYoung => "Aún no es adulta",
            BreedingIssue.AlreadyLooking => animal.CannotReachMate ? "No puede llegar hasta un macho" : "Buscando pareja",
            BreedingIssue.Pregnant => "Preñada",
            BreedingIssue.Resting => $"Descansa del parto ({animal.restLeft:F1} días)",
            BreedingIssue.Weak => "Demasiado débil para criar",
            BreedingIssue.NoMale => "Necesita un macho adulto cerca",
            _ => "No caben más de esta especie",
        };

        void OnBreedClicked()
        {
            if (!_simulation.TryGet(_tool.SelectedId, out Animal animal))
                return;
            bool given = _business.GiveBreedingTreat(animal.id);
            _build.ShowToast(given ? "Premio entregado: buscará pareja en cuanto pueda" : "No tienes suficiente dinero para el premio");
            RefreshNow();
        }

        void OnBorn(Animal mother, IReadOnlyList<Animal> litter)
        {
            string young = _simulation.DefinitionOf(mother).youngName.ToLower();
            _build.ShowToast(litter.Count == 1 ? $"¡Ha nacido un {young}!" : $"¡Han nacido {litter.Count} {Plural(young)}!");
            RefreshNow();
        }

        static string Plural(string noun) => noun.EndsWith("n") ? noun.Substring(0, noun.Length - 2) + "ones" : noun + "s";

        /// <summary>Lleva la cámara a los animales con problemas, de uno en uno.</summary>
        void OnAlertClicked()
        {
            if (_needy.Count == 0)
                return;
            int next = (_needy.IndexOf(_tool.SelectedId) + 1) % _needy.Count;
            _tool.Select(_needy[next]);
            OnFocusClicked();
        }

        static NeedBar Percent(string label, float level) => new NeedBar { Label = label, Value = $"{level * 100f:F0} %", Level = level };

        string ProductionOf(Animal animal, SpeciesDefinition species, ResourceDefinition resource)
        {
            if (IsFull(animal))
                return "Detenida: hay que recoger";
            float perDay = species.productPerHour * 24f * VitalsModel.ProductionQuality(animal.vitals);
            return perDay > 0f ? $"{perDay:F1} {resource.unit}/día" : "Detenida";
        }

        static string ProblemOf(Animal animal)
        {
            Vitals v = animal.vitals;
            if (v.health < 0.5f)
                return "Salud muy baja";
            if (v.water < 0.15f && animal.Activity != Activity.Drinking)
                return "Tiene mucha sed";
            if (v.food < 0.15f && animal.Activity != Activity.Eating && animal.Activity != Activity.Grazing)
                return "Tiene mucha hambre";
            return null;
        }

        static string Describe(Animal animal) => animal.Activity switch
        {
            Activity.Walking => "Caminando",
            Activity.Grazing => "Pastando",
            Activity.Eating => "Comiendo",
            Activity.Drinking => "Bebiendo",
            Activity.Lying => "Descansando",
            Activity.Courting => "Con su pareja",
            Activity.Nursing => "Mamando",
            _ => "En calma",
        };

        void OnFocusClicked()
        {
            if (_simulation.TryGet(_tool.SelectedId, out Animal animal))
                FocusRequested?.Invoke(animal);
        }

        void OnRejected() => _build.ShowToast("Aquí no puede estar: elige suelo libre y seco");
    }
}
