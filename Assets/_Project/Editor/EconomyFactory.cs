using System;
using System.IO;
using ImperioAnimal.Economy;
using UnityEditor;

namespace ImperioAnimal.Editor
{
    /// <summary>Crea las fichas de recursos y los ajustes de la economía la primera vez. Después se editan a mano.</summary>
    static class EconomyFactory
    {
        const string Folder = Paths.Settings + "/Economy";
        public const string SettingsPath = Folder + "/EconomySettings.asset";

        public static void Create()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var resources = new[]
            {
                Product("milk", "Leche", "L", 60f, 1.2f, 0.18f, 2.2f, 75f),
                Product("goat-milk", "Leche de cabra", "L", 30f, 1.9f, 0.15f, 3.4f, 24f),
                Product("eggs", "Huevos", "ud.", 40f, 1f, 0.12f, 1.7f, 30f),
                Product("wool", "Lana", "kg", 30f, 8.5f, 0.22f, 14f, 4f),
                Feed("hay", "Forraje", 250f, 120f, 0.35f),
                Feed("grain", "Pienso", 150f, 0f, 0.45f),
            };
            var settings = Paths.LoadOrCreate<EconomySettings>(SettingsPath);
            settings.resources = resources;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        static ResourceDefinition Product(string id, string label, string unit, float capacity, float wholesale, float swing, float retail, float shopDemand) => Resource(id, r =>
        {
            r.displayName = label;
            r.unit = unit;
            r.baseCapacity = capacity;
            r.wholesalePrice = wholesale;
            r.priceSwing = swing;
            r.retailPrice = retail;
            r.shopDemand = shopDemand;
        });

        static ResourceDefinition Feed(string id, string label, float capacity, float start, float price) => Resource(id, r =>
        {
            r.displayName = label;
            r.unit = "kg";
            r.baseCapacity = capacity;
            r.startAmount = start;
            r.purchasePrice = price;
        });

        static ResourceDefinition Resource(string id, Action<ResourceDefinition> initialize)
        {
            var resource = Paths.LoadOrCreate<ResourceDefinition>($"{Folder}/{id}.asset");
            if (string.IsNullOrEmpty(resource.id))
                initialize(resource);
            // Fichas de la Fase 4, creadas antes de que la tienda vendiera varios productos.
            if (id == "milk" && resource.shopDemand <= 0f)
                resource.shopDemand = 75f;
            resource.id = id;
            EditorUtility.SetDirty(resource);
            return resource;
        }
    }
}
