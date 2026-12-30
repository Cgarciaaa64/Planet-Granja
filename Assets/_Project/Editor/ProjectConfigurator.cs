using System;
using System.Linq;
using ImperioAnimal.Core;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ImperioAnimal.Editor
{
    /// <summary>Ajustes gráficos y del proyecto, reproducibles desde código.</summary>
    static class ProjectConfigurator
    {
        const string UrpPackage = "Packages/com.unity.render-pipelines.universal";
        const string PipelinePath = Paths.Settings + "/URP_High.asset";
        const string RendererPath = Paths.Settings + "/URP_Renderer.asset";
        const string ProfilePath = Paths.Settings + "/PostProcess.asset";

        public static VolumeProfile PostProcess => Paths.Load<VolumeProfile>(ProfilePath);

        public static void Apply()
        {
            Paths.EnsureFolders();
            UniversalRenderPipelineAsset pipeline = CreatePipeline();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            // El GPU Resident Drawer necesita estas variantes de shader también en el juego compilado.
            var graphics = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            Set(graphics, "m_BrgStripping", p => p.intValue = (int)BatchRendererGroupStrippingMode.KeepAll);
            graphics.ApplyModifiedPropertiesWithoutUndo();

            int selected = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = null;
                QualitySettings.lodBias = 1.5f;
                QualitySettings.vSyncCount = 1;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            }
            QualitySettings.SetQualityLevel(selected, false);

            PlayerSettings.companyName = "Imperio Animal";
            PlayerSettings.productName = "Imperio Animal";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            // Una sola API: compilar también para DX11 duplica el tiempo y el tamaño de los shaders.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
            CreatePostProcess();
            AssetDatabase.SaveAssets();
        }

        static UniversalRenderPipelineAsset CreatePipeline()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                renderer.postProcessData = Paths.Load<PostProcessData>(UrpPackage + "/Runtime/Data/PostProcessData.asset");
                ResourceReloader.ReloadAllNullIn(renderer, UrpPackage);
                AddAmbientOcclusion(renderer);
            }
            renderer.renderingMode = RenderingMode.ForwardPlus;
            EditorUtility.SetDirty(renderer);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            pipeline.supportsCameraDepthTexture = true;
            pipeline.supportsCameraOpaqueTexture = true;
            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 4;
            pipeline.shadowDistance = 320f;
            pipeline.shadowCascadeCount = 4;
            pipeline.cascade4Split = new Vector3(0.07f, 0.2f, 0.48f);
            pipeline.gpuResidentDrawerMode = GPUResidentDrawerMode.InstancedDrawing;

            var serialized = new SerializedObject(pipeline);
            Set(serialized, "m_SoftShadowsSupported", p => p.boolValue = true);
            Set(serialized, "m_MainLightShadowmapResolution", p => p.intValue = 4096);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        static void AddAmbientOcclusion(UniversalRendererData renderer)
        {
            // El tipo es interno de URP: se localiza por nombre.
            Type type = TypeCache.GetTypesDerivedFrom<ScriptableRendererFeature>().First(t => t.Name == "ScreenSpaceAmbientOcclusion");
            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = "Oclusión ambiental";
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);

            var settings = new SerializedObject(feature);
            Set(settings, "m_Settings.Source", p => p.intValue = 0); // A partir de la profundidad, sin pase de normales.
            Set(settings, "m_Settings.Downsample", p => p.boolValue = true);
            Set(settings, "m_Settings.Intensity", p => p.floatValue = 1.6f);
            Set(settings, "m_Settings.Radius", p => p.floatValue = 0.5f);
            settings.ApplyModifiedPropertiesWithoutUndo();

            var serialized = new SerializedObject(renderer);
            SerializedProperty features = serialized.FindProperty("m_RendererFeatures"), map = serialized.FindProperty("m_RendererFeatureMap");
            features.arraySize = map.arraySize = 1;
            features.GetArrayElementAtIndex(0).objectReferenceValue = feature;
            map.GetArrayElementAtIndex(0).longValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreatePostProcess()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath) != null)
                return;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            T Add<T>() where T : VolumeComponent
            {
                T component = profile.Add<T>();
                component.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(component, profile);
                return component;
            }
            Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var color = Add<ColorAdjustments>();
            color.postExposure.Override(0.15f);
            color.contrast.Override(12f);
            color.saturation.Override(8f);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.25f);
            bloom.scatter.Override(0.6f);
            var vignette = Add<Vignette>();
            vignette.intensity.Override(0.17f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
        }

        static void Set(SerializedObject target, string path, Action<SerializedProperty> assign)
        {
            SerializedProperty property = target.FindProperty(path);
            if (property == null)
                throw new InvalidOperationException($"URP ha cambiado: no existe el ajuste '{path}'.");
            assign(property);
        }
    }
}
