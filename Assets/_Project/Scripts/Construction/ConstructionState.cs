using System;
using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>Lo que hay construido. Solo cambia aplicando un <see cref="ConstructionChange"/>.</summary>
    public sealed class ConstructionState
    {
        const float CellSize = 16f;

        readonly Dictionary<int, PlacedRecord> _records = new Dictionary<int, PlacedRecord>();
        readonly HashSet<int> _removedVegetation = new HashSet<int>();
        readonly SpatialGrid _grid = new SpatialGrid(CellSize);
        readonly List<int> _query = new List<int>();
        int _nextId = 1;

        public ConstructionState(BuildableCatalog catalog) => Catalog = catalog;

        public BuildableCatalog Catalog { get; }
        public int Count => _records.Count;
        public IEnumerable<PlacedRecord> Records => _records.Values;

        public event Action<ConstructionChange> Changed;

        public int NewId() => _nextId++;

        public bool TryGet(int id, out PlacedRecord record) => _records.TryGetValue(id, out record);

        public void Apply(ConstructionChange change)
        {
            foreach (PlacedRecord record in change.Removed)
            {
                if (!_records.Remove(record.id))
                    throw new InvalidOperationException($"La pieza {record.id} no existe.");
                _grid.Remove(record.id);
            }
            foreach (PlacedRecord record in change.Added)
            {
                _records.Add(record.id, record);
                _grid.Add(record.id, FootprintOf(record).Bounds());
            }
            _removedVegetation.UnionWith(change.ClearedVegetation);
            _removedVegetation.ExceptWith(change.RestoredVegetation);
            Changed?.Invoke(change);
        }

        public OrientedRect FootprintOf(in PlacedRecord record)
        {
            BuildableDefinition definition = Catalog.Get(record.definition);
            return definition.IsLinear
                ? OrientedRect.FromSegment(record.start, record.end, definition.width)
                : new OrientedRect(new Vector2(record.start.x, record.start.z), definition.footprint, record.yaw);
        }

        public void FindInArea(Rect area, List<PlacedRecord> results)
        {
            _query.Clear();
            _grid.Query(area, _query);
            foreach (int id in _query)
                results.Add(_records[id]);
        }

        /// <summary>¿Hay un edificio o un camino en este punto? Decide dónde no crece la hierba.</summary>
        public bool IsGroundCovered(Vector2 point) => TryFindAt(point, 0.25f, d => d.CoversGround, out _);

        public bool TryFindPath(Vector2 point, out PlacedRecord path) => TryFindAt(point, 0f, d => d.kind == BuildableKind.Path, out path);

        /// <summary>Extremo de tramo más próximo del mismo tipo de línea, para enlazar vallas y caminos.</summary>
        public bool TryFindJoint(BuildableDefinition definition, Vector3 point, float radius, out Vector3 joint)
        {
            joint = default;
            float best = radius;
            _query.Clear();
            _grid.Query(new Rect(point.x - radius, point.z - radius, radius * 2f, radius * 2f), _query);
            foreach (int id in _query)
            {
                PlacedRecord record = _records[id];
                BuildableDefinition other = Catalog.Get(record.definition);
                if (!other.IsLinear || other.IsFenceLike != definition.IsFenceLike)
                    continue;
                foreach (Vector3 candidate in new[] { record.start, record.end })
                {
                    float distance = new Vector2(candidate.x - point.x, candidate.z - point.z).magnitude;
                    if (distance <= best)
                    {
                        best = distance;
                        joint = candidate;
                    }
                }
            }
            return best < radius;
        }

        public ConstructionSnapshot Capture() => new ConstructionSnapshot
        {
            nextId = _nextId,
            records = _records.Values.OrderBy(r => r.id).ToArray(),
            removedVegetation = _removedVegetation.OrderBy(i => i).ToArray(),
        };

        /// <summary>Sustituye todo lo construido. Devuelve cuántas piezas se han omitido por no existir ya en el catálogo.</summary>
        public int Restore(ConstructionSnapshot snapshot)
        {
            PlacedRecord[] known = snapshot.records.Where(r => Catalog.TryGet(r.definition, out _)).ToArray();
            var target = new HashSet<int>(snapshot.removedVegetation);
            Apply(new ConstructionChange
            {
                Removed = _records.Values.ToArray(),
                Added = known,
                ClearedVegetation = target.Except(_removedVegetation).ToArray(),
                RestoredVegetation = _removedVegetation.Except(target).ToArray(),
            });
            _nextId = Mathf.Max(snapshot.nextId, known.Length == 0 ? 1 : known.Max(r => r.id) + 1);
            return snapshot.records.Length - known.Length;
        }

        bool TryFindAt(Vector2 point, float margin, Func<BuildableDefinition, bool> filter, out PlacedRecord found)
        {
            _query.Clear();
            _grid.Query(new Rect(point - Vector2.one * margin, Vector2.one * (margin * 2f)), _query);
            foreach (int id in _query)
            {
                found = _records[id];
                if (filter(Catalog.Get(found.definition)) && FootprintOf(found).Contains(point, margin))
                    return true;
            }
            found = default;
            return false;
        }
    }
}
