using System;
using UnityEngine;

namespace ImperioAnimal.World
{
    [Serializable]
    public struct VegetationInstance
    {
        public int prototype;
        public Vector3 position;
        public float yaw;
        public float scale;
    }

    /// <summary>Plantas y rocas del mundo como datos. El índice de cada una es su identificador estable.</summary>
    public sealed class VegetationMap : ScriptableObject
    {
        public GameObject[] prototypes = Array.Empty<GameObject>();
        [Tooltip("Radio en metros que corta el paso de cada tipo, a escala 1.")]
        public float[] blockingRadii = Array.Empty<float>();
        public VegetationInstance[] instances = Array.Empty<VegetationInstance>();
    }
}
