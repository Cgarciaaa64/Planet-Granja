using ImperioAnimal.Animals;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.Construction;
using ImperioAnimal.Diagnostics;
using ImperioAnimal.Economy;
using ImperioAnimal.Game;
using ImperioAnimal.UI;
using ImperioAnimal.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace ImperioAnimal.Editor
{
    /// <summary>Monta la escena jugable a partir de los recursos generados.</summary>
    static class SceneAssembler
    {
        public static void Assemble()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Los recursos se cargan después de abrir la escena, porque abrirla descarga los que estuvieran en memoria.
            var definition = Paths.Load<WorldDefinition>(Paths.WorldDefinition);
            var vegetation = Paths.Load<VegetationMap>(TerrainBaker.VegetationPath);
            var catalog = Paths.Load<BuildableCatalog>(ConstructionFactory.CatalogPath);
            SpeciesDefinition[] species = AnimalFactory.LoadAll();
            var tiles = new TerrainData[definition.tilesPerSide * definition.tilesPerSide];
            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = Paths.Load<TerrainData>(TerrainBaker.TilePath(i % definition.tilesPerSide, i / definition.tilesPerSide));
            var input = Paths.Load<InputActionAsset>(Paths.InputActions);

            WorldRuntime world = CreateWorld(definition, tiles);
            CreateWater(definition);
            var spawner = new GameObject("Vegetation").AddComponent<VegetationSpawner>();
            spawner.Configure(vegetation);
            CreateLighting();

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 45f;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 2600f;
            camera.allowHDR = true;
            var cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraObject.AddComponent<AudioListener>();
            var rig = cameraObject.AddComponent<CameraRigController>();
            rig.Configure(Paths.LoadOrCreate<CameraRigSettings>(Paths.CameraSettings), input);

            PanelSettings panel = CreatePanelSettings();
            BuildPanel buildPanel = CreateInterface<BuildPanel>("Build Panel", panel, "BuildPanel.uxml", 0);
            AnimalPanel animalPanel = CreateInterface<AnimalPanel>("Animal Panel", panel, "AnimalPanel.uxml", 1);
            EconomyPanel economyPanel = CreateInterface<EconomyPanel>("Economy Panel", panel, "EconomyPanel.uxml", 2);
            GameMenu menu = CreateInterface<GameMenu>("Interface", panel, "GameMenu.uxml", 10);
            menu.Configure(input);

            var construction = new GameObject("Construction");
            var view = construction.AddComponent<ConstructionView>();
            var tool = construction.AddComponent<ConstructionTool>();
            tool.Configure(input,
                ConstructionFactory.Ghost("GhostValid", new Color(0.35f, 0.95f, 0.4f, 0.42f), 0.5f),
                ConstructionFactory.Ghost("GhostInvalid", new Color(1f, 0.22f, 0.15f, 0.5f), 0.5f),
                ConstructionFactory.Ghost("Highlight", new Color(1f, 0.93f, 0.55f, 0.16f), 0.75f));

            var herd = new GameObject("Herd");
            var herdView = herd.AddComponent<HerdView>();
            herdView.Configure(ConstructionFactory.Ghost("Marker", new Color(1f, 0.86f, 0.25f, 0.9f), 0.1f), ConstructionFactory.Ghost("Heart", new Color(1f, 0.22f, 0.40f, 0.95f), 0f));
            var animalTool = herd.AddComponent<AnimalTool>();
            animalTool.Configure(input, Paths.Load<Material>(Paths.Materials + "/GhostValid.mat"), Paths.Load<Material>(Paths.Materials + "/GhostInvalid.mat"));

            var game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.Configure(new GameBootstrap.References
            {
                world = world,
                vegetation = spawner,
                groundCover = world.gameObject.AddComponent<GroundCover>(),
                cameraRig = rig,
                menu = menu,
                buildPanel = buildPanel,
                catalog = catalog,
                constructionView = view,
                constructionTool = tool,
                animalPanel = animalPanel,
                species = species,
                simulationSettings = Paths.LoadOrCreate<SimulationSettings>(AnimalFactory.SettingsPath),
                herdView = herdView,
                animalTool = animalTool,
                economyPanel = economyPanel,
                economySettings = Paths.Load<EconomySettings>(EconomyFactory.SettingsPath),
            });
            new GameObject("Diagnostics").AddComponent<CaptureTour>().Configure(game);

            EditorSceneManager.SaveScene(scene, Paths.Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Paths.Scene, true) };
        }

        static WorldRuntime CreateWorld(WorldDefinition definition, TerrainData[] tiles)
        {
            var root = new GameObject("World");
            Material material = Paths.Save(new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { enableInstancing = true }, Paths.Materials + "/Terrain.mat");
            var terrains = new Terrain[tiles.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                int x = i % definition.tilesPerSide, z = i / definition.tilesPerSide;
                GameObject tile = Terrain.CreateTerrainGameObject(tiles[i]);
                tile.name = $"Tile_{x}_{z}";
                tile.transform.SetParent(root.transform, false);
                tile.transform.position = definition.GetTileOrigin(x, z);
                Terrain terrain = terrains[i] = tile.GetComponent<Terrain>();
                terrain.materialTemplate = material;
                terrain.drawInstanced = true;
                terrain.heightmapPixelError = 2f;
                terrain.basemapDistance = 2000f;
                terrain.detailObjectDistance = VegetationFactory.GrassDistance;
                terrain.detailObjectDensity = 1f;
                terrain.shadowCastingMode = ShadowCastingMode.On;
                terrain.allowAutoConnect = false;
            }
            var world = root.AddComponent<WorldRuntime>();
            world.Configure(definition, terrains);
            return world;
        }

        static void CreateWater(WorldDefinition definition)
        {
            var material = new Material(Paths.Load<Shader>(Paths.Root + "/Shaders/Water.shader"));
            material.SetTexture("_WaveMap", Paths.Load<Texture2D>(TextureFactory.NormalPathOf("Waves")));

            var mesh = new Mesh
            {
                name = "WaterPlane",
                vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var water = new GameObject("Water");
            water.transform.position = new Vector3(0f, definition.waterLevel, 0f);
            // Continúa más allá del terreno: por donde sale el río se ve agua hasta la niebla.
            water.transform.localScale = new Vector3(definition.WorldSize * 1.6f, 1f, definition.WorldSize * 1.6f);
            water.AddComponent<MeshFilter>().sharedMesh = Paths.Save(mesh, Paths.Models + "/WaterPlane.asset");
            var renderer = water.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Paths.Save(material, Paths.Materials + "/Water.mat");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void CreateLighting()
        {
            var environment = new GameObject("Environment").AddComponent<WorldEnvironment>();

            var sunObject = new GameObject("Sun");
            sunObject.transform.rotation = Quaternion.Euler(41f, 62f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.945f, 0.85f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sunObject.AddComponent<UniversalAdditionalLightData>();

            RenderSettings.sun = sun;
            RenderSettings.skybox = Paths.Save(new Material(Paths.Load<Shader>(Paths.Root + "/Shaders/Sky.shader")), Paths.Materials + "/Sky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.60f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.47f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.20f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0006f;
            RenderSettings.fogColor = environment.SkyHorizon;
            // No hay sonda de reflexión horneada; el agua calcula su propio reflejo.
            RenderSettings.reflectionIntensity = 0f;

            var volume = new GameObject("PostProcess").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = ProjectConfigurator.PostProcess;
        }

        static T CreateInterface<T>(string name, PanelSettings panel, string layout, int order) where T : Component
        {
            var host = new GameObject(name);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = Paths.Load<VisualTreeAsset>($"{Paths.Root}/UI/{layout}");
            document.sortingOrder = order;
            host.AddComponent<InterfaceFont>().Configure(Paths.Load<UnityEngine.TextCore.Text.FontAsset>(FontFactory.Path));
            return host.AddComponent<T>();
        }

        static PanelSettings CreatePanelSettings()
        {
            const string path = Paths.Settings + "/PanelSettings.asset";
            var panel = Paths.LoadOrCreate<PanelSettings>(path);
            panel.themeStyleSheet = Paths.Load<ThemeStyleSheet>(Paths.Root + "/UI/Theme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 1f;
            EditorUtility.SetDirty(panel);
            return panel;
        }
    }
}
