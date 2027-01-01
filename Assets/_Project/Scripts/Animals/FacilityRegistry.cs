using System;
using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Construction;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    [Serializable]
    public struct FacilityAmount
    {
        public int id;
        public float amount;
    }

    /// <summary>Puesto de un animal en un comedero, bebedero o refugio.</summary>
    public sealed class FacilitySlot
    {
        public Facility Facility { get; internal set; }
        public Vector2 Position { get; internal set; }
        public float Heading { get; internal set; }
        /// <summary>Animal que lo ocupa o se dirige a él; 0 si está libre.</summary>
        public int Occupant { get; internal set; }
    }

    public sealed class Facility
    {
        public int Id { get; internal set; }
        public FacilityKind Kind { get; internal set; }
        public Vector2 Center { get; internal set; }
        public float Capacity { get; internal set; }
        public FacilitySlot[] Slots { get; internal set; }
    }

    /// <summary>Comederos, bebederos y refugios construidos, con lo que contienen.</summary>
    public sealed class FacilityRegistry
    {
        /// <summary>El bebedero tiene grifo: se rellena solo, en litros por hora.</summary>
        const float TapLitersPerHour = 120f;
        const float SlotSpacing = 1.15f;
        /// <summary>Del borde del comedero al centro del animal.</summary>
        const float SlotDistance = 1.2f;

        readonly ConstructionState _construction;
        readonly Dictionary<int, Facility> _facilities = new Dictionary<int, Facility>();
        // Se conserva aunque se elimine la pieza: deshacer devuelve el comedero con lo que tenía.
        readonly Dictionary<int, float> _amounts = new Dictionary<int, float>();

        float _tapLiters;

        public FacilityRegistry(ConstructionState construction)
        {
            _construction = construction;
            foreach (PlacedRecord record in construction.Records)
                Add(record);
            construction.Changed += OnConstructionChanged;
        }

        public IEnumerable<Facility> All => _facilities.Values;

        /// <summary>Un puesto ha dejado de existir y su ocupante debe buscar otro.</summary>
        public event Action<int> SlotLost;

        public bool TryGet(int id, out Facility facility) => _facilities.TryGetValue(id, out facility);

        public float AmountIn(int id) => _amounts.TryGetValue(id, out float amount) ? amount : 0f;

        public void Fill(int id, float amount)
        {
            if (_facilities.TryGetValue(id, out Facility facility))
                _amounts[id] = Mathf.Min(facility.Capacity, AmountIn(id) + amount);
        }

        /// <summary>Litros gastados por los grifos desde la última lectura. Leer pone el contador a cero.</summary>
        public float TakeTapReading()
        {
            float liters = _tapLiters;
            _tapLiters = 0f;
            return liters;
        }

        /// <returns>Lo que se ha podido tomar.</returns>
        public float Consume(int id, float amount)
        {
            float taken = Mathf.Min(amount, AmountIn(id));
            _amounts[id] = AmountIn(id) - taken;
            return taken;
        }

        public void Advance(float hours)
        {
            foreach (Facility facility in _facilities.Values)
            {
                if (facility.Kind != FacilityKind.Drinker)
                    continue;
                float liters = Mathf.Min(facility.Capacity - AmountIn(facility.Id), TapLitersPerHour * hours);
                _amounts[facility.Id] = AmountIn(facility.Id) + liters;
                _tapLiters += liters;
            }
        }

        public FacilityAmount[] Capture() => _facilities.Values.Where(f => f.Capacity > 0f).OrderBy(f => f.Id)
            .Select(f => new FacilityAmount { id = f.Id, amount = AmountIn(f.Id) }).ToArray();

        public void Restore(FacilityAmount[] amounts)
        {
            _amounts.Clear();
            foreach (Facility facility in _facilities.Values)
                _amounts[facility.Id] = facility.Capacity;
            foreach (FacilityAmount item in amounts)
                _amounts[item.id] = item.amount;
        }

        void OnConstructionChanged(ConstructionChange change)
        {
            foreach (PlacedRecord record in change.Removed)
            {
                if (!_facilities.Remove(record.id, out Facility facility))
                    continue;
                foreach (FacilitySlot slot in facility.Slots)
                {
                    if (slot.Occupant != 0)
                        SlotLost?.Invoke(slot.Occupant);
                }
            }
            foreach (PlacedRecord record in change.Added)
                Add(record);
        }

        void Add(in PlacedRecord record)
        {
            BuildableDefinition definition = _construction.Catalog.Get(record.definition);
            if (definition.facility == FacilityKind.None)
                return;
            var facility = new Facility
            {
                Id = record.id,
                Kind = definition.facility,
                Center = new Vector2(record.start.x, record.start.z),
                Capacity = definition.capacity,
            };
            facility.Slots = CreateSlots(facility, definition.footprint, record.yaw).ToArray();
            _facilities.Add(record.id, facility);
            if (!_amounts.ContainsKey(record.id))
                _amounts[record.id] = definition.capacity;
        }

        static IEnumerable<FacilitySlot> CreateSlots(Facility facility, Vector2 footprint, float yaw)
        {
            var axes = new OrientedRect(facility.Center, footprint, yaw);
            int count = Mathf.Max(1, Mathf.FloorToInt((footprint.x + 0.3f) / SlotSpacing));
            if (facility.Kind == FacilityKind.Shelter)
            {
                // Dentro del refugio, mirando hacia la salida.
                count = Mathf.Max(1, Mathf.FloorToInt((footprint.x - 1f) / 1.9f));
                for (int i = 0; i < count; i++)
                    yield return Slot((i - (count - 1) * 0.5f) * 1.9f, 0f, yaw);
                yield break;
            }
            foreach (int side in new[] { 1, -1 })
            {
                for (int i = 0; i < count; i++)
                    yield return Slot((i - (count - 1) * 0.5f) * SlotSpacing, side * (footprint.y * 0.5f + SlotDistance), side > 0 ? yaw + 180f : yaw);
            }

            FacilitySlot Slot(float x, float z, float heading) =>
                new FacilitySlot { Facility = facility, Position = axes.Center + axes.AxisX * x + axes.AxisY * z, Heading = heading };
        }
    }
}
