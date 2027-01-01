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
        /// <summary>Borde del comedero o, en un refugio, el sitio donde tumbarse.</summary>
        internal Vector2 Edge;
        internal Vector2 Outward;

        /// <summary>Dónde se coloca un animal según lo que alcanza su cuello.</summary>
        public Vector2 StandFor(SpeciesDefinition species) => Edge + Outward * species.reach;

        /// <summary>Último punto al que se llega esquivando obstáculos; desde ahí, los pequeños se arriman.</summary>
        public Vector2 ApproachFor(SpeciesDefinition species) => Edge + Outward * Mathf.Max(species.reach, MinApproach);

        const float MinApproach = 0.85f;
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
        /// <summary>Recurso que contiene un comedero.</summary>
        public string Content { get; internal set; }
        public float RimHeight { get; internal set; }
        public float MaxBodyRadius { get; internal set; }

        public bool Serves(SpeciesDefinition species) => Kind switch
        {
            FacilityKind.Feeder => Content == species.feed && RimHeight <= species.muzzleHeight,
            FacilityKind.Drinker => RimHeight <= species.muzzleHeight,
            // Un animal muy pequeño no ocupa el refugio de los grandes si tiene el suyo, pero puede usarlo.
            _ => MaxBodyRadius <= 0f || species.bodyRadius <= MaxBodyRadius,
        };
        public FacilitySlot[] Slots { get; internal set; }
    }

    /// <summary>Comederos, bebederos y refugios construidos, con lo que contienen.</summary>
    public sealed class FacilityRegistry
    {
        /// <summary>El bebedero tiene grifo: se rellena solo, en litros por hora.</summary>
        const float TapLitersPerHour = 120f;
        const float SlotSpacing = 1.15f;
        const float ShelterSpacing = 1.9f;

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
                Content = definition.content,
                RimHeight = definition.rimHeight,
                MaxBodyRadius = definition.maxBodyRadius,
            };
            facility.Slots = CreateSlots(facility, definition, record.yaw).ToArray();
            _facilities.Add(record.id, facility);
            if (!_amounts.ContainsKey(record.id))
                _amounts[record.id] = definition.capacity;
        }

        static IEnumerable<FacilitySlot> CreateSlots(Facility facility, BuildableDefinition definition, float yaw)
        {
            Vector2 size = definition.footprint;
            var axes = new OrientedRect(facility.Center, size, yaw);
            if (facility.Kind == FacilityKind.Shelter)
            {
                // Dentro, mirando hacia la salida. Los refugios de animales pequeños tienen varias filas.
                float gap = definition.slotSpacing > 0f ? definition.slotSpacing : ShelterSpacing;
                int columns = Mathf.Max(1, Mathf.FloorToInt((size.x - 1f) / gap + 0.01f)), rows = Mathf.Max(1, Mathf.FloorToInt((size.y - 1.2f) / (gap * 1.5f)));
                for (int row = 0; row < rows; row++)
                {
                    for (int i = 0; i < columns; i++)
                        yield return Slot((i - (columns - 1) * 0.5f) * gap, (row - (rows - 1) * 0.5f) * gap * 1.2f, 0f, yaw);
                }
                yield break;
            }
            float spacing = definition.slotSpacing > 0f ? definition.slotSpacing : SlotSpacing;
            int count = Mathf.Max(1, Mathf.FloorToInt((size.x + 0.3f) / spacing));
            foreach (int side in new[] { 1, -1 })
            {
                for (int i = 0; i < count; i++)
                    yield return Slot((i - (count - 1) * 0.5f) * spacing, side * size.y * 0.5f, side, side > 0 ? yaw + 180f : yaw);
            }

            FacilitySlot Slot(float x, float z, float side, float heading) => new FacilitySlot
            {
                Facility = facility,
                Edge = axes.Center + axes.AxisX * x + axes.AxisY * z,
                Outward = axes.AxisY * side,
                Heading = heading,
            };
        }
    }
}
