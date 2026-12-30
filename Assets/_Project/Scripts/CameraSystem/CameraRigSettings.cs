using UnityEngine;

namespace ImperioAnimal.CameraSystem
{
    /// <summary>Tacto de la cámara. Se ajusta en el inspector, también durante la partida.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Ajustes de cámara")]
    public sealed class CameraRigSettings : ScriptableObject
    {
        [Header("Límites")]
        [Min(1f)] public float minDistance = 7f;
        [Min(2f)] public float maxDistance = 420f;
        [Range(1f, 89f)] public float minPitch = 10f;
        [Range(1f, 89f)] public float maxPitch = 86f;
        [Tooltip("Altura mínima de la cámara sobre el suelo o el agua.")]
        [Min(0.5f)] public float groundClearance = 2f;

        [Header("Desplazamiento")]
        [Tooltip("Metros por segundo por cada metro de distancia: más lejos, más rápido.")]
        public float panSpeed = 0.95f;
        public float minPanSpeed = 9f;
        public float fastMultiplier = 2.5f;
        [Min(1f)] public float edgePanMargin = 6f;

        [Header("Giro")]
        public float keyYawSpeed = 95f;
        public float keyPitchSpeed = 50f;
        [Tooltip("Grados por píxel al arrastrar.")]
        public float dragSensitivity = 0.22f;

        [Header("Zoom")]
        [Tooltip("Fracción de la distancia que recorre cada paso de rueda.")]
        [Range(0.02f, 0.5f)] public float zoomStep = 0.14f;
        public float keyZoomStepsPerSecond = 9f;

        [Header("Suavizado")]
        [Min(0.5f)] public float sharpness = 11f;

        [Header("Vista inicial")]
        public Vector2 startFocus = new Vector2(70f, -40f);
        public float startYaw = -38f;
        public float startPitch = 21f;
        public float startDistance = 130f;
    }
}
