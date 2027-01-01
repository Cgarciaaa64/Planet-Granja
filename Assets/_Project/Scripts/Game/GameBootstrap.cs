using System;
using System.IO;
using ImperioAnimal.Animals;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.Construction;
using ImperioAnimal.Core;
using ImperioAnimal.Economy;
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
            public AnimalPanel animalPanel;
            public SpeciesDefinition[] species;
            public SimulationSettings simulationSettings;
            public HerdView herdView;
            public AnimalTool animalTool;
            public EconomyPanel economyPanel;
            public EconomySettings economySettings;
        }

        [SerializeField] References references;

        const float MaxFrameSeconds = 0.1f;

        ConstructionHud _hud;
        AnimalHud _animalHud;
        EconomyHud _economyHud;

        public WorldRuntime World => references.world;
        public VegetationSpawner Vegetation => references.vegetation;
        public CameraRigController CameraRig => references.cameraRig;
        public GameMenu Menu => references.menu;
        public BuildPanel BuildPanel => references.buildPanel;
        public ConstructionTool Tool => references.constructionTool;
        public AnimalTool AnimalTool => references.animalTool;
        public HerdView HerdView => references.herdView;
        public AnimalPanel AnimalPanel => references.animalPanel;
        public ConstructionSession Construction { get; private set; }
        public AnimalSimulation Animals { get; private set; }
        public EconomyPanel EconomyPanel => references.economyPanel;
        public FarmBusiness Business { get; private set; }
        public SimulationClock Clock { get; } = new SimulationClock();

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
            var camera = CameraRig.GetComponent<Camera>();
            Tool.Initialize(Construction, references.constructionView, World, camera);
            Tool.IsPointerOverUI = Menu.IsPointerOver;
            StartAnimals(camera);
            StartBusiness();
            _hud = new ConstructionHud(Tool, BuildPanel, Animals, AnimalTool, Business);
            _economyHud = new EconomyHud(Business, Clock, EconomyPanel, BuildPanel);
            Menu.AccountsToggled += OnAccountsToggled;
            _animalHud = new AnimalHud(Animals, Business, AnimalTool, Clock, AnimalPanel, BuildPanel);
            _animalHud.FocusRequested += LookAt;
            Menu.PauseToggled += _animalHud.TogglePause;
            Menu.SpeedRequested += _animalHud.SetSpeed;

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

        void StartAnimals(Camera camera)
        {
            ConstructionState state = Construction.State;
            var navigation = new NavGrid(World, new FarmObstacles(state, Vegetation));
            Animals = new AnimalSimulation(references.species, World, navigation, new FacilityRegistry(state), references.simulationSettings, point => !state.IsGroundCovered(point));
            Construction.Rules.IsOccupied = Animals.IsOccupied;
            HerdView.Initialize(Animals, World, references.constructionView);
            AnimalTool.Initialize(Animals, HerdView, World, camera);
            AnimalTool.IsPointerOverUI = Menu.IsPointerOver;
            Tool.SelectElsewhere = AnimalTool.TrySelectAt;
            AnimalTool.Changed += OnAnimalToolChanged;
        }

        void StartBusiness()
        {
            Business = new FarmBusiness(references.economySettings, Construction.State, Animals);
            Construction.Wallet = new ConstructionWallet(Business.Ledger);
            AnimalTool.CanAcquire = Business.CanAcquire;
            // Tras la dotación inicial, cada compra se decide de una en una.
            AnimalTool.KeepPlacing = species => Business.PriceOf(species) == 0;
        }

        void OnAccountsToggled() => EconomyPanel.SetOpen(!EconomyPanel.IsOpen);

        void Update()
        {
            if (Animals == null)
                return;
            double before = Clock.Hours;
            float seconds = Menu.IsMenuOpen ? 0f : Clock.Advance(Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds));
            Animals.Tick(seconds, CameraRig.transform.position);
            Business.Advance(before, Clock.Hours);
            HerdView.Refresh(seconds);
            _hud.Tick();
            _animalHud.Tick();
            _economyHud.Tick();
        }

        void OnDestroy()
        {
            _hud?.Dispose();
            _animalHud?.Dispose();
            _economyHud?.Dispose();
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
            Menu.AccountsToggled -= OnAccountsToggled;
        }

        public void Save()
        {
            try
            {
                SaveFile.Write(SavePath, new GameSave { world = WorldId, construction = Construction.State.Capture(), herd = Animals.Capture(), hours = Clock.Hours, business = Business.Capture() });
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
            AnimalTool.BeginPlacing(null);
            // Primero lo construido: los animales necesitan sus comederos.
            int skipped = Construction.Restore(save.construction) + Animals.Restore(save.herd);
            Clock.Restore(save.hours);
            Business.Restore(save.business, Clock.Day);
            _hud.RefreshAnimals();
            _economyHud.RefreshNow();
            BuildPanel.ShowToast(skipped == 0 ? "Partida cargada" : $"Partida cargada; {skipped} elementos ya no existen");
        }

        /// <summary>Esc cierra primero lo que esté más a mano; solo si no hay nada, abre el menú.</summary>
        bool CloseOneLevel()
        {
            if (Tool.CancelStep() || AnimalTool.CancelStep())
                return true;
            if (EconomyPanel.IsOpen)
            {
                EconomyPanel.SetOpen(false);
                return true;
            }
            if (!BuildPanel.IsOpen)
                return false;
            BuildPanel.SetOpen(false);
            return true;
        }

        void OnMenuToggled(bool open)
        {
            CameraRig.InputBlocked = open;
            AnimalTool.InputBlocked = open;
            OnAnimalToolChanged();
        }

        /// <summary>Solo una herramienta escucha al ratón: mientras se coloca un animal, la de construcción espera.</summary>
        void OnAnimalToolChanged()
        {
            Tool.InputBlocked = Menu.IsMenuOpen || AnimalTool.IsActive;
            if (AnimalTool.SelectedId != 0 && Tool.SelectedId != 0)
                Tool.CancelStep();
        }

        void LookAt(Animal animal)
        {
            CameraRigState view = CameraRig.Rig.Target;
            view.Focus = new Vector3(animal.position.x, 0f, animal.position.y);
            view.Distance = Mathf.Min(view.Distance, 22f);
            CameraRig.Rig.SetTarget(view);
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
