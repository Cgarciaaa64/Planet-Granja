using System;
using System.Collections.Generic;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>Por dónde pueden caminar los animales.</summary>
    public interface INavigation
    {
        /// <summary>Aumenta cada vez que cambia algún obstáculo.</summary>
        int Version { get; }

        bool IsWalkable(Vector2 point);

        /// <summary>¿Hay sitio libre alrededor? Evita que un animal grande se pare pegado a una valla.</summary>
        bool HasClearance(Vector2 point, float radius);

        bool TryFindNearestWalkable(Vector2 point, float radius, out Vector2 found);

        /// <param name="crowd">Animales quietos que conviene rodear: x, z y radio.</param>
        bool TryFindPath(Vector2 from, Vector2 to, IReadOnlyList<Vector3> crowd, List<Vector2> path);
    }

    /// <summary>Origen de los obstáculos que cambian durante la partida.</summary>
    public interface INavObstacles
    {
        /// <summary>Añade los rectángulos y los círculos (x, z, radio) que tocan la zona.</summary>
        void Collect(Rect area, List<OrientedRect> rects, List<Vector3> circles);

        event Action<Rect> Changed;
    }

    /// <summary>
    /// Cuadrícula de medio metro calculada por bloques, solo donde hace falta. Al construir se recalculan
    /// únicamente los bloques afectados. No usa objetos de la escena, así que sirve para animales sin cuerpo visible.
    /// </summary>
    public sealed class NavGrid : INavigation
    {
        const float Cell = 0.5f;
        const int ChunkCells = 64;
        const float ChunkSize = Cell * ChunkCells;
        const float BodyRadius = 0.5f;
        const float MaxSlope = 0.8f;
        const float WaterMargin = 0.12f;
        /// <summary>Lado de la zona de búsqueda: hasta 64 m en cada dirección.</summary>
        const int Window = 256;
        const float Diagonal = 1.41421356f;

        sealed class Chunk
        {
            public bool[] Terrain;
            public bool[] Free;
        }

        static readonly (int x, int y)[] Neighbours = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };

        readonly IWorldGround _ground;
        readonly INavObstacles _obstacles;
        readonly Dictionary<(int, int), Chunk> _chunks = new Dictionary<(int, int), Chunk>();
        readonly List<OrientedRect> _rects = new List<OrientedRect>();
        readonly List<Vector3> _circles = new List<Vector3>();

        // Memoria de trabajo de la búsqueda, reutilizada para no generar basura.
        readonly float[] _cost = new float[Window * Window];
        readonly int[] _parent = new int[Window * Window];
        readonly int[] _stamp = new int[Window * Window];
        readonly bool[] _closed = new bool[Window * Window];
        readonly List<(float priority, int node)> _open = new List<(float, int)>();
        int _search;

        public NavGrid(IWorldGround ground, INavObstacles obstacles)
        {
            _ground = ground;
            _obstacles = obstacles;
            obstacles.Changed += Invalidate;
        }

        public int Version { get; private set; }

        public bool IsWalkable(Vector2 point) => IsFree(Mathf.FloorToInt(point.x / Cell), Mathf.FloorToInt(point.y / Cell));

        public bool HasClearance(Vector2 point, float radius)
        {
            if (!IsWalkable(point))
                return false;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                if (!IsWalkable(point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius))
                    return false;
            }
            return true;
        }

        public bool TryFindNearestWalkable(Vector2 point, float radius, out Vector2 found)
        {
            found = point;
            if (IsWalkable(point))
                return true;
            int cx = Mathf.FloorToInt(point.x / Cell), cy = Mathf.FloorToInt(point.y / Cell), reach = Mathf.CeilToInt(radius / Cell);
            float best = float.PositiveInfinity;
            for (int y = cy - reach; y <= cy + reach; y++)
            {
                for (int x = cx - reach; x <= cx + reach; x++)
                {
                    Vector2 center = CenterOf(x, y);
                    float distance = (center - point).sqrMagnitude;
                    if (distance < best && distance <= radius * radius && IsFree(x, y))
                    {
                        best = distance;
                        found = center;
                    }
                }
            }
            return !float.IsPositiveInfinity(best);
        }

        public bool TryFindPath(Vector2 from, Vector2 to, IReadOnlyList<Vector3> crowd, List<Vector2> path)
        {
            path.Clear();
            if (!IsWalkable(to) || !TryFindNearestWalkable(from, 3f, out Vector2 start))
                return false;
            if (HasLineOfSight(start, to) && !CrowdBlocks(start, to, crowd))
            {
                if (start != from)
                    path.Add(start);
                path.Add(to);
                return true;
            }

            int sx = Mathf.FloorToInt(start.x / Cell), sy = Mathf.FloorToInt(start.y / Cell);
            int originX = sx - Window / 2, originY = sy - Window / 2;
            int gx = Mathf.FloorToInt(to.x / Cell) - originX, gy = Mathf.FloorToInt(to.y / Cell) - originY;
            if (gx < 0 || gy < 0 || gx >= Window || gy >= Window)
                return false;

            _search++;
            _open.Clear();
            int startNode = Window / 2 * Window + Window / 2, goalNode = gy * Window + gx;
            Visit(startNode, 0f, -1, Heuristic(Window / 2, Window / 2, gx, gy));
            while (_open.Count > 0)
            {
                int node = Pop();
                if (_closed[node])
                    continue;
                _closed[node] = true;
                if (node == goalNode)
                {
                    BuildPath(goalNode, originX, originY, from, start, to, path);
                    return true;
                }
                int nx = node % Window, ny = node / Window;
                foreach ((int dx, int dy) in Neighbours)
                {
                    int x = nx + dx, y = ny + dy;
                    if (x < 0 || y < 0 || x >= Window || y >= Window || !IsFree(originX + x, originY + y))
                        continue;
                    bool diagonal = dx != 0 && dy != 0;
                    if (diagonal && (!IsFree(originX + nx + dx, originY + ny) || !IsFree(originX + nx, originY + ny + dy)))
                        continue;
                    int next = y * Window + x;
                    if (_stamp[next] == _search && _closed[next])
                        continue;
                    float cost = _cost[node] + (diagonal ? Diagonal : 1f) + CrowdCost(CenterOf(originX + x, originY + y), crowd);
                    if (_stamp[next] != _search || cost < _cost[next])
                        Visit(next, cost, node, cost + Heuristic(x, y, gx, gy));
                }
            }
            return false;
        }

        public bool HasLineOfSight(Vector2 a, Vector2 b)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / (Cell * 0.4f));
            for (int i = 0; i <= steps; i++)
            {
                if (!IsWalkable(steps == 0 ? a : Vector2.Lerp(a, b, i / (float)steps)))
                    return false;
            }
            return true;
        }

        void BuildPath(int goal, int originX, int originY, Vector2 from, Vector2 start, Vector2 to, List<Vector2> path)
        {
            var cells = new List<Vector2> { to };
            for (int node = _parent[goal]; node >= 0; node = _parent[node])
                cells.Add(CenterOf(originX + node % Window, originY + node / Window));
            cells[^1] = start;
            cells.Reverse();
            if (start != from)
                path.Add(start);
            // Quita los puntos intermedios que se pueden atajar en línea recta.
            int anchor = 0;
            while (anchor < cells.Count - 1)
            {
                int far = anchor + 1;
                while (far + 1 < cells.Count && HasLineOfSight(cells[anchor], cells[far + 1]))
                    far++;
                path.Add(cells[far]);
                anchor = far;
            }
        }

        static float CrowdCost(Vector2 point, IReadOnlyList<Vector3> crowd)
        {
            float cost = 0f;
            for (int i = 0; i < crowd.Count; i++)
            {
                if ((new Vector2(crowd[i].x, crowd[i].y) - point).sqrMagnitude < crowd[i].z * crowd[i].z)
                    cost += 12f; // Muy caro, pero no imposible: un animal no debe encerrar a otro.
            }
            return cost;
        }

        static bool CrowdBlocks(Vector2 a, Vector2 b, IReadOnlyList<Vector3> crowd)
        {
            Vector2 along = b - a;
            for (int i = 0; i < crowd.Count; i++)
            {
                var center = new Vector2(crowd[i].x, crowd[i].y);
                float t = along.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(center - a, along) / along.sqrMagnitude);
                if ((a + along * t - center).sqrMagnitude < crowd[i].z * crowd[i].z)
                    return true;
            }
            return false;
        }

        static float Heuristic(int x, int y, int gx, int gy)
        {
            int dx = Math.Abs(x - gx), dy = Math.Abs(y - gy);
            return Math.Max(dx, dy) + (Diagonal - 1f) * Math.Min(dx, dy);
        }

        void Visit(int node, float cost, int parent, float priority)
        {
            _stamp[node] = _search;
            _closed[node] = false;
            _cost[node] = cost;
            _parent[node] = parent;
            _open.Add((priority, node));
            int i = _open.Count - 1;
            while (i > 0 && _open[(i - 1) / 2].priority > _open[i].priority)
            {
                (_open[i], _open[(i - 1) / 2]) = (_open[(i - 1) / 2], _open[i]);
                i = (i - 1) / 2;
            }
        }

        int Pop()
        {
            int top = _open[0].node;
            _open[0] = _open[^1];
            _open.RemoveAt(_open.Count - 1);
            for (int i = 0; ;)
            {
                int left = i * 2 + 1, right = left + 1, least = i;
                if (left < _open.Count && _open[left].priority < _open[least].priority)
                    least = left;
                if (right < _open.Count && _open[right].priority < _open[least].priority)
                    least = right;
                if (least == i)
                    return top;
                (_open[i], _open[least]) = (_open[least], _open[i]);
                i = least;
            }
        }

        static Vector2 CenterOf(int x, int y) => new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);

        bool IsFree(int x, int y)
        {
            int chunkX = x >= 0 ? x / ChunkCells : (x + 1) / ChunkCells - 1, chunkY = y >= 0 ? y / ChunkCells : (y + 1) / ChunkCells - 1;
            if (!_chunks.TryGetValue((chunkX, chunkY), out Chunk chunk))
                _chunks[(chunkX, chunkY)] = chunk = new Chunk { Terrain = ScanTerrain(chunkX, chunkY) };
            chunk.Free ??= ScanObstacles(chunk.Terrain, chunkX, chunkY);
            return chunk.Free[(y - chunkY * ChunkCells) * ChunkCells + x - chunkX * ChunkCells];
        }

        bool[] ScanTerrain(int chunkX, int chunkY)
        {
            // El terreno tiene un dato por metro: basta con muestrear a esa distancia.
            const int side = ChunkCells / 2;
            float originX = chunkX * ChunkSize, originY = chunkY * ChunkSize;
            var heights = new float[side + 1, side + 1];
            for (int y = 0; y <= side; y++)
            {
                for (int x = 0; x <= side; x++)
                    heights[y, x] = _ground.GetHeight(originX + x, originY + y);
            }
            Rect area = _ground.PlayableArea;
            var walkable = new bool[ChunkCells * ChunkCells];
            for (int y = 0; y < ChunkCells; y++)
            {
                for (int x = 0; x < ChunkCells; x++)
                {
                    int hx = x / 2, hy = y / 2;
                    float a = heights[hy, hx], b = heights[hy, hx + 1], c = heights[hy + 1, hx];
                    var center = new Vector2(originX + (x + 0.5f) * Cell, originY + (y + 0.5f) * Cell);
                    bool dry = Mathf.Min(a, b, c, heights[hy + 1, hx + 1]) > _ground.WaterLevel + WaterMargin;
                    bool gentle = (b - a) * (b - a) + (c - a) * (c - a) < MaxSlope * MaxSlope;
                    walkable[y * ChunkCells + x] = dry && gentle && area.Contains(center);
                }
            }
            return walkable;
        }

        bool[] ScanObstacles(bool[] terrain, int chunkX, int chunkY)
        {
            var free = (bool[])terrain.Clone();
            float originX = chunkX * ChunkSize, originY = chunkY * ChunkSize;
            _rects.Clear();
            _circles.Clear();
            _obstacles.Collect(new Rect(originX - BodyRadius, originY - BodyRadius, ChunkSize + BodyRadius * 2f, ChunkSize + BodyRadius * 2f), _rects, _circles);

            foreach (OrientedRect rect in _rects)
                Block(rect.Bounds(BodyRadius), p => rect.Contains(p, BodyRadius));
            foreach (Vector3 circle in _circles)
            {
                var center = new Vector2(circle.x, circle.y);
                float radius = circle.z + BodyRadius;
                Block(new Rect(center - Vector2.one * radius, Vector2.one * (radius * 2f)), p => (p - center).sqrMagnitude <= radius * radius);
            }
            return free;

            void Block(Rect bounds, Func<Vector2, bool> covers)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((bounds.xMin - originX) / Cell)), x1 = Mathf.Min(ChunkCells - 1, Mathf.FloorToInt((bounds.xMax - originX) / Cell));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((bounds.yMin - originY) / Cell)), y1 = Mathf.Min(ChunkCells - 1, Mathf.FloorToInt((bounds.yMax - originY) / Cell));
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        if (covers(new Vector2(originX + (x + 0.5f) * Cell, originY + (y + 0.5f) * Cell)))
                            free[y * ChunkCells + x] = false;
                    }
                }
            }
        }

        void Invalidate(Rect area)
        {
            Version++;
            int x0 = Mathf.FloorToInt((area.xMin - BodyRadius) / ChunkSize), x1 = Mathf.FloorToInt((area.xMax + BodyRadius) / ChunkSize);
            int y0 = Mathf.FloorToInt((area.yMin - BodyRadius) / ChunkSize), y1 = Mathf.FloorToInt((area.yMax + BodyRadius) / ChunkSize);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (_chunks.TryGetValue((x, y), out Chunk chunk))
                        chunk.Free = null;
                }
            }
        }
    }
}
