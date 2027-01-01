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
            ResourceDefinition milk = Resource("milk", r =>
            {
                r.displayName = "Leche";
                r.unit = "L";
                r.baseCapacity = 60f;
                r.wholesalePrice = 1.2f;
                r.priceSwing = 0.18f;
                r.retailPrice = 2.2f;
            });
            ResourceDefinition hay = Resource("hay", r =>
            {
                r.displayName = "Forraje";
                r.unit = "kg";
                r.baseCapacity = 250f;
                r.startAmount = 120f;
                r.purchasePrice = 0.35f;
            });
            var settings = Paths.LoadOrCreate<EconomySettings>(SettingsPath);
            settings.milk = milk;
            settings.hay = hay;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        static ResourceDefinition Resource(string id, Action<ResourceDefinition> initialize)
        {
            var resource = Paths.LoadOrCreate<ResourceDefinition>($"{Folder}/{id}.asset");
            if (string.IsNullOrEmpty(resource.id))
                initialize(resource);
            resource.id = id;
            EditorUtility.SetDirty(resource);
            return resource;
        }
    }
}
