using System;
using System.Collections.Generic;
using ImperioAnimal.Animals;
using ImperioAnimal.Core;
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
        readonly AnimalTool _tool;
        readonly SimulationClock _clock;
        readonly AnimalPanel _panel;
        readonly BuildPanel _build;
        readonly List<HerdRow> _rows = new List<HerdRow>();
        readonly HashSet<int> _warned = new HashSet<int>();
        float _next, _speedBeforePause = 1f;

        public AnimalHud(AnimalSimulation simulation, AnimalTool tool, SimulationClock clock, AnimalPanel panel, BuildPanel build)
        {
            _simulation = simulation;
            _tool = tool;
            _clock = clock;
            _panel = panel;
            _build = build;
            panel.SpeedClicked += SetSpeed;
            panel.RowClicked += OnRowClicked;
            panel.FocusClicked += OnFocusClicked;
            panel.MoveClicked += tool.BeginMovingSelected;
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
            foreach (Animal animal in _simulation.Animals)
            {
                string problem = ProblemOf(animal);
                _rows.Add(new HerdRow { Id = animal.id, Name = animal.name, Status = problem ?? Describe(animal), Alert = problem != null });
                Warn(animal, problem);
            }
            _panel.SetHerd(_rows, _tool.SelectedId);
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
