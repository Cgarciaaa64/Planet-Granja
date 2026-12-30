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

        [SerializeField] InputActionAsset inputActions;

        InputActionMap _map;
        InputAction _toggleHelp, _toggleMenu;
        VisualElement _root, _help, _menu;
        Toggle _edgePan;

        public bool IsMenuOpen { get; private set; }
        public bool IsHelpVisible { get; private set; } = true;

        public event Action<bool> MenuToggled;
        public event Action<bool> EdgePanChanged;
        public event Action RecenterRequested;

        public void Configure(InputActionAsset actions) => inputActions = actions;

        void OnEnable()
        {
            _root = GetComponent<UIDocument>().rootVisualElement;
            _help = _root.Q("help");
            _menu = _root.Q("menu");
            _edgePan = _root.Q<Toggle>("edge-pan");
            _root.Q<Button>("resume").clicked += CloseMenu;
            _root.Q<Button>("recenter").clicked += Recenter;
            _root.Q<Button>("quit").clicked += Quit;
            _edgePan.RegisterValueChangedCallback(change => EdgePanChanged?.Invoke(change.newValue));

            _map = inputActions.FindActionMap("Interface", true);
            _toggleHelp = _map.FindAction("ToggleHelp", true);
            _toggleMenu = _map.FindAction("ToggleMenu", true);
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
            if (_toggleMenu.WasPressedThisFrame())
                SetMenuOpen(!IsMenuOpen);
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

        void Recenter()
        {
            RecenterRequested?.Invoke();
            CloseMenu();
        }

        void Refresh()
        {
            _help.EnableInClassList(HiddenClass, !IsHelpVisible || IsMenuOpen);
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
