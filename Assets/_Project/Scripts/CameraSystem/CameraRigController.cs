using System;
using ImperioAnimal.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ImperioAnimal.CameraSystem
{
    /// <summary>Traduce teclado y ratón en órdenes para <see cref="CameraRig"/> y mueve la cámara.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRigController : MonoBehaviour
    {
        const float MaxRayDistance = 3000f;
        const float MaxDeltaTime = 0.1f;

        [SerializeField] CameraRigSettings settings;
        [SerializeField] InputActionAsset inputActions;

        Camera _camera;
        IWorldGround _ground;
        InputActionMap _map;
        InputAction _move, _yaw, _pitch, _scroll, _zoomKeys, _fast, _rotateDrag, _panDrag, _look, _point, _recenter;
        bool _rotating, _panning;

        public CameraRig Rig { get; private set; }

        /// <summary>Con la entrada bloqueada (menú abierto) la cámara termina su movimiento y se queda quieta.</summary>
        public bool InputBlocked { get; set; }

        public bool EdgePanEnabled { get; set; }

        /// <summary>Indica si el cursor está sobre la interfaz, para no mover el mundo al usar un menú.</summary>
        public Func<Vector2, bool> IsPointerOverUI { get; set; }

        public void Configure(CameraRigSettings rigSettings, InputActionAsset actions)
        {
            settings = rigSettings;
            inputActions = actions;
        }

        public void Initialize(IWorldGround ground)
        {
            _camera = GetComponent<Camera>();
            _ground = ground;
            Rig = new CameraRig(settings, ground);

            _map = inputActions.FindActionMap("Camera", true);
            _move = _map.FindAction("Move", true);
            _yaw = _map.FindAction("Yaw", true);
            _pitch = _map.FindAction("Pitch", true);
            _scroll = _map.FindAction("Scroll", true);
            _zoomKeys = _map.FindAction("ZoomKeys", true);
            _fast = _map.FindAction("Fast", true);
            _rotateDrag = _map.FindAction("RotateDrag", true);
            _panDrag = _map.FindAction("PanDrag", true);
            _look = _map.FindAction("Look", true);
            _point = _map.FindAction("Point", true);
            _recenter = _map.FindAction("Recenter", true);
            _map.Enable();
            ApplyPose();
        }

        void OnEnable() => _map?.Enable();
        void OnDisable() => _map?.Disable();

        void LateUpdate()
        {
            if (Rig == null)
                return;
            // Tiempo real: la cámara seguirá funcionando con la simulación en pausa o acelerada.
            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, MaxDeltaTime);
            if (InputBlocked)
                _rotating = _panning = false;
            else
                ReadInput(deltaTime);
            Rig.Tick(deltaTime);
            ApplyPose();
        }

        void ReadInput(float deltaTime)
        {
            if (_recenter.WasPressedThisFrame())
                Rig.Recenter();

            Vector2 pointer = _point.ReadValue<Vector2>();
            Vector2 move = _move.ReadValue<Vector2>();
            if (EdgePanEnabled && Application.isFocused && !_rotating && !_panning)
                move += EdgeDirection(pointer);
            if (move != Vector2.zero)
                Rig.Pan(move, _fast.IsPressed(), deltaTime);

            float yaw = _yaw.ReadValue<float>() * settings.keyYawSpeed * deltaTime;
            float pitch = _pitch.ReadValue<float>() * settings.keyPitchSpeed * deltaTime;
            if (yaw != 0f || pitch != 0f)
                Rig.Rotate(yaw, pitch);

            float zoom = _zoomKeys.ReadValue<float>() * settings.keyZoomStepsPerSecond * deltaTime;
            if (zoom != 0f)
                Rig.Zoom(zoom);

            ReadPointer(pointer);
        }

        void ReadPointer(Vector2 pointer)
        {
            bool overUI = IsPointerOverUI != null && IsPointerOverUI(pointer);

            // Un arrastre empieza fuera de la interfaz, pero puede terminar encima de ella.
            _rotating = _rotateDrag.IsPressed() && (_rotating || (_rotateDrag.WasPressedThisFrame() && !overUI));
            _panning = _panDrag.IsPressed() && (_panning || (_panDrag.WasPressedThisFrame() && !overUI));

            Vector2 delta = _look.ReadValue<Vector2>();
            if (_rotating)
                Rig.Rotate(delta.x * settings.dragSensitivity, -delta.y * settings.dragSensitivity);
            else if (_panning)
                Rig.PanByDrag(delta, Screen.height, _camera.fieldOfView);

            float scroll = Mathf.Clamp(_scroll.ReadValue<float>(), -4f, 4f);
            if (scroll != 0f && !overUI)
            {
                bool hit = _ground.TryRaycast(_camera.ScreenPointToRay(pointer), MaxRayDistance, out Vector3 point);
                Rig.Zoom(scroll, hit ? point : null);
            }
        }

        Vector2 EdgeDirection(Vector2 pointer)
        {
            if (pointer.x < 0f || pointer.y < 0f || pointer.x > Screen.width || pointer.y > Screen.height)
                return Vector2.zero;
            float margin = settings.edgePanMargin;
            float x = pointer.x <= margin ? -1f : pointer.x >= Screen.width - margin ? 1f : 0f;
            float y = pointer.y <= margin ? -1f : pointer.y >= Screen.height - margin ? 1f : 0f;
            return new Vector2(x, y);
        }

        void ApplyPose()
        {
            Pose pose = Rig.GetPose();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
