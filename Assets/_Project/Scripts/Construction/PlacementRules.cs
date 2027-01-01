using System;
using System.Collections.Generic;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Construction
{
    public enum PlacementIssue
    {
        None,
        OutsideArea,
        Water,
        TooSteep,
        Overlap,
        TooShort,
        TooLong,
        NeedsFence,
        AnimalInTheWay,
        NoMoney,
    }

    /// <summary>Decide si una pieza cabe en un sitio. No modifica nada.</summary>
    public sealed class PlacementRules
    {
        public const float MaxLineLength = 150f;
        const float WaterMargin = 0.25f;
        const float MaxLinearSlope = 0.75f;
        const float TouchTolerance = 0.12f;

        readonly ConstructionState _state;
        readonly IWorldGround _ground;
        readonly List<PlacedRecord> _nearby = new List<PlacedRecord>();

        /// <summary>Consulta opcional: ¿hay algún ser vivo en esta zona?</summary>
        public Func<OrientedRect, bool> IsOccupied { get; set; }

        public PlacementRules(ConstructionState state, IWorldGround ground)
        {
            _state = state;
            _ground = ground;
        }

        /// <summary>Altura a la que se apoya un objeto: la más alta del terreno bajo su huella.</summary>
        public float RestingHeight(BuildableDefinition definition, Vector2 position, float yaw)
        {
            MeasureGround(new OrientedRect(position, definition.footprint, yaw), out _, out float highest);
            return highest;
        }

        /// <param name="ignoreId">Pieza que se está moviendo o sustituyendo.</param>
        public PlacementIssue Check(in PlacedRecord record, int ignoreId = 0)
        {
            BuildableDefinition definition = _state.Catalog.Get(record.definition);
            OrientedRect footprint = _state.FootprintOf(record);

            Rect bounds = footprint.Bounds(), area = _ground.PlayableArea;
            if (bounds.xMin < area.xMin || bounds.yMin < area.yMin || bounds.xMax > area.xMax || bounds.yMax > area.yMax)
                return PlacementIssue.OutsideArea;

            MeasureGround(footprint, out float lowest, out float highest);
            if (lowest < _ground.WaterLevel + WaterMargin)
                return PlacementIssue.Water;

            bool steep = definition.IsLinear
                ? Mathf.Abs(record.end.y - record.start.y) > record.Length * MaxLinearSlope
                : highest - lowest > definition.maxHeightDifference;
            if (steep)
                return PlacementIssue.TooSteep;

            _nearby.Clear();
            _state.FindInArea(bounds, _nearby);
            foreach (PlacedRecord other in _nearby)
            {
                if (other.id != ignoreId && Conflicts(definition, record, footprint, other))
                    return PlacementIssue.Overlap;
            }
            if (definition.kind != BuildableKind.Path && IsOccupied != null && IsOccupied(footprint))
                return PlacementIssue.AnimalInTheWay;
            return PlacementIssue.None;
        }

        bool Conflicts(BuildableDefinition definition, in PlacedRecord record, in OrientedRect footprint, in PlacedRecord other)
        {
            BuildableDefinition otherDefinition = _state.Catalog.Get(other.definition);
            if (!definition.IsLinear || !otherDefinition.IsLinear)
                return footprint.Overlaps(_state.FootprintOf(other), TouchTolerance);

            // Las líneas pueden cruzarse y una valla puede atravesar un camino. Lo único prohibido es repetir un tramo.
            return definition.IsFenceLike == otherDefinition.IsFenceLike && IsDuplicate(record, other, definition.IsFenceLike ? 0.3f : definition.width * 0.3f);
        }

        static bool IsDuplicate(in PlacedRecord a, in PlacedRecord b, float tolerance)
        {
            OrientedRect ra = OrientedRect.FromSegment(a.start, a.end, tolerance * 2f), rb = OrientedRect.FromSegment(b.start, b.end, tolerance * 2f);
            bool parallel = Mathf.Abs(Vector2.Dot(ra.AxisX, rb.AxisY)) < 0.17f;
            return parallel && (ra.Contains(rb.Center) || rb.Contains(ra.Center));
        }

        void MeasureGround(in OrientedRect area, out float lowest, out float highest)
        {
            lowest = float.PositiveInfinity;
            highest = float.NegativeInfinity;
            int columns = Samples(area.HalfSize.x), rows = Samples(area.HalfSize.y);
            for (int i = 0; i < columns; i++)
            {
                for (int k = 0; k < rows; k++)
                {
                    Vector2 p = area.Point(i * 2f / (columns - 1) - 1f, k * 2f / (rows - 1) - 1f);
                    float height = _ground.GetHeight(p.x, p.y);
                    lowest = Mathf.Min(lowest, height);
                    highest = Mathf.Max(highest, height);
                }
            }
        }

        /// <summary>Una muestra cada metro y medio como máximo, y siempre los dos bordes.</summary>
        static int Samples(float halfSize) => Mathf.Max(2, Mathf.CeilToInt(halfSize * 2f / 1.5f) + 1);
    }
}
