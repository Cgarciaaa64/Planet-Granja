using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>Hasta dónde llega cada nivel de detalle y con qué frecuencia se calcula.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Niveles de simulación")]
    public sealed class SimulationSettings : ScriptableObject
    {
        [Tooltip("Metros a la cámara. Más cerca: cálculo en cada fotograma y animación completa.")]
        public float nearDistance = 90f;
        [Tooltip("Metros a la cámara. Más lejos: sin animación, con una figura fija.")]
        public float mediumDistance = 220f;
        [Tooltip("Margen para no cambiar de nivel continuamente en la frontera.")]
        [Range(0f, 0.5f)] public float hysteresis = 0.1f;
        [Tooltip("Segundos de simulación entre cálculos.")]
        public float mediumInterval = 0.2f;
        public float farInterval = 2f;

        public DetailLevel LevelFor(float distance, DetailLevel current)
        {
            float near = nearDistance * (current == DetailLevel.Near ? 1f + hysteresis : 1f);
            float medium = mediumDistance * (current == DetailLevel.Far ? 1f : 1f + hysteresis);
            return distance <= near ? DetailLevel.Near : distance <= medium ? DetailLevel.Medium : DetailLevel.Far;
        }

        public float IntervalFor(DetailLevel level) => level switch
        {
            DetailLevel.Near => 0f,
            DetailLevel.Medium => mediumInterval,
            _ => farInterval,
        };
    }
}
