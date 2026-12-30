using System.IO;
using UnityEditor;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Rutas del proyecto y escritura de recursos conservando su GUID.</summary>
    static class Paths
    {
        public const string Root = "Assets/_Project";
        public const string Settings = Root + "/Settings";
        public const string Generated = Root + "/Generated";
        public const string Textures = Generated + "/Textures";
        public const string Models = Generated + "/Models";
        public const string Materials = Generated + "/Materials";
        public const string Terrain = Generated + "/Terrain";
        public const string Scene = Root + "/Scenes/World.unity";
        public const string WorldDefinition = Settings + "/WorldDefinition.asset";
        public const string CameraSettings = Settings + "/CameraRigSettings.asset";
        public const string InputActions = Root + "/Input/GameInput.inputactions";

        public static void EnsureFolders()
        {
            foreach (string folder in new[] { Settings, Textures, Models, Materials, Terrain, Root + "/Scenes" })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException($"Falta el recurso {path} ({typeof(T).Name}).");
        }

        /// <summary>Carga un ajuste editable por el usuario o lo crea la primera vez. Nunca lo sobrescribe.</summary>
        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Guarda un recurso generado. Si ya existía, conserva su GUID y sus referencias.</summary>
        public static T Save<T>(T asset, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(asset, path);
                return asset;
            }
            asset.name = existing.name;
            EditorUtility.CopySerialized(asset, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(asset);
            return existing;
        }
    }
}
