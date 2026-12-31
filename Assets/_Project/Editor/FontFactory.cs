using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

// El modo estático está marcado como obsoleto en Unity 6.7, pero es el que evita el fallo descrito abajo.
#pragma warning disable CS0618

namespace ImperioAnimal.Editor
{
    /// <summary>
    /// Fuente con todas las letras dibujadas de antemano. La fuente dinámica por defecto las crea durante
    /// la partida y, de forma intermitente, dejaba huecos en el texto del juego compilado. Requiere el
    /// generador de texto clásico, que se activa en GameMenu.uss.
    /// </summary>
    static class FontFactory
    {
        public const string Path = Paths.Generated + "/InterfaceFont.asset";

        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<FontAsset>(Path) != null)
                return;
            Font source = Paths.Load<Font>(Paths.Root + "/Fonts/Inter-Regular.ttf"); // Licencia OFL: se puede distribuir
            FontAsset font = FontAsset.CreateFontAsset(source, 64, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            string characters = new string(Enumerable.Range(32, 95).Concat(Enumerable.Range(161, 95)).Select(i => (char)i).ToArray()) + "–—‘’“”•…€";
            if (!font.TryAddCharacters(characters, out string missing))
                Debug.LogWarning($"[Fuente] Caracteres no disponibles: {missing}");
            if (font.characterTable.Count < 180)
                throw new InvalidOperationException($"La fuente solo contiene {font.characterTable.Count} caracteres.");

            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, Path);
            font.atlasTexture.name = "Atlas";
            font.material.name = "Material";
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            AssetDatabase.AddObjectToAsset(font.material, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Path);
            Debug.Log($"[Mundo] Fuente con {font.characterTable.Count} caracteres.");
        }
    }
}
