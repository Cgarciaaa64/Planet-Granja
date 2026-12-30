using ImperioAnimal.CameraSystem;
using ImperioAnimal.UI;
using ImperioAnimal.World;
using UnityEngine;

namespace ImperioAnimal.Game
{
    /// <summary>Único punto donde se conectan los sistemas entre sí.</summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        const string EdgePanKey = "camera.edgePan";

        [SerializeField] WorldRuntime world;
        [SerializeField] CameraRigController cameraRig;
        [SerializeField] GameMenu menu;

        public WorldRuntime World => world;
        public CameraRigController CameraRig => cameraRig;
        public GameMenu Menu => menu;

        public void Configure(WorldRuntime worldRuntime, CameraRigController rig, GameMenu gameMenu)
        {
            world = worldRuntime;
            cameraRig = rig;
            menu = gameMenu;
        }

        void Start()
        {
            cameraRig.Initialize(world);
            cameraRig.IsPointerOverUI = menu.IsPointerOver;
            cameraRig.EdgePanEnabled = PlayerPrefs.GetInt(EdgePanKey, 0) == 1;

            menu.SetEdgePan(cameraRig.EdgePanEnabled);
            menu.MenuToggled += OnMenuToggled;
            menu.RecenterRequested += OnRecenterRequested;
            menu.EdgePanChanged += OnEdgePanChanged;
        }

        void OnDestroy()
        {
            if (menu == null)
                return;
            menu.MenuToggled -= OnMenuToggled;
            menu.RecenterRequested -= OnRecenterRequested;
            menu.EdgePanChanged -= OnEdgePanChanged;
        }

        void OnMenuToggled(bool open) => cameraRig.InputBlocked = open;

        void OnRecenterRequested() => cameraRig.Rig.Recenter();

        void OnEdgePanChanged(bool enabledByPlayer)
        {
            cameraRig.EdgePanEnabled = enabledByPlayer;
            PlayerPrefs.SetInt(EdgePanKey, enabledByPlayer ? 1 : 0);
        }
    }
}
