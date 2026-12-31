using System;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.World
{
    /// <summary>Mundo cargado: conoce sus teselas y responde a consultas sobre el suelo.</summary>
    public sealed class WorldRuntime : MonoBehaviour, IWorldGround
    {
        [SerializeField] WorldDefinition definition;
        [Tooltip("Ordenadas por filas: índice = z * teselasPorLado + x.")]
        [SerializeField] Terrain[] tiles = Array.Empty<Terrain>();

        TerrainCollider[] _colliders;

        public WorldDefinition Definition => definition;
        public int TileCount => tiles.Length;
        public Terrain GetTile(int index) => tiles[index];
        public Rect PlayableArea => definition.PlayableArea;
        public float WaterLevel => definition.waterLevel;

        public void Configure(WorldDefinition worldDefinition, Terrain[] worldTiles)
        {
            definition = worldDefinition;
            tiles = worldTiles;
        }

        void Awake()
        {
            int side = definition.tilesPerSide;
            if (tiles.Length != side * side)
                throw new InvalidOperationException($"El mundo espera {side * side} teselas y la escena tiene {tiles.Length}. Regenera el mundo.");

            _colliders = new TerrainCollider[tiles.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                _colliders[i] = tiles[i].GetComponent<TerrainCollider>();
                int x = i % side, z = i / side;
                // Los vecinos evitan grietas entre teselas con distinto nivel de detalle.
                tiles[i].SetNeighbors(TileAt(x - 1, z), TileAt(x, z + 1), TileAt(x + 1, z), TileAt(x, z - 1));
            }
        }

        public float GetHeight(float x, float z)
        {
            float half = definition.WorldSize * 0.5f;
            Terrain tile = TileAt(Mathf.FloorToInt((x + half) / definition.tileSize), Mathf.FloorToInt((z + half) / definition.tileSize));
            return tile == null ? WaterLevel : tile.SampleHeight(new Vector3(x, 0f, z)) + tile.transform.position.y;
        }

        public bool TryRaycast(Ray ray, float maxDistance, out Vector3 point)
        {
            float nearest = float.PositiveInfinity;
            foreach (TerrainCollider tileCollider in _colliders)
            {
                if (tileCollider.Raycast(ray, out RaycastHit hit, Mathf.Min(maxDistance, nearest)))
                    nearest = hit.distance;
            }

            var water = new Plane(Vector3.up, new Vector3(0f, WaterLevel, 0f));
            if (water.Raycast(ray, out float enter) && enter < Mathf.Min(maxDistance, nearest))
                nearest = enter;

            bool found = !float.IsPositiveInfinity(nearest);
            point = found ? ray.GetPoint(nearest) : default;
            return found;
        }

        Terrain TileAt(int x, int z)
        {
            int side = definition.tilesPerSide;
            return x < 0 || z < 0 || x >= side || z >= side ? null : tiles[z * side + x];
        }
    }
}
