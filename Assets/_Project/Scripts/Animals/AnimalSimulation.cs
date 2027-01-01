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

        public bool TryGet(int id, out Animal animal)
        {
            animal = _animals.Find(a => a.id == id);
            return animal != null;
        }

        public SpeciesDefinition DefinitionOf(Animal animal) => animal.Definition;

        public int AvailableOf(SpeciesDefinition species) => Mathf.Max(0, species.maxOwned - _animals.Count(a => a.species == species.id));

        /// <summary>¿Puede dejarse aquí un animal?</summary>
        public bool CanStand(Vector2 point, int ignoreId = 0) =>
            _navigation.IsWalkable(point) && _animals.All(a => a.id == ignoreId || (a.position - point).sqrMagnitude > 1.6f * 1.6f);

        /// <summary>¿Hay algún animal en esta zona? Impide construirle encima.</summary>
        public bool IsOccupied(OrientedRect area) => _animals.Any(a => area.Contains(a.position, 0.9f));

        public bool TryAdd(SpeciesDefinition species, Vector2 position, float heading, out Animal animal)
        {
            animal = null;
            if (AvailableOf(species) == 0 || !CanStand(position))
                return false;
            int id = _nextId++;
            animal = new Animal
            {
                id = id,
                species = species.id,
                Definition = species,
                position = position,
                heading = heading,
                random = Noise.Hash(id, 77, 4021) | 1u,
            };
            string[] free = species.names.Except(_animals.Select(a => a.name)).ToArray();
            animal.name = free.Length > 0 ? free[(int)(animal.NextRandom() * free.Length)] : $"{species.displayName} {id}";
            animal.coatSeed = (int)(animal.NextRandom() * 1000f);
            animal.ageDays = animal.NextRandom(2.5f, 6f) * 365f;
            animal.weight = Mathf.Round(animal.NextRandom(species.adultWeight.x, species.adultWeight.y));
            animal.vitals = new Vitals
            {
                food = animal.NextRandom(0.45f, 0.75f),
                water = animal.NextRandom(0.45f, 0.75f),
                energy = animal.NextRandom(0.55f, 0.95f),
                health = 1f,
                milk = animal.NextRandom(0f, species.milkCapacity * 0.25f),
            };
            Register(animal);
            return true;
        }

        public bool Remove(int id)
        {
            if (!TryGet(id, out Animal animal))
                return false;
            _behaviour.Release(animal);
            _animals.Remove(animal);
            if (FocusedId == id)
                FocusedId = 0;
            Removed?.Invoke(animal);
            return true;
        }

        public bool TryMove(int id, Vector2 position)
        {
            if (!TryGet(id, out Animal animal) || !CanStand(position, id))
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
            if (!_navigation.IsWalkable(animal.position) && animal.Activity != Activity.Walking && _navigation.TryFindNearestWalkable(animal.position, 6f, out Vector2 free))
            {
                animal.position = free;
                _behaviour.Interrupt(animal);
            }
        }
    }
}
