using System.Collections.Generic;
using UnityEngine;

namespace ImperioAnimal.Core
{
    /// <summary>Índice espacial: encuentra lo que hay en una zona sin recorrer todo el mundo.</summary>
    public sealed class SpatialGrid
    {
        readonly float _cellSize;
        readonly Dictionary<(int, int), List<int>> _cells = new Dictionary<(int, int), List<int>>();
        readonly Dictionary<int, Rect> _bounds = new Dictionary<int, Rect>();
        readonly HashSet<int> _seen = new HashSet<int>();

        public SpatialGrid(float cellSize) => _cellSize = cellSize;

        public void Add(int id, Rect bounds)
        {
            _bounds.Add(id, bounds);
            RectInt range = CellsOf(bounds);
            for (int y = range.yMin; y <= range.yMax; y++)
            {
                for (int x = range.xMin; x <= range.xMax; x++)
                {
                    if (!_cells.TryGetValue((x, y), out List<int> cell))
                        _cells[(x, y)] = cell = new List<int>();
                    cell.Add(id);
                }
            }
        }

        public void Remove(int id)
        {
            if (!_bounds.Remove(id, out Rect bounds))
                return;
            RectInt range = CellsOf(bounds);
            for (int y = range.yMin; y <= range.yMax; y++)
            {
                for (int x = range.xMin; x <= range.xMax; x++)
                    _cells[(x, y)].Remove(id);
            }
        }

        /// <summary>Añade a <paramref name="results"/> los elementos cuya caja toca la zona, sin repetir.</summary>
        public void Query(Rect area, List<int> results)
        {
            _seen.Clear();
            RectInt range = CellsOf(area);
            for (int y = range.yMin; y <= range.yMax; y++)
            {
                for (int x = range.xMin; x <= range.xMax; x++)
                {
                    if (!_cells.TryGetValue((x, y), out List<int> cell))
                        continue;
                    foreach (int id in cell)
                    {
                        if (_seen.Add(id) && Touches(_bounds[id], area))
                            results.Add(id);
                    }
                }
            }
        }

        static bool Touches(Rect a, Rect b) => a.xMin <= b.xMax && b.xMin <= a.xMax && a.yMin <= b.yMax && b.yMin <= a.yMax;

        /// <summary>Celdas primera y última, ambas incluidas.</summary>
        RectInt CellsOf(Rect r)
        {
            int x0 = Mathf.FloorToInt(r.xMin / _cellSize), y0 = Mathf.FloorToInt(r.yMin / _cellSize);
            return new RectInt(x0, y0, Mathf.FloorToInt(r.xMax / _cellSize) - x0, Mathf.FloorToInt(r.yMax / _cellSize) - y0);
        }
    }
}
