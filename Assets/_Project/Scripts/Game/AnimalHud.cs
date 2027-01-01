using System;
using System.Collections.Generic;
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
        readonly List<HerdRow> _rows = new List<HerdRow>();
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
            panel.RowClicked += OnRowClicked;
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
            _panel.RowClicked -= OnRowClicked;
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

            _rows.Clear();
            float milk = 0f;
            foreach (Animal animal in _simulation.Animals)
            {
                string problem = ProblemOf(animal);
                _rows.Add(new HerdRow { Id = animal.id, Name = animal.name, Status = problem ?? (IsFull(animal) ? "Ubre llena: hay que ordeñarla" : Describe(animal)), Alert = problem != null });
                Warn(animal, problem);
                WarnFull(animal);
                milk += animal.vitals.milk;
            }
            _panel.SetHerd(_rows, _tool.SelectedId);
            bool noSpace = _business.Inventory.SpaceFor(_business.Milk) < 0.1f;
            _panel.SetMilkAll(_rows.Count == 0 ? null : noSpace ? "Almacén de leche lleno" : $"Ordeñar a todas ({milk:F0} L)", !noSpace && milk >= 1f);
            _panel.SetAnimal(_simulation.TryGet(_tool.SelectedId, out Animal selected) ? CardFor(selected) : (AnimalCard?)null);
        }

        /// <summary>Avisa una sola vez de cada problema, hasta que se resuelva.</summary>
        void Warn(Animal animal, string problem)
        {
            if (problem == null)
                _warned.Remove(animal.id);
            else if (_warned.Add(animal.id))
                _build.ShowToast($"{animal.name}: {char.ToLower(problem[0])}{problem.Substring(1)}");
        }

        bool IsFull(Animal animal) => animal.vitals.milk >= _simulation.DefinitionOf(animal).milkCapacity - 0.01f;

        void WarnFull(Animal animal)
        {
            if (!IsFull(animal))
                _warnedFull.Remove(animal.id);
            else if (_warnedFull.Add(animal.id))
                _build.ShowToast($"{animal.name} tiene la ubre llena y ha dejado de producir");
        }

        void OnMilkClicked() => ReportMilk(_business.MilkAnimal(_tool.SelectedId));

        void OnMilkAllClicked() => ReportMilk(_business.MilkAll());

        void ReportMilk(float liters)
        {
            bool full = _business.Inventory.SpaceFor(_business.Milk) < 0.1f;
            string text = full ? "El almacén de leche está lleno: vende o construye un tanque" : "Leche recogida";
            _build.ShowToast(liters >= 0.05f ? $"+{liters:F1} L. {text}" : text);
            RefreshNow();
        }

        /// <summary>Vender un animal no se puede deshacer: pide un segundo clic.</summary>
        void OnSellClicked()
        {
            if (!_simulation.TryGet(_tool.SelectedId, out Animal animal))
                return;
            if (_sellConfirmation == animal.id && Time.unscaledTime < _sellConfirmationUntil)
            {
                _sellConfirmation = 0;
                _build.ShowToast($"{animal.name} vendida: {Money.Signed(_business.SellAnimal(animal.id))}");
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
            return new AnimalCard
            {
                Name = animal.name,
                Description = $"{species.displayName} {species.breed.ToLower()}  ·  {(animal.female ? "hembra" : "macho")}\n{years} años  ·  {animal.weight:F0} kg",
                Activity = ProblemOf(animal) ?? Describe(animal),
                MilkLabel = _business.Inventory.SpaceFor(_business.Milk) < 0.1f ? "Almacén de leche lleno" : $"Ordeñar ({v.milk:F1} L)",
                CanMilk = v.milk >= 0.5f && _business.Inventory.SpaceFor(_business.Milk) >= 0.1f,
                SellLabel = IsConfirming(animal) ? "¿Seguro? Pulsa otra vez" : $"Vender ({Money.Text(_business.ResaleValue(animal))})",
                Bars = new[]
                {
                    Percent("Alimento", v.food),
                    Percent("Agua", v.water),
                    Percent("Energía", v.energy),
                    Percent("Salud", v.health),
                    new NeedBar { Label = "Leche en la ubre", Value = $"{v.milk:F1} de {species.milkCapacity:F0} L", Level = v.milk / species.milkCapacity, Neutral = true },
                    new NeedBar { Label = "Producción", Value = ProductionOf(animal, species), Level = v.milk >= species.milkCapacity ? 0f : VitalsModel.MilkQuality(v), Neutral = true },
                },
            };
        }

        static NeedBar Percent(string label, float level) => new NeedBar { Label = label, Value = $"{level * 100f:F0} %", Level = level };

        static string ProductionOf(Animal animal, SpeciesDefinition species)
        {
            if (animal.vitals.milk >= species.milkCapacity)
                return "Ubre llena";
            float rate = species.milkPerHour * VitalsModel.MilkQuality(animal.vitals);
            return rate > 0f ? $"{rate:F1} L/hora" : "Detenida";
        }

        static string ProblemOf(Animal animal)
        {
            Vitals v = animal.vitals;
            if (v.health < 0.5f)
                return "Está débil y enferma";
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
            Activity.Eating => "Comiendo forraje",
            Activity.Drinking => "Bebiendo",
            Activity.Lying => "Descansando",
            _ => "Tranquila",
        };

        void OnRowClicked(int id)
        {
            _tool.Select(id);
            OnFocusClicked();
        }

        void OnFocusClicked()
        {
            if (_simulation.TryGet(_tool.SelectedId, out Animal animal))
                FocusRequested?.Invoke(animal);
        }

        void OnRejected() => _build.ShowToast("Aquí no puede estar: elige suelo libre y seco");
    }
}
