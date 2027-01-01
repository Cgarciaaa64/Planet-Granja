using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImperioAnimal.Animals;
using UnityEditor;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Fabrica cada especie a partir de su plano: malla, esqueleto, niveles de detalle, icono y ficha.</summary>
    static class AnimalFactory
    {
        const string Folder = Paths.Generated + "/Animals";
        const string SpeciesFolder = Paths.Settings + "/Species";
        public const string SettingsPath = Paths.Settings + "/SimulationSettings.asset";

        static readonly string[] Order = { "cow", "sheep", "goat", "pig", "hen" };

        /// <summary>Todas las especies, en el orden en que se muestran.</summary>
        public static SpeciesDefinition[] LoadAll() => Order.Select(id => Paths.Load<SpeciesDefinition>($"{SpeciesFolder}/{id}.asset")).ToArray();

        public static void CreateAll()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(SpeciesFolder);
            AssetDatabase.Refresh();
            foreach (AnimalBlueprint blueprint in AnimalBlueprints.All())
                Create(blueprint);
            Paths.LoadOrCreate<SimulationSettings>(SettingsPath);
            AssetDatabase.SaveAssets();
        }

        static void Create(AnimalBlueprint blueprint)
        {
            string materialPath = $"{Paths.Materials}/{blueprint.Model}.mat", prefabPath = $"{Folder}/{blueprint.Model}.prefab";
            var material = new Material(Paths.Load<Shader>(Paths.Root + "/Shaders/Animal.shader")) { enableInstancing = true };
            material.SetFloat("_BodyScale", blueprint.Scale);
            blueprint.Paint?.Invoke(material);
            material = Paths.Save(material, materialPath);
            CreatePrefab(blueprint, material, prefabPath);
            if (blueprint.Stage != Stage.Female)
            {
                // El macho y la cría se añaden a la ficha de su especie, ya creada.
                var model = Paths.Load<GameObject>(prefabPath);
                var owner = Paths.Load<SpeciesDefinition>($"{SpeciesFolder}/{blueprint.Id}.asset");
                var variant = new SpeciesDefinition.Model
                {
                    prefab = model,
                    material = Paths.Load<Material>(materialPath),
                    farStanding = BakeFar(model, Activity.Standing, blueprint.Model + "FarStanding"),
                    farGrazing = BakeFar(model, Activity.Grazing, blueprint.Model + "FarGrazing"),
                    farLying = BakeFar(model, Activity.Lying, blueprint.Model + "FarLying"),
                };
                if (blueprint.Stage == Stage.Male)
                    owner.maleModel = variant;
                else
                    owner.youngModel = variant;
                EditorUtility.SetDirty(owner);
                AssetDatabase.SaveAssets();
                return;
            }

            Texture2D icon;
            using (var studio = new IconStudio())
            {
                // Abrir la escena del estudio descarga recursos: se vuelven a pedir.
                GameObject model = Object.Instantiate(Paths.Load<GameObject>(prefabPath));
                Material iconMaterial = Object.Instantiate(Paths.Load<Material>(materialPath));
                iconMaterial.enableInstancing = false;
                iconMaterial.SetFloat("_Seed", 4f);
                foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.sharedMaterial = iconMaterial;
                    // Sin el margen de la animación, para que llene el icono.
                    Bounds box = blueprint.ClickBox;
                    renderer.localBounds = new Bounds(box.center - blueprint.Joints[(int)Bone.Body], box.size * 0.96f);
                }
                icon = studio.Shoot(model, Quaternion.Euler(12f, 235f, 0f), $"{Folder}/{blueprint.Id}_Icon.png");
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(iconMaterial);
            }

            GameObject prefab = Paths.Load<GameObject>(prefabPath);
            var species = Paths.LoadOrCreate<SpeciesDefinition>($"{SpeciesFolder}/{blueprint.Id}.asset");
            if (string.IsNullOrEmpty(species.id))
                blueprint.Describe(species);
            if (species.maturityDays <= 0f)
                blueprint.DescribeBreeding(species);
            species.id = blueprint.Id;
            species.prefab = prefab;
            species.material = Paths.Load<Material>(materialPath);
            species.icon = icon;
            species.farStanding = BakeFar(prefab, Activity.Standing, blueprint.Model + "FarStanding");
            species.farGrazing = BakeFar(prefab, Activity.Grazing, blueprint.Model + "FarGrazing");
            species.farLying = BakeFar(prefab, Activity.Lying, blueprint.Model + "FarLying");
            EditorUtility.SetDirty(species);
            AssetDatabase.SaveAssets();
        }

        static void CreatePrefab(AnimalBlueprint blueprint, Material material, string path)
        {
            var root = new GameObject(blueprint.Model);
            var bones = new Transform[(int)Bone.Count];
            var bindPoses = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                Bone parent = AnimalBlueprint.ParentOf(i);
                bones[i] = new GameObject(((Bone)i).ToString()).transform;
                bones[i].SetParent(parent == Bone.Count ? root.transform : bones[(int)parent], false);
                bones[i].position = blueprint.Joints[i];
                bindPoses[i] = bones[i].worldToLocalMatrix;
            }

            Bounds box = blueprint.ClickBox;
            float[] screenHeights = { 0.16f, 0.05f, 0.004f };
            var lods = new LOD[blueprint.Cells.Length];
            for (int i = 0; i < lods.Length; i++)
            {
                var beads = i == 2 ? blueprint.Beads.GetRange(0, 2) : blueprint.Beads;
                Mesh mesh = Paths.Save(blueprint.Body.Build($"{blueprint.Model}_LOD{i}", blueprint.Cells[i], bindPoses, beads), $"{Folder}/{blueprint.Model}_LOD{i}.asset");
                Debug.Log($"[Mundo] {blueprint.Model} LOD{i}: {mesh.vertexCount} vértices.");
                var part = new GameObject($"LOD{i}");
                part.transform.SetParent(root.transform, false);
                var renderer = part.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;
                renderer.bones = bones;
                renderer.rootBone = bones[0];
                renderer.sharedMaterial = material;
                // Margen para agachar la cabeza y tumbarse sin que desaparezca al borde de la pantalla.
                renderer.localBounds = new Bounds(new Vector3(0f, box.center.y - blueprint.Joints[0].y, box.center.z), Vector3.Scale(box.size, new Vector3(1.9f, 1.5f, 1.5f)));
                lods[i] = new LOD(screenHeights[i], new Renderer[] { renderer });
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.size = box.size.z;
            group.localReferencePoint = box.center;
            var collider = root.AddComponent<BoxCollider>();
            collider.center = box.center;
            collider.size = box.size;

            Transform B(Bone bone) => bones[(int)bone];
            root.AddComponent<AnimalRig>().Configure(
                new[] { B(Bone.Body), B(Bone.Chest), B(Bone.Hips), B(Bone.NeckBase), B(Bone.NeckMiddle), B(Bone.Head), B(Bone.LeftEar), B(Bone.RightEar) },
                new[] { B(Bone.Tail1), B(Bone.Tail2), B(Bone.Tail3) },
                blueprint.Legs.Select(l => new AnimalRig.Leg { upper = B(l.upper), lower = B(l.lower), foot = l.foot, folded = l.folded, bend = l.bend, phase = l.phase }).ToArray(),
                blueprint.Motion);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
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
