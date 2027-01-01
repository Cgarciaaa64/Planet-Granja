using System.Collections.Generic;
using System.Threading.Tasks;
using ImperioAnimal.Core;
using ImperioAnimal.World;
using UnityEditor;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Convierte <see cref="TerrainSampler"/> en teselas de terreno y en un mapa de vegetación.</summary>
    static class TerrainBaker
    {
        const int HeightResolution = 513;
        const int SplatResolution = 512;
        const int DetailResolution = 512;

        public const string VegetationPath = Paths.Terrain + "/VegetationMap.asset";

        public static string TilePath(int x, int z) => $"{Paths.Terrain}/Tile_{x}_{z}.asset";

        struct Cell
        {
            public float Height, Slope;
            public GroundWeights Ground;
        }

        public static TerrainData[] BakeTiles(WorldDefinition world, VegetationFactory.Library plants)
        {
            var sampler = new TerrainSampler(world);
            TerrainLayer[] layers =
            {
                Layer("Grass", 6.5f, 0.9f), Layer("Meadow", 9f, 0.9f), Layer("Forest", 5f, 1f), Layer("Rock", 14f, 1.1f), Layer("Sand", 6f, 0.8f),
            };
            DetailPrototype[] details =
            {
                Detail(plants.Grass, 0.75f, 1.25f), Detail(plants.MeadowGrass, 0.7f, 1.2f), Detail(plants.Flowers, 0.7f, 1.05f),
            };

            int side = world.tilesPerSide;
            var tiles = new TerrainData[side * side];
            for (int i = 0; i < tiles.Length; i++)
            {
                int tileX = i % side, tileZ = i / side;
                EditorUtility.DisplayProgressBar("Imperio Animal", $"Terreno {i + 1} de {tiles.Length}", i / (float)tiles.Length);
                tiles[i] = BakeTile(world, sampler, world.GetTileOrigin(tileX, tileZ), TilePath(tileX, tileZ), layers, details, i);
            }
            EditorUtility.ClearProgressBar();
            return tiles;
        }

        static TerrainData BakeTile(WorldDefinition world, TerrainSampler sampler, Vector3 origin, string path, TerrainLayer[] layers, DetailPrototype[] details, int seed)
        {
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, path);
            }
            data.heightmapResolution = HeightResolution;
            data.alphamapResolution = SplatResolution;
            data.baseMapResolution = 512;
            data.size = new Vector3(world.tileSize, world.maxHeight, world.tileSize);

            var heights = new float[HeightResolution, HeightResolution];
            float heightStep = world.tileSize / (HeightResolution - 1);
            Parallel.For(0, HeightResolution, z =>
            {
                for (int x = 0; x < HeightResolution; x++)
                    heights[z, x] = sampler.Height(origin.x + x * heightStep, origin.z + z * heightStep) / world.maxHeight;
            });
            data.SetHeights(0, 0, heights);

            var cells = new Cell[SplatResolution, SplatResolution];
            var splat = new float[SplatResolution, SplatResolution, 5];
            float cellSize = world.tileSize / SplatResolution;
            Parallel.For(0, SplatResolution, z =>
            {
                for (int x = 0; x < SplatResolution; x++)
                {
                    float wx = origin.x + (x + 0.5f) * cellSize, wz = origin.z + (z + 0.5f) * cellSize;
                    var cell = new Cell { Height = sampler.Height(wx, wz), Slope = sampler.SlopeDegrees(wx, wz) };
                    cell.Ground = sampler.Ground(wx, wz, cell.Height, cell.Slope);
                    cells[z, x] = cell;
                    splat[z, x, 0] = cell.Ground.Grass;
                    splat[z, x, 1] = cell.Ground.Meadow;
                    splat[z, x, 2] = cell.Ground.Forest;
                    splat[z, x, 3] = cell.Ground.Rock;
                    splat[z, x, 4] = cell.Ground.Sand;
                }
            });
            data.terrainLayers = layers;
            data.SetAlphamaps(0, 0, splat);

            data.SetDetailResolution(DetailResolution, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.detailPrototypes = details;
            var grass = new int[DetailResolution, DetailResolution];
            var meadow = new int[DetailResolution, DetailResolution];
            var flowers = new int[DetailResolution, DetailResolution];
            for (int z = 0; z < DetailResolution; z++)
            {
                for (int x = 0; x < DetailResolution; x++)
                {
                    Cell cell = cells[z, x];
                    if (cell.Height < world.waterLevel + 0.7f)
                        continue;
                    float roll = Noise.Hash01(x, z, seed + 900);
                    grass[z, x] = Mathf.FloorToInt((cell.Ground.Grass + cell.Ground.Forest * 0.25f) * 1.9f + roll * 1.6f);
                    meadow[z, x] = Mathf.FloorToInt(cell.Ground.Meadow * (0.9f + Noise.Hash01(x, z, seed + 901) * 2.6f));
                    float bloom = Noise.Fbm((origin.x + x) / 24f, (origin.z + z) / 24f, 2, 77);
                    flowers[z, x] = bloom > 0.18f && cell.Ground.Grass + cell.Ground.Meadow > 0.75f && Noise.Hash01(x, z, seed + 902) < 0.3f ? 1 : 0;
                }
            }
            data.SetDetailLayer(0, 0, 0, grass);
            data.SetDetailLayer(0, 0, 1, meadow);
            data.SetDetailLayer(0, 0, 2, flowers);
            EditorUtility.SetDirty(data);
            return data;
        }

        public static VegetationMap BakeVegetation(WorldDefinition world, VegetationFactory.Library plants)
        {
            var prototypes = new List<GameObject>();
            int Group(GameObject[] group)
            {
                int first = prototypes.Count;
                prototypes.AddRange(group);
                return first;
            }
            int oaks = Group(plants.Oaks), birches = Group(plants.Birches), pines = Group(plants.Pines), shrubs = Group(plants.Shrubs), rocks = Group(plants.Rocks);

            const float spacing = 5.2f;
            var sampler = new TerrainSampler(world);
            int count = Mathf.FloorToInt(world.WorldSize / spacing);
            float start = -world.WorldSize * 0.5f;
            int seed = world.seed + 500;
            var rows = new List<VegetationInstance>[count];
            Parallel.For(0, count, row =>
            {
                var list = rows[row] = new List<VegetationInstance>();
                for (int column = 0; column < count; column++)
                {
                    float R(int salt) => Noise.Hash01(column, row, seed + salt);
                    float x = start + (column + 0.5f + (R(0) - 0.5f) * 0.75f) * spacing;
                    float z = start + (row + 0.5f + (R(1) - 0.5f) * 0.75f) * spacing;
                    float height = sampler.Height(x, z);
                    if (height < world.waterLevel + 1f)
                        continue;
                    float slope = sampler.SlopeDegrees(x, z);
                    float density = sampler.ForestDensity(x, z, height, slope);
                    float open = 1f - sampler.Meadow(x, z);
                    float roll = R(2), pick = R(3);

                    int prototype;
                    float scale, sink = 0f;
                    if (roll < density * 0.5f + (slope < 28f && height < 130f ? 0.0045f * open : 0f))
                    {
                        float pineShare = Mathf.Clamp01((height - 38f) / 45f + Noise.Fbm(x / 120f, z / 120f, 2, seed + 9) * 1.6f);
                        if (pick < pineShare)
                            prototype = pines + (int)(R(4) * plants.Pines.Length);
                        else if (R(5) < 0.3f)
                            prototype = birches + (int)(R(4) * plants.Birches.Length);
                        else
                            prototype = oaks + (int)(R(4) * plants.Oaks.Length);
                        scale = Mathf.Lerp(0.72f, 1.22f, R(6));
                    }
                    else if (roll > 1f - (0.012f + density * 0.09f) * open && slope < 35f)
                    {
                        prototype = shrubs + (int)(R(4) * plants.Shrubs.Length);
                        scale = Mathf.Lerp(0.6f, 1.25f, R(6));
                    }
                    else if (pick < 0.0025f + (slope > 26f ? 0.05f : 0f) && open > 0.5f)
                    {
                        prototype = rocks + (int)(R(4) * plants.Rocks.Length);
                        scale = Mathf.Lerp(0.35f, slope > 26f ? 2.6f : 1.3f, R(6) * R(7));
                        sink = scale * 0.25f;
                    }
                    else
                    {
                        continue;
                    }
                    list.Add(new VegetationInstance { prototype = prototype, position = new Vector3(x, height - sink, z), yaw = R(8) * 360f, scale = scale });
                }
            });

            var map = ScriptableObject.CreateInstance<VegetationMap>();
            map.prototypes = prototypes.ToArray();
            map.blockingRadii = prototypes.ConvertAll(p => p.name.StartsWith("Rock") ? 0.95f : p.name.StartsWith("Shrub") ? 0.45f : 0.3f).ToArray();
            var all = new List<VegetationInstance>();
            foreach (List<VegetationInstance> row in rows)
                all.AddRange(row);
            map.instances = all.ToArray();
            Debug.Log($"[Mundo] {all.Count} elementos de vegetación.");
            return Paths.Save(map, VegetationPath);
        }

        static TerrainLayer Layer(string name, float tileSize, float normalScale)
        {
            var layer = new TerrainLayer
            {
                diffuseTexture = Paths.Load<Texture2D>(TextureFactory.PathOf(name)),
                normalMapTexture = Paths.Load<Texture2D>(TextureFactory.NormalPathOf(name)),
                tileSize = new Vector2(tileSize, tileSize),
                normalScale = normalScale,
                metallic = 0f,
                // Por defecto el brillo sale del alfa de la textura (1 = espejo).
                smoothnessSource = TerrainLayerSmoothnessSource.ConstantOnly,
                smoothness = 0f,
            };
            return Paths.Save(layer, $"{Paths.Terrain}/{name}.terrainlayer");
        }

        static DetailPrototype Detail(GameObject prefab, float minSize, float maxSize) => new DetailPrototype
        {
            prototype = prefab,
            usePrototypeMesh = true,
            useInstancing = true,
            renderMode = DetailRenderMode.VertexLit,
            minWidth = minSize,
            maxWidth = maxSize,
            minHeight = minSize,
            maxHeight = maxSize,
            noiseSpread = 0.3f,
            positionJitter = 1f, // Sin esto las matas quedan alineadas en filas.
            alignToGround = 0.6f,
        };
    }
}
