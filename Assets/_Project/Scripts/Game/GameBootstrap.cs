using System;
using System.IO;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.Construction;
using ImperioAnimal.UI;
using ImperioAnimal.World;
using UnityEngine;

namespace ImperioAnimal.Game
{
    /// <summary>Único punto donde se conectan los sistemas entre sí.</summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        const string EdgePanKey = "camera.edgePan";

        [Serializable]
        public struct References
        {
            public WorldRuntime world;
            public VegetationSpawner vegetation;
            public GroundCover groundCover;
            public CameraRigController cameraRig;
            public GameMenu menu;
            public BuildPanel buildPanel;
            public BuildableCatalog catalog;
            public ConstructionView constructionView;
            public ConstructionTool constructionTool;
        }

        [SerializeField] References references;

        ConstructionHud _hud;

        public WorldRuntime World => references.world;
        public VegetationSpawner Vegetation => references.vegetation;
        public CameraRigController CameraRig => references.cameraRig;
        public GameMenu Menu => references.menu;
        public BuildPanel BuildPanel => references.buildPanel;
        public ConstructionTool Tool => references.constructionTool;
        public ConstructionSession Construction { get; private set; }

        /// <summary>Archivo de la partida; las pruebas usan uno propio.</summary>
        public string SavePath { get; set; }

        string WorldId => $"{World.Definition.seed}/{World.Definition.tilesPerSide}x{World.Definition.tileSize:F0}/{Vegetation.SpawnedCount}";

        public void Configure(References sceneReferences) => references = sceneReferences;

        void Start()
        {
            SavePath = SaveFile.DefaultPath;

            CameraRig.Initialize(World);
            CameraRig.IsPointerOverUI = Menu.IsPointerOver;
            CameraRig.EdgePanEnabled = PlayerPrefs.GetInt(EdgePanKey, 0) == 1;

            Construction = new ConstructionSession(references.catalog, World, Vegetation);
            references.constructionView.Initialize(Construction.State, World, Vegetation, references.groundCover);
            Tool.Initialize(Construction, references.constructionView, World, CameraRig.GetComponent<Camera>());
            Tool.IsPointerOverUI = Menu.IsPointerOver;
            _hud = new ConstructionHud(Tool, BuildPanel);

            BuildPanel.OpenChanged += Menu.SuppressHelp;
            Menu.SetEdgePan(CameraRig.EdgePanEnabled);
            Menu.EscapeHandler = CloseOneLevel;
            Menu.MenuToggled += OnMenuToggled;
            Menu.RecenterRequested += OnRecenterRequested;
            Menu.EdgePanChanged += OnEdgePanChanged;
            Menu.BuildToggled += OnBuildToggled;
            Menu.SaveRequested += Save;
            Menu.LoadRequested += Load;
        }

        void Update() => _hud?.Tick();

        void OnDestroy()
        {
            _hud?.Dispose();
            if (Menu == null)
                return;
            if (BuildPanel != null)
                BuildPanel.OpenChanged -= Menu.SuppressHelp;
            Menu.MenuToggled -= OnMenuToggled;
            Menu.RecenterRequested -= OnRecenterRequested;
            Menu.EdgePanChanged -= OnEdgePanChanged;
            Menu.BuildToggled -= OnBuildToggled;
            Menu.SaveRequested -= Save;
            Menu.LoadRequested -= Load;
        }

        public void Save()
        {
            try
            {
                SaveFile.Write(SavePath, new GameSave { world = WorldId, construction = Construction.State.Capture() });
                BuildPanel.ShowToast("Partida guardada");
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogException(exception);
                BuildPanel.ShowToast("No se ha podido guardar la partida");
            }
        }

        public void Load()
        {
            if (!SaveFile.TryRead(SavePath, WorldId, out GameSave save, out string error))
            {
                BuildPanel.ShowToast(error);
                return;
            }
            Tool.SelectItem(null);
            int skipped = Construction.Restore(save.construction);
            BuildPanel.ShowToast(skipped == 0 ? "Partida cargada" : $"Partida cargada; {skipped} piezas ya no existen");
        }

        /// <summary>Esc cierra primero lo que esté más a mano; solo si no hay nada, abre el menú.</summary>
        bool CloseOneLevel()
        {
            if (Tool.CancelStep())
                return true;
            if (!BuildPanel.IsOpen)
                return false;
            BuildPanel.SetOpen(false);
            return true;
        }

        void OnMenuToggled(bool open)
        {
            CameraRig.InputBlocked = open;
            Tool.InputBlocked = open;
        }

        void OnBuildToggled() => BuildPanel.SetOpen(!BuildPanel.IsOpen);

        void OnRecenterRequested() => CameraRig.Rig.Recenter();

        void OnEdgePanChanged(bool enabledByPlayer)
        {
            CameraRig.EdgePanEnabled = enabledByPlayer;
            PlayerPrefs.SetInt(EdgePanKey, enabledByPlayer ? 1 : 0);
        }
    }
}
