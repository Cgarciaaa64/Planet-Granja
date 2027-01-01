using System;
using System.Diagnostics;
using ImperioAnimal.World;
using UnityEditor;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace ImperioAnimal.Editor
{
    /// <summary>Órdenes del menú «Imperio Animal». También se llaman desde la línea de comandos con -executeMethod.</summary>
    public static class ProjectTools
    {
        public const string BuildPath = "Builds/Windows/ImperioAnimal.exe";

        [MenuItem("Imperio Animal/Regenerar mundo")]
        public static void RegenerateWorld()
        {
            var watch = Stopwatch.StartNew();
            ProjectConfigurator.Apply();
            TextureFactory.CreateAll();
            ConstructionFactory.CreateTextures();
            Debug.Log($"[Mundo] Texturas: {watch.Elapsed.TotalSeconds:F1} s");
            BuildWorldAssets();
            Debug.Log($"[Mundo] Total: {watch.Elapsed.TotalSeconds:F1} s");
        }

        [MenuItem("Imperio Animal/Regenerar mundo (sin texturas)")]
        public static void RegenerateWorldKeepingTextures()
        {
            ProjectConfigurator.Apply();
            BuildWorldAssets();
        }

        /// <summary>Rehace solo las piezas construibles; la escena no cambia porque apunta al catálogo.</summary>
        [MenuItem("Imperio Animal/Regenerar piezas construibles")]
        public static void RegenerateConstruction()
        {
            ConstructionFactory.CreateTextures();
            ConstructionFactory.CreateAll();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Paths.Scene);
        }

        [MenuItem("Imperio Animal/Regenerar animales")]
        public static void RegenerateAnimals()
        {
            AnimalFactory.CreateAll();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Paths.Scene);
        }

        static void BuildWorldAssets()
        {
            FontFactory.Create();
            VegetationFactory.Library plants = VegetationFactory.CreateAll();
            var definition = Paths.LoadOrCreate<WorldDefinition>(Paths.WorldDefinition);
            TerrainBaker.BakeTiles(definition, plants);
            TerrainBaker.BakeVegetation(definition, plants);
            ConstructionFactory.CreateAll();
            AnimalFactory.CreateAll();
            EconomyFactory.Create();
            SceneAssembler.Assemble();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Imperio Animal/Compilar para Windows")]
        public static void BuildWindows()
        {
            ProjectConfigurator.Apply();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Paths.Scene },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"La compilación ha fallado con {report.summary.totalErrors} errores.");
            Debug.Log($"[Compilación] {BuildPath}, {report.summary.totalSize / 1048576} MB, {report.summary.totalTime.TotalSeconds:F0} s");
        }
    }
}
