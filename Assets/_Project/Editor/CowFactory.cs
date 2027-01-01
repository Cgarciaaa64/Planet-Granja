using System.Collections.Generic;
using System.IO;
using ImperioAnimal.Animals;
using UnityEditor;
using UnityEngine;
using Region = ImperioAnimal.Editor.SculptedBody.Region;

namespace ImperioAnimal.Editor
{
    /// <summary>Crea la vaca: cuerpo, esqueleto, mallas de detalle, figuras lejanas, icono y ficha de especie.</summary>
    static class CowFactory
    {
        const string Folder = Paths.Generated + "/Animals";
        public const string SpeciesPath = Paths.Settings + "/Species/cow.asset";
        public const string SettingsPath = Paths.Settings + "/SimulationSettings.asset";

        enum Bone
        {
            Body, Chest, Hips, NeckBase, NeckMiddle, Head, LeftEar, RightEar,
            FrontLeftUpper, FrontLeftLower, FrontRightUpper, FrontRightLower,
            BackLeftUpper, BackLeftLower, BackRightUpper, BackRightLower,
            Tail1, Tail2, Tail3, Count,
        }

        static readonly Vector3[] Joints = new Vector3[(int)Bone.Count];
        static readonly Bone[] Parents = new Bone[(int)Bone.Count];

        static CowFactory()
        {
            void Joint(Bone bone, Bone parent, float x, float y, float z)
            {
                Joints[(int)bone] = new Vector3(x, y, z);
                Parents[(int)bone] = parent;
            }
            Joint(Bone.Body, Bone.Count, 0f, 1.05f, 0f);
            Joint(Bone.Chest, Bone.Body, 0f, 1.10f, 0.42f);
            Joint(Bone.Hips, Bone.Body, 0f, 1.12f, -0.52f);
            Joint(Bone.NeckBase, Bone.Chest, 0f, 1.20f, 0.70f);
            Joint(Bone.NeckMiddle, Bone.NeckBase, 0f, 1.34f, 0.98f);
            Joint(Bone.Head, Bone.NeckMiddle, 0f, 1.45f, 1.24f);
            Joint(Bone.LeftEar, Bone.Head, 0.11f, 1.51f, 1.22f);
            Joint(Bone.RightEar, Bone.Head, -0.11f, 1.51f, 1.22f);
            Joint(Bone.FrontLeftUpper, Bone.Chest, 0.19f, 1.0f, 0.46f);
            Joint(Bone.FrontLeftLower, Bone.FrontLeftUpper, 0.185f, 0.5f, 0.53f);
            Joint(Bone.FrontRightUpper, Bone.Chest, -0.19f, 1.0f, 0.46f);
            Joint(Bone.FrontRightLower, Bone.FrontRightUpper, -0.185f, 0.5f, 0.53f);
            Joint(Bone.BackLeftUpper, Bone.Hips, 0.19f, 1.06f, -0.60f);
            Joint(Bone.BackLeftLower, Bone.BackLeftUpper, 0.19f, 0.52f, -0.78f);
            Joint(Bone.BackRightUpper, Bone.Hips, -0.19f, 1.06f, -0.60f);
            Joint(Bone.BackRightLower, Bone.BackRightUpper, -0.19f, 0.52f, -0.78f);
            Joint(Bone.Tail1, Bone.Hips, 0f, 1.33f, -0.96f);
            Joint(Bone.Tail2, Bone.Tail1, 0f, 1.02f, -1.06f);
            Joint(Bone.Tail3, Bone.Tail2, 0f, 0.76f, -1.06f);
        }

        public static void Create()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Path.GetDirectoryName(SpeciesPath));
            AssetDatabase.Refresh();

            var material = Paths.Save(new Material(Paths.Load<Shader>(Paths.Root + "/Shaders/Animal.shader")) { enableInstancing = true }, Paths.Materials + "/Cow.mat");
            GameObject prefab = CreatePrefab(material);

            Texture2D icon;
            using (var studio = new IconStudio())
            {
                // Abrir la escena del estudio descarga recursos: se vuelven a pedir.
                prefab = Paths.Load<GameObject>(Folder + "/Cow.prefab");
                material = Paths.Load<Material>(Paths.Materials + "/Cow.mat");
                GameObject model = Object.Instantiate(prefab);
                Material iconMaterial = Object.Instantiate(material);
                iconMaterial.enableInstancing = false;
                iconMaterial.SetFloat("_Seed", 4f);
                foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.sharedMaterial = iconMaterial;
                    // Sin el margen de la animación, para que llene el icono.
                    renderer.localBounds = new Bounds(new Vector3(0f, -0.25f, 0.33f), new Vector3(0.7f, 1.6f, 2.7f));
                }
                icon = studio.Shoot(model, Quaternion.Euler(12f, 235f, 0f), $"{Folder}/cow_Icon.png");
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(iconMaterial);
            }

            var species = Paths.LoadOrCreate<SpeciesDefinition>(SpeciesPath);
            if (string.IsNullOrEmpty(species.id))
            {
                species.displayName = "Vaca";
                species.breed = "Frisona";
                species.names = new[] { "Margarita", "Lola", "Estrella", "Paca", "Luna", "Manchas", "Canela", "Rosita", "Perla", "Linda", "Morena", "Paloma" };
            }
            species.id = "cow";
            species.prefab = prefab;
            species.material = material;
            species.icon = icon;
            species.farStanding = BakeFar(prefab, Activity.Standing, "CowFarStanding");
            species.farGrazing = BakeFar(prefab, Activity.Grazing, "CowFarGrazing");
            species.farLying = BakeFar(prefab, Activity.Lying, "CowFarLying");
            EditorUtility.SetDirty(species);
            Paths.LoadOrCreate<SimulationSettings>(SettingsPath);
            AssetDatabase.SaveAssets();
        }

        static SculptedBody Sculpt()
        {
            var b = new SculptedBody();
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            int I(Bone bone) => (int)bone;

            // Tronco: más alto que ancho, vientre redondo y lomo recto.
            var trunk = V(0.86f, 1f, 1f);
            b.Add(I(Bone.Chest), V(0f, 1.04f, 0.50f), V(0f, 1.05f, 0.25f), 0.355f, 0.385f, 0.1f, squash: trunk);
            b.Add(I(Bone.Body), V(0f, 1.02f, 0.18f), V(0f, 1.01f, -0.28f), 0.395f, 0.405f, 0.16f, squash: V(0.92f, 1f, 1f));
            b.Add(I(Bone.Hips), V(0f, 1.08f, -0.42f), V(0f, 1.12f, -0.74f), 0.355f, 0.27f, 0.16f, squash: V(0.94f, 1f, 1f));
            b.Add(I(Bone.Chest), V(0f, 1.36f, 0.42f), V(0f, 1.33f, 0.62f), 0.07f, 0.08f, 0.14f);
            b.AddPair(I(Bone.Hips), I(Bone.Hips), V(0.19f, 1.33f, -0.52f), V(0.13f, 1.31f, -0.86f), 0.055f, 0.05f, 0.14f);
            b.Add(I(Bone.Chest), V(0f, 0.82f, 0.74f), V(0f, 0.70f, 0.50f), 0.10f, 0.09f, 0.14f, squash: V(0.7f, 1f, 1f));

            // Cuello y cabeza.
            b.Add(I(Bone.NeckBase), V(0f, 1.14f, 0.66f), V(0f, 1.30f, 0.94f), 0.245f, 0.175f, 0.14f, squash: V(0.72f, 1f, 1f));
            b.Add(I(Bone.NeckMiddle), V(0f, 1.30f, 0.94f), V(0f, 1.42f, 1.20f), 0.175f, 0.135f, 0.1f, squash: V(0.78f, 1f, 1f));
            b.Add(I(Bone.Head), V(0f, 1.455f, 1.27f), V(0f, 1.375f, 1.44f), 0.125f, 0.098f, 0.08f, squash: V(0.95f, 1f, 1f));
            b.Add(I(Bone.Head), V(0f, 1.375f, 1.44f), V(0f, 1.27f, 1.635f), 0.104f, 0.09f, 0.06f);
            b.Add(I(Bone.Head), V(0f, 1.345f, 1.30f), V(0f, 1.215f, 1.58f), 0.085f, 0.068f, 0.07f, squash: V(1.05f, 1f, 1f));
            b.Add(I(Bone.Head), V(-0.034f, 1.245f, 1.67f), V(0.034f, 1.245f, 1.67f), 0.084f, 0.084f, 0.05f, Region.Skin, V(1.1f, 0.9f, 0.85f));
            b.AddPair(I(Bone.Head), I(Bone.Head), V(0.085f, 1.475f, 1.335f), V(0.085f, 1.475f, 1.335f), 0.035f, 0.035f, 0.05f);
            b.AddPair(I(Bone.LeftEar), I(Bone.RightEar), V(0.12f, 1.51f, 1.22f), V(0.27f, 1.485f, 1.17f), 0.036f, 0.05f, 0.04f, squash: V(1f, 0.95f, 0.5f));
            b.AddPair(I(Bone.Head), I(Bone.Head), V(0.075f, 1.575f, 1.235f), V(0.125f, 1.655f, 1.25f), 0.029f, 0.018f, 0.02f, Region.Horn);

            // Patas delanteras.
            b.AddPair(I(Bone.FrontLeftUpper), I(Bone.FrontRightUpper), V(0.175f, 1.06f, 0.46f), V(0.185f, 0.74f, 0.50f), 0.165f, 0.10f, 0.12f, squash: V(0.8f, 1f, 1f));
            b.AddPair(I(Bone.FrontLeftUpper), I(Bone.FrontRightUpper), V(0.185f, 0.74f, 0.50f), V(0.185f, 0.52f, 0.53f), 0.09f, 0.062f, 0.06f);
            b.AddPair(I(Bone.FrontLeftLower), I(Bone.FrontRightLower), V(0.185f, 0.50f, 0.532f), V(0.185f, 0.45f, 0.525f), 0.063f, 0.052f, 0.04f);
            b.AddPair(I(Bone.FrontLeftLower), I(Bone.FrontRightLower), V(0.185f, 0.45f, 0.525f), V(0.185f, 0.15f, 0.505f), 0.049f, 0.043f, 0.04f);
            b.AddPair(I(Bone.FrontLeftLower), I(Bone.FrontRightLower), V(0.185f, 0.15f, 0.505f), V(0.185f, 0.095f, 0.515f), 0.052f, 0.048f, 0.03f);
            b.AddPair(I(Bone.FrontLeftLower), I(Bone.FrontRightLower), V(0.185f, 0.062f, 0.525f), V(0.185f, 0.052f, 0.55f), 0.056f, 0.052f, 0.02f, Region.Hoof);

            // Patas traseras: muslo ancho y corvejón hacia atrás.
            b.AddPair(I(Bone.BackLeftUpper), I(Bone.BackRightUpper), V(0.165f, 1.08f, -0.62f), V(0.20f, 0.80f, -0.58f), 0.215f, 0.145f, 0.14f, squash: V(0.72f, 1f, 1f));
            b.AddPair(I(Bone.BackLeftUpper), I(Bone.BackRightUpper), V(0.20f, 0.80f, -0.58f), V(0.19f, 0.55f, -0.765f), 0.125f, 0.064f, 0.08f, squash: V(0.8f, 1f, 1f));
            b.AddPair(I(Bone.BackLeftLower), I(Bone.BackRightLower), V(0.19f, 0.52f, -0.785f), V(0.19f, 0.46f, -0.775f), 0.062f, 0.052f, 0.04f);
            b.AddPair(I(Bone.BackLeftLower), I(Bone.BackRightLower), V(0.19f, 0.46f, -0.775f), V(0.19f, 0.15f, -0.71f), 0.05f, 0.044f, 0.04f);
            b.AddPair(I(Bone.BackLeftLower), I(Bone.BackRightLower), V(0.19f, 0.15f, -0.71f), V(0.19f, 0.095f, -0.70f), 0.053f, 0.049f, 0.03f);
            b.AddPair(I(Bone.BackLeftLower), I(Bone.BackRightLower), V(0.19f, 0.062f, -0.69f), V(0.19f, 0.052f, -0.665f), 0.056f, 0.052f, 0.02f, Region.Hoof);

            // Ubre.
            b.Add(I(Bone.Hips), V(0f, 0.71f, -0.36f), V(0f, 0.72f, -0.54f), 0.135f, 0.15f, 0.08f, Region.Skin);
            foreach (float z in new[] { -0.36f, -0.52f })
                b.AddPair(I(Bone.Hips), I(Bone.Hips), V(0.065f, 0.60f, z), V(0.07f, 0.535f, z), 0.028f, 0.02f, 0.03f, Region.Skin);

            // Rabo con borla.
            b.Add(I(Bone.Tail1), V(0f, 1.32f, -0.95f), V(0f, 1.24f, -1.04f), 0.05f, 0.032f, 0.06f);
            b.Add(I(Bone.Tail1), V(0f, 1.24f, -1.04f), V(0f, 1.02f, -1.065f), 0.032f, 0.026f, 0.03f);
            b.Add(I(Bone.Tail2), V(0f, 1.02f, -1.065f), V(0f, 0.76f, -1.065f), 0.026f, 0.024f, 0.03f);
            b.Add(I(Bone.Tail3), V(0f, 0.74f, -1.065f), V(0f, 0.56f, -1.065f), 0.034f, 0.045f, 0.03f, Region.Hoof);
            return b;
        }

        static GameObject CreatePrefab(Material material)
        {
            var root = new GameObject("Cow");
            var bones = new Transform[(int)Bone.Count];
            var bindPoses = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(((Bone)i).ToString()).transform;
                bones[i].SetParent(Parents[i] == Bone.Count ? root.transform : bones[(int)Parents[i]], false);
                bones[i].position = Joints[i];
                bindPoses[i] = bones[i].worldToLocalMatrix;
            }

            var beads = new List<(Vector3, Vector3, int)>
            {
                (new Vector3(0.106f, 1.475f, 1.345f), new Vector3(0.022f, 0.027f, 0.030f), (int)Bone.Head),
                (new Vector3(-0.106f, 1.475f, 1.345f), new Vector3(0.022f, 0.027f, 0.030f), (int)Bone.Head),
                (new Vector3(0.042f, 1.262f, 1.736f), new Vector3(0.015f, 0.011f, 0.012f), (int)Bone.Head),
                (new Vector3(-0.042f, 1.262f, 1.736f), new Vector3(0.015f, 0.011f, 0.012f), (int)Bone.Head),
            };
            SculptedBody sculpture = Sculpt();
            float[] cells = { 0.025f, 0.038f, 0.062f };
            float[] screenHeights = { 0.16f, 0.05f, 0.004f };
            var lods = new LOD[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                Mesh mesh = Paths.Save(sculpture.Build($"Cow_LOD{i}", cells[i], bindPoses, i == 2 ? beads.GetRange(0, 2) : beads), $"{Folder}/Cow_LOD{i}.asset");
                Debug.Log($"[Mundo] Vaca LOD{i}: {mesh.vertexCount} vértices.");
                var part = new GameObject($"LOD{i}");
                part.transform.SetParent(root.transform, false);
                var renderer = part.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;
                renderer.bones = bones;
                renderer.rootBone = bones[0];
                renderer.sharedMaterial = material;
                // Margen para agachar la cabeza y tumbarse sin que desaparezca al borde de la pantalla.
                renderer.localBounds = new Bounds(new Vector3(0f, -0.3f, 0.2f), new Vector3(1.6f, 2.2f, 4.2f));
                lods[i] = new LOD(screenHeights[i], new Renderer[] { renderer });
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.size = 2.6f;
            group.localReferencePoint = new Vector3(0f, 0.9f, 0.2f);

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.85f, 0.25f);
            box.size = new Vector3(0.8f, 1.6f, 2.7f);

            Transform B(Bone bone) => bones[(int)bone];
            AnimalRig.Leg Leg(Bone upper, Bone lower, Vector3 foot, Vector3 folded, float bend, float phase) =>
                new AnimalRig.Leg { upper = B(upper), lower = B(lower), foot = foot, folded = folded, bend = bend, phase = phase };
            root.AddComponent<AnimalRig>().Configure(
                new[] { B(Bone.Body), B(Bone.Chest), B(Bone.Hips), B(Bone.NeckBase), B(Bone.NeckMiddle), B(Bone.Head), B(Bone.LeftEar), B(Bone.RightEar) },
                new[] { B(Bone.Tail1), B(Bone.Tail2), B(Bone.Tail3) },
                new[]
                {
                    // Orden real del paso de una vaca: pata trasera, delantera del mismo lado, y después el otro lado.
                    Leg(Bone.BackLeftUpper, Bone.BackLeftLower, new Vector3(0.19f, 0f, -0.69f), new Vector3(0.36f, 0.05f, -0.30f), -1f, 0f),
                    Leg(Bone.FrontLeftUpper, Bone.FrontLeftLower, new Vector3(0.185f, 0f, 0.52f), new Vector3(0.17f, 0.06f, 0.36f), 1f, 0.75f),
                    Leg(Bone.BackRightUpper, Bone.BackRightLower, new Vector3(-0.19f, 0f, -0.69f), new Vector3(-0.30f, 0.05f, -0.34f), -1f, 0.5f),
                    Leg(Bone.FrontRightUpper, Bone.FrontRightLower, new Vector3(-0.185f, 0f, 0.52f), new Vector3(-0.17f, 0.06f, 0.40f), 1f, 0.25f),
                });
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Cow.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Congela una postura en una malla sin esqueleto, para dibujar animales lejanos en bloque.</summary>
        static Mesh BakeFar(GameObject prefab, Activity activity, string name)
        {
            GameObject model = Object.Instantiate(prefab);
            model.GetComponent<AnimalRig>().Snap(new AnimalPose { Activity = activity }, null);
            SkinnedMeshRenderer[] levels = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            SkinnedMeshRenderer coarse = levels[^1];
            var mesh = new Mesh();
            coarse.BakeMesh(mesh);
            mesh.name = name;
            mesh.boneWeights = null;
            mesh.bindposes = System.Array.Empty<Matrix4x4>();
            var rest = new List<Vector3>();
            coarse.sharedMesh.GetUVs(1, rest);
            mesh.SetUVs(1, rest);
            var regions = new List<Vector4>();
            coarse.sharedMesh.GetUVs(0, regions);
            mesh.SetUVs(0, regions);
            Object.DestroyImmediate(model);
            return Paths.Save(mesh, $"{Folder}/{name}.asset");
        }
    }
}
