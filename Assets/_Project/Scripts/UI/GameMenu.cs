using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ImperioAnimal.UI
{
    /// <summary>Ayuda de controles (F1) y menú (Esc).</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameMenu : MonoBehaviour
    {
        const string HiddenClass = "hidden";

        bool _helpSuppressed;

        [SerializeField] InputActionAsset inputActions;

        InputActionMap _map;
        InputAction _toggleHelp, _toggleMenu, _toggleBuild, _save, _load, _pause, _speed1, _speed2, _accounts;
        VisualElement _root, _help, _menu;
        Toggle _edgePan;

        public bool IsMenuOpen { get; private set; }
        public bool IsHelpVisible { get; private set; } = true;

        public event Action<bool> MenuToggled;
        public event Action<bool> EdgePanChanged;
        public event Action RecenterRequested;
        public event Action BuildToggled;
        public event Action SaveRequested;
        public event Action LoadRequested;
        public event Action PauseToggled;
        public event Action AccountsToggled;
        /// <summary>Velocidad elegida con el teclado: 1 normal, 2 rápida.</summary>
        public event Action<int> SpeedRequested;

        /// <summary>Se consulta antes de abrir el menú con Esc. Devuelve verdadero si la tecla ya se ha usado.</summary>
        public Func<bool> EscapeHandler { get; set; }

        public void Configure(InputActionAsset actions) => inputActions = actions;

        void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _help = _root.Q("help");
            _menu = _root.Q("menu");
            _edgePan = _root.Q<Toggle>("edge-pan");
            _root.Q<Button>("resume").clicked += CloseMenu;
            _root.Q<Button>("recenter").clicked += Recenter;
            _root.Q<Button>("save").clicked += () => CloseAnd(SaveRequested);
            _root.Q<Button>("load").clicked += () => CloseAnd(LoadRequested);
            _root.Q<Button>("quit").clicked += Quit;
            _edgePan.RegisterValueChangedCallback(change => EdgePanChanged?.Invoke(change.newValue));

            _map = inputActions.FindActionMap("Interface", true);
            _toggleHelp = _map.FindAction("ToggleHelp", true);
            _toggleMenu = _map.FindAction("ToggleMenu", true);
            _toggleBuild = _map.FindAction("ToggleBuild", true);
            _save = _map.FindAction("Save", true);
            _load = _map.FindAction("Load", true);
            _accounts = _map.FindAction("ToggleAccounts", true);
            _pause = _map.FindAction("Pause", true);
            _speed1 = _map.FindAction("Speed1", true);
            _speed2 = _map.FindAction("Speed2", true);
            _map.Enable();
            Refresh();
        }

        void OnDisable() => _map?.Disable();

        void Update()
        {
            if (_toggleHelp.WasPressedThisFrame())
            {
                IsHelpVisible = !IsHelpVisible;
                Refresh();
            }
            if (_toggleMenu.WasPressedThisFrame() && (IsMenuOpen || EscapeHandler == null || !EscapeHandler()))
                SetMenuOpen(!IsMenuOpen);
            if (IsMenuOpen)
                return;
            if (_toggleBuild.WasPressedThisFrame())
                BuildToggled?.Invoke();
            if (_save.WasPressedThisFrame())
                SaveRequested?.Invoke();
            if (_load.WasPressedThisFrame())
                LoadRequested?.Invoke();
            if (_accounts.WasPressedThisFrame())
                AccountsToggled?.Invoke();
            if (_pause.WasPressedThisFrame())
                PauseToggled?.Invoke();
            if (_speed1.WasPressedThisFrame())
                SpeedRequested?.Invoke(1);
            if (_speed2.WasPressedThisFrame())
                SpeedRequested?.Invoke(2);
        }

        /// <summary>Aparta la ayuda mientras se construye, para no tapar el terreno.</summary>
        public void SuppressHelp(bool suppressed)
        {
            _helpSuppressed = suppressed;
            Refresh();
        }

        public void SetEdgePan(bool value) => _edgePan.SetValueWithoutNotify(value);

        /// <param name="screenPoint">En píxeles, con el origen abajo a la izquierda.</param>
        public bool IsPointerOver(Vector2 screenPoint)
        {
            IPanel panel = _root?.panel;
            if (panel == null)
                return false;
            var flipped = new Vector2(screenPoint.x, Screen.height - screenPoint.y);
            return panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, flipped)) != null;
        }

        void SetMenuOpen(bool open)
        {
            if (IsMenuOpen == open)
                return;
            IsMenuOpen = open;
            Refresh();
            MenuToggled?.Invoke(open);
        }

        void CloseMenu() => SetMenuOpen(false);

        void Recenter() => CloseAnd(RecenterRequested);

        void CloseAnd(Action action)
        {
            CloseMenu();
            action?.Invoke();
        }

        void Refresh()
        {
            _help.EnableInClassList(HiddenClass, !IsHelpVisible || IsMenuOpen || _helpSuppressed);
            _menu.EnableInClassList(HiddenClass, !IsMenuOpen);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
