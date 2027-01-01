using System;
using System.Collections.Generic;
using ImperioAnimal.Construction;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>Traduce lo construido y la vegetación a obstáculos. Una puerta abierta deja pasar; solo estorba su hoja.</summary>
    public sealed class FarmObstacles : INavObstacles
    {
        readonly ConstructionState _construction;
        readonly IVegetation _vegetation;
        readonly List<PlacedRecord> _records = new List<PlacedRecord>();

        public FarmObstacles(ConstructionState construction, IVegetation vegetation)
        {
            _construction = construction;
            _vegetation = vegetation;
            construction.Changed += OnConstructionChanged;
        }

        public event Action<Rect> Changed;

        public void Collect(Rect area, List<OrientedRect> rects, List<Vector3> circles)
        {
            _records.Clear();
            // Margen: la hoja de una puerta abierta sobresale de su propia huella.
            _construction.FindInArea(new Rect(area.x - 5f, area.y - 5f, area.width + 10f, area.height + 10f), _records);
            foreach (PlacedRecord record in _records)
            {
                BuildableDefinition definition = _construction.Catalog.Get(record.definition);
                if (definition.kind == BuildableKind.Path)
                    continue;
                OrientedRect footprint = _construction.FootprintOf(record);
                if (record.open)
                {
                    Vector3 leaf = Quaternion.Euler(0f, LinearPanel.OpenAngle, 0f) * (record.end - record.start);
                    rects.Add(OrientedRect.FromSegment(record.start, record.start + leaf, 0.1f));
                }
                else if (definition.walls.Length > 0)
                {
                    foreach (Rect wall in definition.walls)
                        rects.Add(new OrientedRect(footprint.Center + footprint.AxisX * wall.center.x + footprint.AxisY * wall.center.y, wall.size, record.yaw));
                }
                else
                {
                    rects.Add(footprint);
                }
            }
            _vegetation.CollectTrunks(area, circles);
        }

        void OnConstructionChanged(ConstructionChange change)
        {
            foreach (PlacedRecord record in change.Removed)
                Notify(record);
            foreach (PlacedRecord record in change.Added)
                Notify(record);
        }

        void Notify(in PlacedRecord record)
        {
            BuildableDefinition definition = _construction.Catalog.Get(record.definition);
            float margin = definition.clearMargin + (definition.kind == BuildableKind.Gate ? record.Length : 0f);
            Changed?.Invoke(_construction.FootprintOf(record).Bounds(margin));
        }
    }
}
