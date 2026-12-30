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
        public VegetationInstance[] instances = Array.Empty<VegetationInstance>();
    }
}
