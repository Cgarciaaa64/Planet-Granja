using System;
using System.Collections.Generic;
using System.IO;
using ImperioAnimal.Construction;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ImperioAnimal.Editor
{
    /// <summary>Crea las piezas construibles provisionales: texturas, modelos, iconos, fichas y catálogo.</summary>
    static class ConstructionFactory
    {
        public const string CatalogPath = Definitions + "/BuildableCatalog.asset";
        const string Definitions = Paths.Settings + "/Construction";
        const string Models = Paths.Generated + "/Construction";

        sealed class Palette
        {
            public Material RedPlanks, Planks, DarkPlanks, White, Shingles, RedShingles, Stone, Metal, Hay, Glass, Water, Steel, Milk, Grain;
        }

        public static void CreateTextures()
        {
            ConstructionTextures.CreateAll();
        }

        public static BuildableCatalog CreateAll()
        {
            Directory.CreateDirectory(Definitions);
            Directory.CreateDirectory(Models);
            AssetDatabase.Refresh();

            var p = new Palette
            {
                RedPlanks = Matte("RedPlanks", "Planks", new Color(0.62f, 0.17f, 0.13f)),
                Planks = Matte("Planks", "Planks", new Color(0.72f, 0.55f, 0.38f)),
                DarkPlanks = Matte("DarkPlanks", "Planks", new Color(0.42f, 0.31f, 0.22f)),
                White = Matte("WhitePaint", "Planks", new Color(1.05f, 1.03f, 0.97f)),
                Shingles = Matte("Shingles", "Shingles", new Color(0.42f, 0.42f, 0.44f)),
                RedShingles = Matte("RedShingles", "Shingles", new Color(0.60f, 0.35f, 0.27f)),
                Stone = Matte("Stone", "StoneWall", Color.white),
                Metal = Matte("Metal", null, new Color(0.46f, 0.49f, 0.50f)),
                Hay = Matte("Hay", "Hay", Color.white),
                Glass = Matte("Glass", null, new Color(0.10f, 0.14f, 0.17f)),
                Grain = Matte("Grain", "Gravel", new Color(1.35f, 0.95f, 0.42f)),
                Steel = Matte("Steel", null, new Color(0.74f, 0.77f, 0.79f)),
                Milk = Matte("Milk", null, new Color(0.95f, 0.94f, 0.90f)),
                Water = Matte("TroughWater", null, new Color(0.16f, 0.30f, 0.34f)),
            };

            var items = new List<BuildableDefinition>
            {
                Building("barn", "Granero", new Vector2(9f, 12f), 2f, 2.2f, Barn(p)),
                Building("stable", "Establo", new Vector2(14f, 6.5f), 2f, 1.8f, Stable(p)),
                Facility(Building("shelter", "Refugio", new Vector2(6f, 4f), 1.5f, 1.2f, Shelter(p)), FacilityKind.Shelter, 0f,
                    Wall(0f, -1.8f, 5.9f, 0.3f), Wall(-2.8f, 0f, 0.3f, 3.9f), Wall(2.8f, 0f, 0.3f, 3.9f)),
                Building("milk-tank", "Tanque de leche", new Vector2(3.6f, 2f), 1f, 0.8f, MilkTank(p)),
                Building("farm-shop", "Tienda", new Vector2(5f, 4.4f), 1.5f, 1f, FarmShop(p)),
                Facility(Building("coop", "Gallinero", new Vector2(3.4f, 2.6f), 1f, 0.9f, Coop(p)), FacilityKind.Shelter, 0f,
                    Wall(0f, -1.15f, 3.2f, 0.2f), Wall(-1.55f, 0f, 0.2f, 2.4f), Wall(1.55f, 0f, 0.2f, 2.4f)),
                Facility(Equipment("feeder", "Comedero", new Vector2(2.6f, 1.1f), Feeder(p), FeederHay(p), 0.44f), FacilityKind.Feeder, 40f),
                Facility(Equipment("drinker", "Bebedero", new Vector2(2.2f, 0.9f), Drinker(p), DrinkerWater(p), 0.24f), FacilityKind.Drinker, 200f),
                Facility(Equipment("low-feeder", "Comedero bajo", new Vector2(2f, 0.5f), LowTrough(p), LowGrain(p), 0.06f), FacilityKind.Feeder, 30f),
                Facility(Equipment("low-drinker", "Bebedero bajo", new Vector2(2f, 0.5f), LowTrough(p), LowWater(p), 0.06f), FacilityKind.Drinker, 60f),
                Fence("fence-wood", "Valla de madera", BuildableKind.Fence, FencePrefab("FenceWood", p.Planks, 0.075f, 1.25f, new[] { 0.35f, 0.7f, 1.05f }, new Vector2(0.045f, 0.13f), null)),
                Fence("gate-wood", "Puerta de madera", BuildableKind.Gate, FencePrefab("GateWood", p.DarkPlanks, 0.11f, 1.45f, Array.Empty<float>(), default, WoodDoor(p))),
                Fence("fence-wire", "Valla de alambre", BuildableKind.Fence, FencePrefab("FenceWire", p.Metal, 0.045f, 1.4f, new[] { 0.2f, 0.45f, 0.7f, 0.95f, 1.2f }, new Vector2(0.016f, 0.016f), null)),
                Fence("gate-metal", "Puerta metálica", BuildableKind.Gate, FencePrefab("GateMetal", p.Metal, 0.07f, 1.45f, Array.Empty<float>(), default, MetalDoor(p))),
                PathItem("path-dirt", "Camino de tierra", 2.4f, "Dirt", 3f),
                PathItem("path-gravel", "Camino de grava", 3.6f, "Gravel", 2.5f),
            };
            // Precio (€), mantenimiento diario (€) y almacenamiento.
            Price(items, "barn", 1200f, 4f, "hay", 1500f);
            Price(items, "stable", 900f, 3f);
            Price(items, "shelter", 250f, 1f);
            Price(items, "milk-tank", 350f, 1.5f, "milk", 250f);
            Price(items, "farm-shop", 900f, 6f).isShop = true;
            Price(items, "feeder", 45f);
            Price(items, "drinker", 70f);
            Price(items, "fence-wood", 5f);
            Price(items, "gate-wood", 25f);
            Price(items, "fence-wire", 3f);
            Price(items, "gate-metal", 35f);
            Price(items, "path-dirt", 4f);
            Price(items, "path-gravel", 10f);
            Price(items, "coop", 180f, 1f, "eggs", 90f);
            Price(items, "low-feeder", 30f);
            Price(items, "low-drinker", 40f);

            // Qué se sirve, altura del borde y separación entre animales.
            Serve(items, "feeder", "hay", 0.85f);
            Serve(items, "drinker", string.Empty, 0.7f);
            Serve(items, "low-feeder", "grain", 0.24f, 0.45f);
            Serve(items, "low-drinker", string.Empty, 0.24f, 0.45f);
            Serve(items, "coop", string.Empty, 0f, 0.5f, 0.3f);
            // Los almacenes de la Fase 4 guardan ahora también los productos nuevos.
            Store(items, "milk-tank", "milk", "milk,goat-milk");
            Store(items, "barn", "hay", "hay,grain,wool");
            RenderIcons(items);

            BuildableCatalog catalog = Paths.LoadOrCreate<BuildableCatalog>(CatalogPath);
            catalog.items = items.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Mundo] {items.Count} piezas construibles.");
            return catalog;
        }

        public static Material Ghost(string name, Color color, float rim)
        {
            var material = new Material(Paths.Load<Shader>(Paths.Root + "/Shaders/Ghost.shader"));
            material.SetColor("_Color", color);
            material.SetFloat("_Rim", rim);
            return Paths.Save(material, $"{Paths.Materials}/{name}.mat");
        }

        static void Serve(List<BuildableDefinition> items, string id, string content, float rim, float spacing = 0f, float maxBody = 0f)
        {
            BuildableDefinition item = items.Find(i => i.id == id);
            if (item.rimHeight > 0f || item.slotSpacing > 0f)
                return;
            item.content = content;
            item.rimHeight = rim;
            item.slotSpacing = spacing;
            item.maxBodyRadius = maxBody;
            EditorUtility.SetDirty(item);
        }

        static void Store(List<BuildableDefinition> items, string id, string before, string after)
        {
            BuildableDefinition item = items.Find(i => i.id == id);
            if (item.storedResource != before)
                return;
            item.storedResource = after;
            EditorUtility.SetDirty(item);
        }

        /// <summary>Solo rellena fichas sin precio: los valores ajustados a mano se respetan.</summary>
        static BuildableDefinition Price(List<BuildableDefinition> items, string id, float cost, float upkeep = 0f, string resource = "", float storage = 0f)
        {
            BuildableDefinition item = items.Find(i => i.id == id);
            if (item.cost <= 0f)
            {
                item.cost = cost;
                item.dailyUpkeep = upkeep;
                item.storedResource = resource;
                item.storageCapacity = storage;
                EditorUtility.SetDirty(item);
            }
            return item;
        }

        // ---- Edificios. El frente mira a +Z y la base está en y = 0 ----

        static SolidBuilder Barn(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 4.3f, l = 5.8f, eave = 3.9f, knee = 6.2f, kneeX = 3.0f, ridge = 7.6f;
            b.Box(p.Stone, -w - 0.12f, w + 0.12f, -2.6f, 0.45f, -l - 0.12f, l + 0.12f);
            b.Box(p.RedPlanks, -w, w, 0.45f, eave, -l, l);
            Vector2[] gable = { new Vector2(-w, eave), new Vector2(-kneeX, knee), new Vector2(0f, ridge), new Vector2(kneeX, knee), new Vector2(w, eave) };
            b.Gable(p.RedPlanks, gable, -l, l);

            foreach (int side in new[] { -1, 1 })
            {
                RoofPlane(b, p.Shingles, new Vector2(side * (w + 0.45f), eave - 0.72f), new Vector2(side * kneeX, knee + 0.08f), l + 0.5f);
                RoofPlane(b, p.Shingles, new Vector2(side * (kneeX + 0.05f), knee + 0.06f), new Vector2(0f, ridge + 0.1f), l + 0.5f);
                foreach (int end in new[] { -1, 1 })
                {
                    float z = end * (l + 0.03f);
                    b.Box(p.White, side * w - 0.14f, side * w + 0.14f, 0.45f, eave, z - 0.14f, z + 0.14f);
                    b.Beam(p.White, new Vector3(side * (w + 0.4f), eave - 0.72f, end * (l + 0.5f)), new Vector3(side * kneeX, knee + 0.02f, end * (l + 0.5f)), 0.08f, 0.26f);
                    b.Beam(p.White, new Vector3(side * kneeX, knee, end * (l + 0.5f)), new Vector3(0f, ridge + 0.04f, end * (l + 0.5f)), 0.08f, 0.26f);
                }
                for (int i = -1; i <= 1; i++)
                    Window(b, p, new Vector3(side * w, 2.3f, i * 3.5f), Quaternion.Euler(0f, side * 90f, 0f), 1.0f, 1.0f);
            }
            b.Box(p.White, -w - 0.02f, w + 0.02f, eave - 0.1f, eave + 0.12f, l, l + 0.07f);
            b.Box(p.White, -w - 0.02f, w + 0.02f, eave - 0.1f, eave + 0.12f, -l - 0.07f, -l);

            CrossDoor(b, p, new Vector3(-1.12f, 0.45f, l), 2.2f, 3.0f);
            CrossDoor(b, p, new Vector3(1.12f, 0.45f, l), 2.2f, 3.0f);
            b.Box(p.White, -2.5f, 2.5f, 3.45f, 3.62f, l, l + 0.16f);
            CrossDoor(b, p, new Vector3(0f, 4.6f, l), 1.5f, 1.5f);
            Window(b, p, new Vector3(0f, 5.2f, -l), Quaternion.Euler(0f, 180f, 0f), 1.1f, 1.1f);
            b.Box(p.Stone, -2.4f, 2.4f, -2.6f, 0.3f, l + 0.1f, l + 0.2f);
            b.Beam(p.DarkPlanks, new Vector3(0f, ridge - 0.35f, l), new Vector3(0f, ridge - 0.35f, l + 1.1f), 0.16f, 0.2f);
            return b;
        }

        static SolidBuilder Stable(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 6.7f, back = -3.0f, front = 1.7f, high = 3.4f, low = 2.6f;
            b.Box(p.Stone, -w - 0.1f, w + 0.1f, -2.2f, 0.18f, back - 0.1f, front + 0.1f);
            b.Box(p.Planks, -w, w, 0.18f, low, back, back + 0.16f);
            foreach (int side in new[] { -1, 1 })
                b.Box(p.Planks, side * w - 0.08f, side * w + 0.08f, 0.18f, low + 0.12f, back, front);

            // Cuatro cuadras abiertas por delante, con media puerta.
            const int stalls = 4;
            float stall = w * 2f / stalls;
            for (int i = 0; i <= stalls; i++)
            {
                float x = -w + i * stall;
                if (i > 0 && i < stalls)
                    b.Box(p.DarkPlanks, x - 0.06f, x + 0.06f, 0.18f, 1.9f, back + 0.16f, front);
                b.Box(p.DarkPlanks, x - 0.11f, x + 0.11f, 0.18f, high - 0.15f, front - 0.11f, front + 0.11f);
                b.Box(p.DarkPlanks, x - 0.09f, x + 0.09f, -2.2f, low, front + 1.3f, front + 1.48f);
                b.Beam(p.DarkPlanks, new Vector3(x, high - 0.12f, front), new Vector3(x, low - 0.02f, front + 1.4f), 0.12f, 0.14f);
                if (i == stalls)
                    break;
                float left = x + 0.11f, right = x + stall - 0.11f, door = left + 1.45f;
                b.Box(p.Planks, door, right, 0.18f, 1.45f, front - 0.06f, front + 0.06f);
                b.Box(p.White, door, right, 1.45f, 1.55f, front - 0.09f, front + 0.09f);
                b.Box(p.RedPlanks, left + 0.03f, door - 0.03f, 0.25f, 1.35f, front - 0.03f, front + 0.05f);
                b.Beam(p.White, new Vector3(left + 0.1f, 0.32f, front + 0.08f), new Vector3(door - 0.1f, 1.28f, front + 0.08f), 0.03f, 0.12f);
                b.Box(p.Hay, left, right, 0.18f, 0.27f, back + 0.16f, front - 0.1f);
                b.Box(p.DarkPlanks, left + 0.3f, right - 0.3f, 0.75f, 1.15f, back + 0.16f, back + 0.6f);
                b.Box(p.Hay, left + 0.36f, right - 0.36f, 1.1f, 1.22f, back + 0.2f, back + 0.54f);
            }
            b.Box(p.DarkPlanks, -w - 0.1f, w + 0.1f, high - 0.3f, high - 0.08f, front - 0.1f, front + 0.1f);
            b.Box(p.DarkPlanks, -w - 0.1f, w + 0.1f, low - 0.16f, low + 0.02f, front + 1.3f, front + 1.48f);

            // Tejado a dos aguas a lo largo de X, con alero delantero.
            float ridgeZ = -0.4f, ridgeY = 4.2f;
            SlopedSlab(b, p.RedShingles, w + 0.4f, new Vector2(back - 0.45f, low - 0.02f), new Vector2(ridgeZ, ridgeY));
            SlopedSlab(b, p.RedShingles, w + 0.4f, new Vector2(front + 1.75f, low - 0.1f), new Vector2(ridgeZ, ridgeY));
            foreach (int side in new[] { -1, 1 })
            {
                b.Beam(p.DarkPlanks, new Vector3(side * w, low - 0.12f, back), new Vector3(side * w, ridgeY - 0.24f, ridgeZ), 0.14f, 0.2f);
                b.Beam(p.DarkPlanks, new Vector3(side * w, low + 0.52f, front), new Vector3(side * w, ridgeY - 0.24f, ridgeZ), 0.14f, 0.2f);
                b.Beam(p.DarkPlanks, new Vector3(side * w, low, ridgeZ), new Vector3(side * w, ridgeY - 0.24f, ridgeZ), 0.14f, 0.14f);
            }
            return b;
        }

        static SolidBuilder Shelter(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 2.8f, d = 1.8f, front = 2.9f, back = 2.1f;
            foreach (int side in new[] { -1, 1 })
            {
                foreach ((float z, float h) in new[] { (-d, back), (d, front) })
                    b.Box(p.DarkPlanks, side * w - 0.1f, side * w + 0.1f, -1.4f, h, z - 0.1f, z + 0.1f);
                b.Box(p.Planks, side * w - 0.05f, side * w + 0.05f, -0.9f, back - 0.05f, -d, d);
                b.Beam(p.DarkPlanks, new Vector3(side * w, back, -d), new Vector3(side * w, front, d), 0.14f, 0.16f);
            }
            b.Box(p.Planks, -w, w, -0.9f, back - 0.05f, -d - 0.05f, -d + 0.05f);
            b.Box(p.DarkPlanks, -w - 0.1f, w + 0.1f, front - 0.18f, front, d - 0.08f, d + 0.08f);
            SlopedSlab(b, p.Shingles, w + 0.2f, new Vector2(-d - 0.2f, back + 0.02f), new Vector2(d + 0.2f, front + 0.16f));
            return b;
        }

        static SolidBuilder Feeder(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 1.15f, d = 0.36f;
            foreach (int side in new[] { -1, 1 })
            {
                b.Beam(p.DarkPlanks, new Vector3(side * 0.95f, -0.5f, -0.42f), new Vector3(side * 0.95f, 0.85f, 0.3f), 0.09f, 0.09f);
                b.Beam(p.DarkPlanks, new Vector3(side * 0.95f, -0.5f, 0.42f), new Vector3(side * 0.95f, 0.85f, -0.3f), 0.09f, 0.09f);
                b.Box(p.Planks, side * w - 0.03f, side * w + 0.03f, 0.4f, 0.85f, -d, d);
                b.Box(p.Planks, -w, w, 0.4f, 0.85f, side * d - 0.03f, side * d + 0.03f);
            }
            b.Box(p.DarkPlanks, -w, w, 0.38f, 0.44f, -d, d);
            return b;
        }

        /// <summary>Forraje, medido desde el fondo del comedero.</summary>
        static SolidBuilder FeederHay(Palette p)
        {
            var b = new SolidBuilder();
            b.Box(p.Hay, -1.12f, 1.12f, 0f, 0.36f, -0.33f, 0.33f);
            for (int i = 0; i < 7; i++)
                b.Box(p.Hay, new Vector3(-0.95f + i * 0.32f, 0.38f, (i % 3 - 1) * 0.1f), new Vector3(0.42f, 0.14f, 0.4f), Quaternion.Euler(i * 17f % 21f - 10f, i * 47f, i * 29f % 23f - 11f));
            return b;
        }

        static SolidBuilder Drinker(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 1.0f, d = 0.36f;
            foreach (int side in new[] { -1, 1 })
            {
                b.Box(p.Stone, side * 0.7f - 0.14f, side * 0.7f + 0.14f, -0.5f, 0.2f, -d, d);
                b.Box(p.Metal, side * w - 0.03f, side * w + 0.03f, 0.2f, 0.7f, -d, d);
                b.Box(p.Metal, -w, w, 0.2f, 0.7f, side * d - 0.03f, side * d + 0.03f);
                b.Box(p.Metal, -w - 0.05f, w + 0.05f, 0.67f, 0.72f, side * d - 0.05f, side * d + 0.05f);
                b.Box(p.Metal, side * w - 0.05f, side * w + 0.05f, 0.67f, 0.72f, -d, d);
            }
            b.Box(p.Metal, -w, w, 0.18f, 0.24f, -d, d);
            b.Cylinder(p.Metal, new Vector3(w + 0.0f, -0.5f, 0f), 1.45f, 0.035f, 8);
            b.Beam(p.Metal, new Vector3(w, 0.93f, 0f), new Vector3(w - 0.25f, 0.93f, 0f), 0.05f, 0.05f);
            return b;
        }

        /// <summary>Agua, medida desde el fondo del bebedero.</summary>
        static SolidBuilder DrinkerWater(Palette p)
        {
            var b = new SolidBuilder();
            b.Box(p.Water, -0.97f, 0.97f, 0f, 0.36f, -0.33f, 0.33f);
            return b;
        }

        static SolidBuilder MilkTank(Palette p)
        {
            var b = new SolidBuilder();
            b.Box(p.Stone, -1.7f, 1.7f, -1.2f, 0.12f, -0.9f, 0.9f);
            foreach (float x in new[] { -0.95f, 0.95f })
            {
                b.Box(p.Metal, x - 0.1f, x + 0.1f, 0.12f, 0.75f, -0.55f, 0.55f);
                b.Barrel(p.Metal, new Vector3(x - 0.05f, 1.15f, 0f), new Vector3(x + 0.05f, 1.15f, 0f), 0.735f, 28);
            }
            b.Barrel(p.Steel, new Vector3(-1.35f, 1.15f, 0f), new Vector3(1.35f, 1.15f, 0f), 0.7f, 28, 0.18f);
            b.Barrel(p.Metal, new Vector3(0f, 1.78f, 0f), new Vector3(0f, 1.98f, 0f), 0.24f, 18, 0.05f);
            b.Barrel(p.Metal, new Vector3(1.45f, 0.72f, 0f), new Vector3(1.7f, 0.72f, 0f), 0.06f, 10);
            b.Box(p.RedPlanks, 1.6f, 1.66f, 0.72f, 0.92f, -0.02f, 0.02f);
            b.Box(p.Metal, -0.5f, 0.5f, 0.2f, 0.26f, 0.72f, 0.88f);
            b.Box(p.White, -0.32f, 0.32f, 0.95f, 1.35f, 0.66f, 0.715f);
            b.Box(p.Glass, -0.2f, 0.2f, 1.12f, 1.25f, 0.7f, 0.73f);
            return b;
        }

        static SolidBuilder Coop(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 1.55f, d = 1.15f, front = 1.75f, back = 1.35f;
            b.Box(p.Planks, -w, w, -0.8f, back, -d - 0.04f, -d + 0.04f);
            foreach (int side in new[] { -1, 1 })
            {
                b.Box(p.Planks, side * w - 0.04f, side * w + 0.04f, -0.8f, back, -d, d);
                b.Box(p.White, side * w - 0.07f, side * w + 0.07f, -0.9f, front, d - 0.07f, d + 0.07f);
                b.Box(p.White, side * w - 0.06f, side * w + 0.06f, -0.9f, back + 0.02f, -d - 0.06f, -d + 0.06f);
                b.Beam(p.White, new Vector3(side * w, back, -d), new Vector3(side * w, front, d), 0.1f, 0.12f);
            }
            b.Box(p.Hay, -w + 0.05f, w - 0.05f, -0.1f, 0.05f, -d + 0.05f, d - 0.1f);
            // Ponederos al fondo y palos para dormir.
            b.Box(p.DarkPlanks, -w + 0.06f, w - 0.06f, 0.62f, 0.67f, -d + 0.04f, -d + 0.48f);
            b.Box(p.DarkPlanks, -w + 0.06f, w - 0.06f, 0.67f, 0.79f, -d + 0.44f, -d + 0.48f);
            b.Box(p.Hay, -w + 0.1f, w - 0.1f, 0.67f, 0.73f, -d + 0.06f, -d + 0.44f);
            for (int i = 0; i <= 5; i++)
                b.Box(p.DarkPlanks, -w + 0.06f + i * (w * 2f - 0.12f) / 5f - 0.015f, -w + 0.06f + i * (w * 2f - 0.12f) / 5f + 0.015f, 0.67f, 1.0f, -d + 0.04f, -d + 0.46f);
            b.Box(p.RedPlanks, -w, w, front - 0.34f, front - 0.1f, d - 0.03f, d + 0.03f);
            SlopedSlab(b, p.RedShingles, w + 0.18f, new Vector2(-d - 0.18f, back + 0.02f), new Vector2(d + 0.22f, front + 0.1f));
            return b;
        }

        /// <summary>Artesa de madera a ras de suelo para cerdos, ovejas y gallinas.</summary>
        static SolidBuilder LowTrough(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 0.95f, d = 0.2f;
            foreach (int side in new[] { -1, 1 })
            {
                b.Box(p.DarkPlanks, side * w - 0.03f, side * w + 0.03f, -0.35f, 0.27f, -d - 0.04f, d + 0.04f);
                b.Box(p.Planks, -w, w, 0.03f, 0.24f, side * d - 0.02f, side * d + 0.02f);
            }
            b.Box(p.Planks, -w, w, 0.02f, 0.06f, -d, d);
            return b;
        }

        static SolidBuilder LowGrain(Palette p)
        {
            var b = new SolidBuilder();
            b.Box(p.Grain, -0.91f, 0.91f, 0f, 0.14f, -0.18f, 0.18f);
            return b;
        }

        static SolidBuilder LowWater(Palette p)
        {
            var b = new SolidBuilder();
            b.Box(p.Water, -0.91f, 0.91f, 0f, 0.14f, -0.18f, 0.18f);
            return b;
        }

        static SolidBuilder FarmShop(Palette p)
        {
            var b = new SolidBuilder();
            const float w = 2.3f, d = 1.7f, top = 2.7f;
            b.Box(p.Stone, -w - 0.1f, w + 0.1f, -1.4f, 0.14f, -d - 0.1f, d + 0.1f);
            b.Box(p.Planks, -w, w, 0.14f, top, -d, -d + 0.12f);
            foreach (int side in new[] { -1, 1 })
            {
                b.Box(p.Planks, side * w - 0.06f, side * w + 0.06f, 0.14f, top, -d, d);
                b.Box(p.White, side * w - 0.12f, side * w + 0.12f, 0.14f, top, d - 0.12f, d + 0.12f);
                b.Box(p.White, side * w - 0.1f, side * w + 0.1f, 0.14f, top, -d - 0.05f, -d + 0.1f);
                Window(b, p, new Vector3(side * w, 1.6f, -0.1f), Quaternion.Euler(0f, side * 90f, 0f), 1.1f, 0.9f);
            }
            // Mostrador con botellas y una estantería al fondo.
            b.Box(p.DarkPlanks, -w + 0.1f, w - 0.1f, 0.14f, 1.0f, d - 0.15f, d + 0.1f);
            b.Box(p.Planks, -w + 0.02f, w - 0.02f, 1.0f, 1.08f, d - 0.4f, d + 0.25f);
            b.Box(p.DarkPlanks, -w + 0.3f, w - 0.3f, 1.35f, 1.41f, -d + 0.12f, -d + 0.5f);
            for (int i = 0; i < 9; i++)
            {
                Bottle(b, p, new Vector3(-1.6f + i * 0.4f, 1.41f, -d + 0.3f), 1f);
                if (i % 3 != 1)
                    Bottle(b, p, new Vector3(-1.6f + i * 0.4f, 1.08f, d - 0.05f), 1f);
            }
            b.Box(p.White, -w, w, top - 0.35f, top, d - 0.06f, d + 0.06f);
            SlopedSlab(b, p.RedShingles, w + 0.35f, new Vector2(-d - 0.35f, top + 0.02f), new Vector2(0f, top + 1.0f));
            SlopedSlab(b, p.RedShingles, w + 0.35f, new Vector2(d + 0.2f, top + 0.1f), new Vector2(0f, top + 1.0f));
            Vector2[] gable = { new Vector2(-d, top), new Vector2(0f, top + 0.92f), new Vector2(d, top) };
            foreach (int side in new[] { -1, 1 })
                b.GableX(p.Planks, gable, side * w);
            // Toldo a rayas.
            const int stripes = 9;
            for (int i = 0; i < stripes; i++)
            {
                float x = -w + (i + 0.5f) * w * 2f / stripes;
                b.Box(i % 2 == 0 ? p.RedPlanks : p.White, new Vector3(x, top - 0.28f, d + 0.48f), new Vector3(w * 2f / stripes, 0.05f, 1.05f), Quaternion.Euler(24f, 0f, 0f));
                b.Box(i % 2 == 0 ? p.RedPlanks : p.White, x - w / stripes, x + w / stripes, top - 0.72f, top - 0.5f, d + 0.94f, d + 0.97f);
            }
            // Botella gigante como reclamo.
            b.Box(p.DarkPlanks, -0.08f, 0.08f, top + 0.7f, top + 1.15f, -0.08f, 0.08f);
            Bottle(b, p, new Vector3(0f, top + 1.1f, 0f), 4.2f);
            return b;
        }

        static void Bottle(SolidBuilder b, Palette p, Vector3 foot, float scale)
        {
            b.Barrel(p.Milk, foot, foot + Vector3.up * 0.19f * scale, 0.055f * scale, 12);
            b.Barrel(p.Milk, foot + Vector3.up * 0.19f * scale, foot + Vector3.up * 0.25f * scale, 0.032f * scale, 12, 0.005f * scale);
            b.Barrel(p.RedPlanks, foot + Vector3.up * 0.25f * scale, foot + Vector3.up * 0.275f * scale, 0.037f * scale, 12, 0.005f * scale);
        }

        /// <summary>Tejado que cae a lo ancho (X) y se extiende a lo largo (Z).</summary>
        static void RoofPlane(SolidBuilder b, Material material, Vector2 low, Vector2 high, float halfLength)
        {
            Vector2 slope = high - low;
            var center = new Vector3((low.x + high.x) * 0.5f, (low.y + high.y) * 0.5f, 0f);
            Quaternion rotation = Quaternion.LookRotation(new Vector3(slope.x, slope.y, 0f), slope.x < 0f ? new Vector3(-slope.y, slope.x, 0f) * -1f : new Vector3(-slope.y, slope.x, 0f));
            b.Box(material, center, new Vector3(halfLength * 2f, 0.16f, slope.magnitude), rotation);
        }

        /// <summary>Tejado que cae a lo largo de Z y se extiende a lo ancho (X). Puntos en (z, y).</summary>
        static void SlopedSlab(SolidBuilder b, Material material, float halfWidth, Vector2 from, Vector2 to)
        {
            var along = new Vector3(0f, to.y - from.y, to.x - from.x);
            var center = new Vector3(0f, (from.y + to.y) * 0.5f, (from.x + to.x) * 0.5f);
            b.Box(material, center, new Vector3(halfWidth * 2f, 0.14f, along.magnitude), Quaternion.LookRotation(along, Vector3.up));
        }

        static void Window(SolidBuilder b, Palette p, Vector3 center, Quaternion rotation, float width, float height)
        {
            Vector3 At(float x, float y, float z) => center + rotation * new Vector3(x, y, z);
            b.Box(p.Glass, At(0f, 0f, 0.02f), new Vector3(width, height, 0.06f), rotation);
            foreach (int s in new[] { -1, 1 })
            {
                b.Box(p.White, At(s * width * 0.5f, 0f, 0.05f), new Vector3(0.12f, height + 0.12f, 0.1f), rotation);
                b.Box(p.White, At(0f, s * height * 0.5f, 0.05f), new Vector3(width + 0.12f, 0.12f, 0.1f), rotation);
            }
            b.Box(p.White, At(0f, 0f, 0.05f), new Vector3(0.06f, height, 0.07f), rotation);
            b.Box(p.White, At(0f, 0f, 0.05f), new Vector3(width, 0.06f, 0.07f), rotation);
        }

        /// <summary>Hoja de granero con aspa blanca. <paramref name="foot"/> es el centro de su base.</summary>
        static void CrossDoor(SolidBuilder b, Palette p, Vector3 foot, float width, float height)
        {
            float x0 = foot.x - width * 0.5f, x1 = foot.x + width * 0.5f, y0 = foot.y, y1 = foot.y + height, z = foot.z;
            b.Box(p.RedPlanks, x0, x1, y0, y1, z, z + 0.08f);
            b.Box(p.White, x0, x0 + 0.16f, y0, y1, z, z + 0.12f);
            b.Box(p.White, x1 - 0.16f, x1, y0, y1, z, z + 0.12f);
            b.Box(p.White, x0, x1, y0, y0 + 0.16f, z, z + 0.12f);
            b.Box(p.White, x0, x1, y1 - 0.16f, y1, z, z + 0.12f);
            b.Beam(p.White, new Vector3(x0 + 0.12f, y0 + 0.12f, z + 0.09f), new Vector3(x1 - 0.12f, y1 - 0.12f, z + 0.09f), 0.05f, 0.15f);
            b.Beam(p.White, new Vector3(x0 + 0.12f, y1 - 0.12f, z + 0.095f), new Vector3(x1 - 0.12f, y0 + 0.12f, z + 0.095f), 0.05f, 0.15f);
        }

        // ---- Hojas de puerta: un metro a lo largo de Z, se estiran al colocarlas ----

        static SolidBuilder WoodDoor(Palette p)
        {
            var b = new SolidBuilder();
            foreach (float y in new[] { 0.25f, 0.55f, 0.85f, 1.15f })
                b.Box(p.Planks, -0.03f, 0.03f, y - 0.06f, y + 0.06f, 0.05f, 0.95f);
            foreach (float z in new[] { 0.06f, 0.5f, 0.94f })
                b.Box(p.DarkPlanks, 0.02f, 0.07f, 0.17f, 1.23f, z - 0.02f, z + 0.02f);
            b.Beam(p.DarkPlanks, new Vector3(0.045f, 0.25f, 0.07f), new Vector3(0.045f, 1.15f, 0.93f), 0.04f, 0.1f);
            return b;
        }

        static SolidBuilder MetalDoor(Palette p)
        {
            var b = new SolidBuilder();
            foreach (float y in new[] { 0.2f, 0.4f, 0.6f, 0.8f, 1.0f, 1.2f })
                b.Box(p.Metal, -0.02f, 0.02f, y - 0.02f, y + 0.02f, 0.05f, 0.95f);
            foreach (float z in new[] { 0.05f, 0.5f, 0.95f })
                b.Box(p.Metal, -0.025f, 0.025f, 0.18f, 1.22f, z - 0.01f, z + 0.01f);
            return b;
        }

        // ---- Prefabs y fichas ----

        static GameObject FencePrefab(string name, Material material, float postRadius, float postHeight, float[] railHeights, Vector2 railSize, SolidBuilder door)
        {
            var post = new SolidBuilder();
            post.Cylinder(material, Vector3.down * 0.7f, postHeight + 0.7f, postRadius, 8);
            Mesh postMesh = SaveMesh(post, name + "Post");

            var root = new GameObject(name);
            Transform start = Part(root, "PostA", postMesh, post.Materials), end = Part(root, "PostB", postMesh, post.Materials);
            var spans = new List<Transform>();
            if (railHeights.Length > 0)
            {
                var rail = new SolidBuilder();
                rail.Box(material, new Vector3(0f, 0f, 0.5f), new Vector3(railSize.x, railSize.y, 1f), Quaternion.identity, true);
                Mesh railMesh = SaveMesh(rail, name + "Rail");
                foreach (float height in railHeights)
                {
                    Transform part = Part(root, "Rail", railMesh, rail.Materials);
                    part.localPosition = Vector3.up * height;
                    spans.Add(part);
                }
            }
            Transform leaf = null;
            if (door != null)
            {
                leaf = Part(root, "Door", SaveMesh(door, name + "Door"), door.Materials);
                leaf.localPosition = Vector3.up * 0.02f;
            }

            // Zona de clic generosa: los alambres son muy finos.
            var click = new GameObject("Collider");
            click.transform.SetParent(root.transform, false);
            var box = click.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, postHeight * 0.5f, 0.5f);
            box.size = new Vector3(0.35f, postHeight, 1f);
            spans.Add(click.transform);

            root.AddComponent<LinearPanel>().Configure(start, end, spans.ToArray(), leaf);
            return SavePrefab(root, name);
        }

        static GameObject SolidPrefab(string name, SolidBuilder builder, SolidBuilder content = null, float contentBase = 0f)
        {
            var root = new GameObject(name);
            Mesh mesh = SaveMesh(builder, name);
            Part(root, "Model", mesh, builder.Materials);
            Bounds bounds = mesh.bounds;
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(bounds.center.x, bounds.max.y * 0.5f, bounds.center.z);
            box.size = new Vector3(bounds.size.x, bounds.max.y, bounds.size.z);
            if (content != null)
            {
                Transform fill = Part(root, "Content", SaveMesh(content, name + "Content"), content.Materials);
                fill.localPosition = Vector3.up * contentBase;
                root.AddComponent<FillLevel>().Configure(fill);
            }
            return SavePrefab(root, name);
        }

        static BuildableDefinition Building(string id, string label, Vector2 footprint, float clear, float maxDifference, SolidBuilder model) => Define(id, d =>
        {
            d.displayName = label;
            d.kind = BuildableKind.Object;
            d.category = BuildableCategory.Buildings;
            d.footprint = footprint;
            d.clearMargin = clear;
            d.maxHeightDifference = maxDifference;
        }, SolidPrefab(id, model));

        static BuildableDefinition Equipment(string id, string label, Vector2 footprint, SolidBuilder model, SolidBuilder content, float contentBase) => Define(id, d =>
        {
            d.displayName = label;
            d.kind = BuildableKind.Object;
            d.category = BuildableCategory.Equipment;
            d.footprint = footprint;
            d.clearMargin = 0.6f;
            d.maxHeightDifference = 0.45f;
        }, SolidPrefab(id, model, content, contentBase));

        /// <summary>Añade el uso para los animales a fichas nuevas o creadas antes de la Fase 3.</summary>
        static BuildableDefinition Facility(BuildableDefinition definition, FacilityKind kind, float capacity, params Rect[] walls)
        {
            if (definition.facility == FacilityKind.None)
            {
                definition.facility = kind;
                definition.capacity = capacity;
                definition.walls = walls;
                EditorUtility.SetDirty(definition);
            }
            return definition;
        }

        /// <summary>Muro por su centro y su tamaño.</summary>
        static Rect Wall(float x, float z, float width, float depth) => new Rect(x - width * 0.5f, z - depth * 0.5f, width, depth);

        static BuildableDefinition Fence(string id, string label, BuildableKind kind, GameObject prefab) => Define(id, d =>
        {
            d.displayName = label;
            d.kind = kind;
            d.category = BuildableCategory.Fences;
            d.width = 0.2f;
            d.sectionLength = 3f;
            d.clearMargin = 0.6f;
        }, prefab);

        static BuildableDefinition PathItem(string id, string label, float width, string texture, float tile)
        {
            BuildableDefinition definition = Define(id, d =>
            {
                d.displayName = label;
                d.kind = BuildableKind.Path;
                d.category = BuildableCategory.Paths;
                d.width = width;
                d.sectionLength = 6f;
                d.clearMargin = 0.4f;
            }, null);
            var material = new Material(Paths.Load<Shader>(Paths.Root + "/Shaders/Path.shader"));
            material.SetTexture("_BaseMap", Paths.Load<Texture2D>(TextureFactory.PathOf(texture)));
            material.SetFloat("_TileSize", tile);
            definition.pathMaterial = Paths.Save(material, $"{Paths.Materials}/{texture}Path.mat");
            return definition;
        }

        /// <summary>Los valores iniciales solo se aplican al crear la ficha: lo ajustado a mano se respeta.</summary>
        static BuildableDefinition Define(string id, Action<BuildableDefinition> initialize, GameObject prefab)
        {
            string path = $"{Definitions}/{id}.asset";
            bool isNew = AssetDatabase.LoadAssetAtPath<BuildableDefinition>(path) == null;
            BuildableDefinition definition = Paths.LoadOrCreate<BuildableDefinition>(path);
            if (isNew)
                initialize(definition);
            definition.id = id;
            definition.prefab = prefab;
            EditorUtility.SetDirty(definition);
            return definition;
        }

        static Transform Part(GameObject root, string name, Mesh mesh, Material[] materials)
        {
            var part = new GameObject(name);
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return part.transform;
        }

        static Mesh SaveMesh(SolidBuilder builder, string name) => Paths.Save(builder.Build(name), $"{Models}/{name}_Mesh.asset");

        static GameObject SavePrefab(GameObject root, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Models}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Material Matte(string name, string texture, Color tint)
        {
            // El shader de vegetación sirve como superficie mate: sin viento ni recorte.
            Material material = VegetationFactory.Foliage(name, texture, tint, tint, 0f, 0f, CullMode.Back);
            return material;
        }

        // ---- Iconos ----

        static void RenderIcons(List<BuildableDefinition> items)
        {
            using var studio = new IconStudio();
            foreach (BuildableDefinition item in items)
            {
                GameObject model = IconModel(item);
                List<Mesh> trimmed = TrimBelowGround(model);
                item.icon = studio.Shoot(model, Quaternion.Euler(item.kind == BuildableKind.Path ? 50f : 22f, 215f, 0f), $"{Models}/{item.id}_Icon.png");
                EditorUtility.SetDirty(item);
                Object.DestroyImmediate(model);
                trimmed.ForEach(Object.DestroyImmediate);
            }
        }

        /// <summary>Aplasta contra el suelo los cimientos y la parte enterrada de los postes.</summary>
        static List<Mesh> TrimBelowGround(GameObject model)
        {
            var copies = new List<Mesh>();
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
            {
                Mesh copy = Object.Instantiate(filter.sharedMesh);
                Vector3[] vertices = copy.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = filter.transform.TransformPoint(vertices[i]);
                    world.y = Mathf.Max(world.y, 0f);
                    vertices[i] = filter.transform.InverseTransformPoint(world);
                }
                copy.vertices = vertices;
                copy.RecalculateBounds();
                filter.sharedMesh = copy;
                copies.Add(copy);
            }
            return copies;
        }

        static GameObject IconModel(BuildableDefinition item)
        {
            if (item.kind == BuildableKind.Path)
            {
                var path = new GameObject(item.id);
                path.AddComponent<MeshFilter>().sharedMesh = PathMesh.Build(new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, 3f), item.width, new Flat());
                path.AddComponent<MeshRenderer>().sharedMaterial = item.pathMaterial;
                path.transform.position = new Vector3(0f, 0f, -3f);
                return path;
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(item.prefab);
            if (model.TryGetComponent(out LinearPanel panel))
            {
                panel.Fit(new Vector3(-1.3f, 0f, 0f), new Vector3(1.3f, 0f, 0f));
                panel.SetOpen(false, false);
            }
            return model;
        }

        sealed class Flat : Core.IWorldGround
        {
            public Rect PlayableArea => new Rect(-50f, -50f, 100f, 100f);
            public float WaterLevel => -10f;
            public float GetHeight(float x, float z) => 0f;

            public bool TryRaycast(Ray ray, float maxDistance, out Vector3 point)
            {
                point = default;
                return false;
            }
        }
    }
}
