using System;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.World
{
    /// <summary>Quita y devuelve la hierba del terreno. Trabaja sobre copias: el mundo original no se altera.</summary>
    [RequireComponent(typeof(WorldRuntime))]
    public sealed class GroundCover : MonoBehaviour, IGroundCover
    {
        TerrainData[] _original;
        WorldRuntime _world;

        void Awake()
        {
            _world = GetComponent<WorldRuntime>();
            _original = new TerrainData[_world.TileCount];
        }

        public void Refresh(Rect area, Func<Vector2, bool> isCovered)
        {
            for (int i = 0; i < _world.TileCount; i++)
            {
                Terrain tile = _world.GetTile(i);
                Vector3 origin = tile.transform.position;
                TerrainData data = _original[i] != null ? _original[i] : tile.terrainData;
                float cell = data.size.x / data.detailResolution;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((area.xMin - origin.x) / cell)), x1 = Mathf.Min(data.detailResolution, Mathf.CeilToInt((area.xMax - origin.x) / cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((area.yMin - origin.z) / cell)), z1 = Mathf.Min(data.detailResolution, Mathf.CeilToInt((area.yMax - origin.z) / cell));
                if (x0 >= x1 || z0 >= z1)
                    continue;

                if (_original[i] == null)
                {
                    _original[i] = data;
                    tile.terrainData = Instantiate(data);
                }

                int width = x1 - x0, depth = z1 - z0;
                var covered = new bool[depth, width];
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                        covered[z, x] = isCovered(new Vector2(origin.x + (x0 + x + 0.5f) * cell, origin.z + (z0 + z + 0.5f) * cell));
                }
                for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
                {
                    int[,] amounts = data.GetDetailLayer(x0, z0, width, depth, layer);
                    for (int z = 0; z < depth; z++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            if (covered[z, x])
                                amounts[z, x] = 0;
                        }
                    }
                    tile.terrainData.SetDetailLayer(x0, z0, layer, amounts);
                }
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < _original.Length; i++)
            {
                if (_original[i] != null && _world.GetTile(i) != null)
                    Destroy(_world.GetTile(i).terrainData);
            }
        }
    }
}
