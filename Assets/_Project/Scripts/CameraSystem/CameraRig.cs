using System;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.CameraSystem
{
    /// <summary>La cámara orbita alrededor de un foco situado sobre el suelo.</summary>
    public struct CameraRigState
    {
        public Vector3 Focus;
        public float Yaw;
        public float Pitch;
        public float Distance;
    }

    /// <summary>
    /// Lógica de la cámara libre, sin entrada ni componentes. Las órdenes modifican el estado objetivo
    /// y <see cref="Tick"/> acerca el estado visible a él.
    /// </summary>
    public sealed class CameraRig
    {
        readonly CameraRigSettings _settings;
        readonly IWorldGround _ground;
        CameraRigState _target, _current;

        public CameraRig(CameraRigSettings settings, IWorldGround ground)
        {
            _settings = settings != null ? settings : throw new ArgumentNullException(nameof(settings));
            _ground = ground ?? throw new ArgumentNullException(nameof(ground));
            Recenter();
            Snap();
        }

        public CameraRigState Target => _target;
        public CameraRigState Current => _current;

        public void SetTarget(CameraRigState state)
        {
            _target = state;
            Constrain();
        }

        /// <summary>Vuelve a la vista inicial girando por el camino más corto.</summary>
        public void Recenter()
        {
            SetTarget(new CameraRigState
            {
                Focus = new Vector3(_settings.startFocus.x, 0f, _settings.startFocus.y),
                Yaw = _current.Yaw + Mathf.DeltaAngle(_current.Yaw, _settings.startYaw),
                Pitch = _settings.startPitch,
                Distance = _settings.startDistance,
            });
        }

        /// <param name="direction">x = derecha, y = adelante, respecto a la vista.</param>
        public void Pan(Vector2 direction, bool fast, float deltaTime)
        {
            direction = Vector2.ClampMagnitude(direction, 1f);
            float speed = Mathf.Max(_settings.minPanSpeed, _target.Distance * _settings.panSpeed);
            if (fast)
                speed *= _settings.fastMultiplier;
            MoveFocus(direction * (speed * deltaTime));
        }

        /// <summary>Arrastra el terreno: el punto agarrado sigue al cursor.</summary>
        public void PanByDrag(Vector2 pixels, float screenHeight, float verticalFov)
        {
            float metersPerPixel = 2f * _target.Distance * Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, screenHeight);
            float foreshortening = Mathf.Max(0.35f, Mathf.Sin(_target.Pitch * Mathf.Deg2Rad));
            MoveFocus(new Vector2(-pixels.x, -pixels.y / foreshortening) * metersPerPixel);
        }

        public void Rotate(float yawDegrees, float pitchDegrees)
        {
            _target.Yaw += yawDegrees;
            _target.Pitch += pitchDegrees;
            Constrain();
        }

        /// <param name="steps">Positivo acerca.</param>
        /// <param name="anchor">Punto que debe quedarse quieto en pantalla, normalmente bajo el cursor.</param>
        public void Zoom(float steps, Vector3? anchor = null)
        {
            float before = _target.Distance;
            float after = Mathf.Clamp(before * Mathf.Pow(1f - _settings.zoomStep, steps), _settings.minDistance, _settings.maxDistance);
            _target.Distance = after;
            if (anchor.HasValue)
            {
                float ratio = after / before;
                Vector3 pivot = anchor.Value;
                _target.Focus.x = pivot.x + (_target.Focus.x - pivot.x) * ratio;
                _target.Focus.z = pivot.z + (_target.Focus.z - pivot.z) * ratio;
            }
            Constrain();
        }

        public void Tick(float deltaTime)
        {
            // Exponencial: el movimiento es igual a 30 que a 144 fotogramas por segundo.
            float t = 1f - Mathf.Exp(-_settings.sharpness * deltaTime);
            _current.Focus = Vector3.Lerp(_current.Focus, _target.Focus, t);
            _current.Yaw = Mathf.Lerp(_current.Yaw, _target.Yaw, t);
            _current.Pitch = Mathf.Lerp(_current.Pitch, _target.Pitch, t);
            _current.Distance = Mathf.Lerp(_current.Distance, _target.Distance, t);

            if (Mathf.Abs(_target.Yaw) > 720f)
            {
                float turns = Mathf.Round(_target.Yaw / 360f) * 360f;
                _target.Yaw -= turns;
                _current.Yaw -= turns;
            }
        }

        /// <summary>Coloca la vista en el objetivo sin transición.</summary>
        public void Snap() => _current = _target;

        public Pose GetPose()
        {
            Vector3 back = Quaternion.Euler(_current.Pitch, _current.Yaw, 0f) * Vector3.back;
            Vector3 position = _current.Focus + back * _current.Distance;
            float floor = SurfaceHeight(position.x, position.z) + _settings.groundClearance;
            if (position.y < floor)
                position.y = floor;
            return new Pose(position, Quaternion.LookRotation(_current.Focus - position, Vector3.up));
        }

        void MoveFocus(Vector2 meters)
        {
            Vector3 offset = Quaternion.Euler(0f, _target.Yaw, 0f) * new Vector3(meters.x, 0f, meters.y);
            _target.Focus += offset;
            Constrain();
        }

        void Constrain()
        {
            Rect area = _ground.PlayableArea;
            _target.Focus.x = Mathf.Clamp(_target.Focus.x, area.xMin, area.xMax);
            _target.Focus.z = Mathf.Clamp(_target.Focus.z, area.yMin, area.yMax);
            _target.Focus.y = SurfaceHeight(_target.Focus.x, _target.Focus.z);
            _target.Pitch = Mathf.Clamp(_target.Pitch, _settings.minPitch, _settings.maxPitch);
            _target.Distance = Mathf.Clamp(_target.Distance, _settings.minDistance, _settings.maxDistance);
        }

        float SurfaceHeight(float x, float z) => Mathf.Max(_ground.GetHeight(x, z), _ground.WaterLevel);
    }
}
