using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace ImperioAnimal.Editor
{
    /// <summary>Fotografía modelos para los iconos del panel, con luz y fondo transparente.</summary>
    sealed class IconStudio : IDisposable
    {
        const int Size = 256;

        readonly Camera _camera;
        readonly RenderTexture _target;

        public IconStudio()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.68f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.52f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.3f, 0.27f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.9f;
            sun.transform.rotation = Quaternion.Euler(42f, 200f, 0f);

            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderShadows = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.allowHDR = false;
            _camera.fieldOfView = 25f;
            _target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _camera.targetTexture = _target;
            // El primer dibujado de una escena recién creada aún no tiene luz.
            _camera.Render();
        }

        public Texture2D Shoot(GameObject model, Quaternion view, string path)
        {
            Bounds bounds = default;
            bool first = true;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (first)
                    bounds = renderer.bounds;
                else
                    bounds.Encapsulate(renderer.bounds);
                first = false;
            }
            float distance = bounds.extents.magnitude / Mathf.Sin(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.9f;
            _camera.transform.SetPositionAndRotation(bounds.center - view * Vector3.forward * distance, view);
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = distance * 3f;
            _camera.Render();
            _camera.Render();

            RenderTexture.active = _target;
            var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.GUI;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return Paths.Load<Texture2D>(path);
        }

        public void Dispose()
        {
            _camera.targetTexture = null;
            _target.Release();
        }
    }
}
