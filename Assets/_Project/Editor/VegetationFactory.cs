using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImperioAnimal.Editor
{
    /// <summary>Crea mallas, materiales y prefabs de la vegetación provisional.</summary>
    static class VegetationFactory
    {
        public sealed class Library
        {
            public GameObject[] Oaks, Birches, Pines, Shrubs, Rocks;
            public GameObject Grass, MeadowGrass, Flowers;
        }

        public const float GrassDistance = 170f;

        public static Library CreateAll()
        {
            Material oakBark = Foliage("BarkOak", "BarkOak", Color.white, new Color(0.82f, 0.82f, 0.82f), 0f, 0f, CullMode.Back);
            Material birchBark = Foliage("BarkBirch", "BarkBirch", Color.white, new Color(0.9f, 0.88f, 0.84f), 0f, 0f, CullMode.Back);
            Material pineBark = Foliage("BarkPine", "BarkOak", new Color(0.85f, 0.7f, 0.6f), new Color(0.7f, 0.6f, 0.52f), 0f, 0f, CullMode.Back);
            Material oakLeaves = Foliage("LeavesOak", "LeavesOak", Color.white, new Color(1.12f, 1.04f, 0.82f), 0.4f, 0.6f, CullMode.Off);
            Material birchLeaves = Foliage("LeavesBirch", "LeavesBirch", Color.white, new Color(1.12f, 1.0f, 0.76f), 0.4f, 0.7f, CullMode.Off);
            Material pineLeaves = Foliage("LeavesPine", "PineBranch", Color.white, new Color(0.85f, 1.05f, 0.95f), 0.35f, 0.35f, CullMode.Off);
            Material rock = Foliage("Rock", "Rock", Color.white, new Color(0.84f, 0.83f, 0.80f), 0f, 0f, CullMode.Back);

            var library = new Library { Oaks = new GameObject[3], Birches = new GameObject[2], Pines = new GameObject[3], Shrubs = new GameObject[2], Rocks = new GameObject[3] };
            for (int i = 0; i < library.Oaks.Length; i++)
            {
                int seed = 1000 + i * 17;
                var shape = new PlantMeshes.Broadleaf { Height = 8.5f + i * 1.5f, CrownRadius = 3.7f + i * 0.45f, CrownBase = 0.36f, TrunkRadius = 0.30f + i * 0.05f, CardSize = 1.75f, Branches = 11, Cards = 330 };
                library.Oaks[i] = Tree($"Oak{i + 1}", lod => PlantMeshes.CreateBroadleaf($"Oak{i + 1}_LOD{lod}", seed, shape, lod), new[] { oakBark, oakLeaves });
            }
            for (int i = 0; i < library.Birches.Length; i++)
            {
                int seed = 2000 + i * 17;
                var shape = new PlantMeshes.Broadleaf { Height = 10f + i * 1.6f, CrownRadius = 2.3f + i * 0.3f, CrownBase = 0.32f, TrunkRadius = 0.15f, CardSize = 1.3f, Branches = 13, Cards = 300 };
                library.Birches[i] = Tree($"Birch{i + 1}", lod => PlantMeshes.CreateBroadleaf($"Birch{i + 1}_LOD{lod}", seed, shape, lod), new[] { birchBark, birchLeaves });
            }
            for (int i = 0; i < library.Pines.Length; i++)
            {
                int seed = 3000 + i * 17;
                float height = 11f + i * 3f, radius = 2.5f + i * 0.45f;
                library.Pines[i] = Tree($"Pine{i + 1}", lod => PlantMeshes.CreatePine($"Pine{i + 1}_LOD{lod}", seed, height, radius, lod), new[] { pineBark, pineLeaves });
            }
            for (int i = 0; i < library.Shrubs.Length; i++)
            {
                int seed = 4000 + i * 17;
                float radius = 0.9f + i * 0.4f;
                library.Shrubs[i] = Prefab($"Shrub{i + 1}", 2, lod => PlantMeshes.CreateShrub($"Shrub{i + 1}_LOD{lod}", seed, radius, 60, lod), new[] { i == 0 ? birchLeaves : oakLeaves }, new[] { 0.09f, 0.012f });
            }
            for (int i = 0; i < library.Rocks.Length; i++)
            {
                int seed = 5000 + i * 17;
                library.Rocks[i] = Prefab($"Rock{i + 1}", 2, lod => PlantMeshes.CreateRock($"Rock{i + 1}_LOD{lod}", seed, 3 - lod * 2), new[] { rock }, new[] { 0.10f, 0.008f });
            }

            library.Grass = Detail("GrassTuft", 0.95f, 0.42f, new Color(1.06f, 1.0f, 0.9f), 0.16f);
            library.MeadowGrass = Detail("MeadowTuft", 0.95f, 0.62f, new Color(1.04f, 1.0f, 0.92f), 0.24f);
            library.Flowers = Detail("Flowers", 0.7f, 0.48f, Color.white, 0.18f);
            return library;
        }

        static GameObject Tree(string name, System.Func<int, Mesh> mesh, Material[] materials) =>
            Prefab(name, 3, mesh, materials, new[] { 0.20f, 0.07f, 0.008f });

        static GameObject Prefab(string name, int lodCount, System.Func<int, Mesh> createMesh, Material[] materials, float[] screenHeights)
        {
            var root = new GameObject(name);
            var lods = new List<LOD>();
            for (int i = 0; i < lodCount; i++)
            {
                Mesh mesh = Paths.Save(createMesh(i), $"{Paths.Models}/{name}_LOD{i}.asset");
                var child = new GameObject($"LOD{i}");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                lods.Add(new LOD(screenHeights[i], new Renderer[] { renderer }));
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(lods.ToArray());
            group.RecalculateBounds();
            return SavePrefab(root, name);
        }

        static GameObject Detail(string name, float width, float height, Color variation, float bend)
        {
            Material material = Foliage(name, name, Color.white, variation, 0.4f, 0.5f, CullMode.Off);
            material.SetFloat("_WindBend", bend);
            material.SetFloat("_FadeStart", GrassDistance * 0.55f);
            material.SetFloat("_FadeEnd", GrassDistance * 0.96f);
            var root = new GameObject(name);
            root.AddComponent<MeshFilter>().sharedMesh = Paths.Save(PlantMeshes.CreateTuft(name, width, height), $"{Paths.Models}/{name}.asset");
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return SavePrefab(root, name);
        }

        static GameObject SavePrefab(GameObject root, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Paths.Models}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        public static Material Foliage(string name, string texture, Color tint, Color variation, float cutoff, float translucency, CullMode cull)
        {
            var material = new Material(Paths.Load<Shader>(Paths.Root + "/Shaders/Foliage.shader")) { enableInstancing = true };
            if (texture != null)
                material.SetTexture("_BaseMap", Paths.Load<Texture2D>(TextureFactory.PathOf(texture)));
            material.SetColor("_BaseColor", tint);
            material.SetColor("_VariationColor", variation);
            material.SetFloat("_Cutoff", cutoff);
            material.SetFloat("_Translucency", translucency);
            material.SetFloat("_Cull", (float)cull);
            return Paths.Save(material, $"{Paths.Materials}/{name}.mat");
        }
    }
}
