using UnityEngine;

namespace ImperioAnimal.World
{
    /// <summary>Crea los objetos del mapa de vegetación. El GPU Resident Drawer los agrupa al dibujarlos.</summary>
    public sealed class VegetationSpawner : MonoBehaviour
    {
        [SerializeField] VegetationMap map;

        public int SpawnedCount { get; private set; }

        public void Configure(VegetationMap vegetationMap) => map = vegetationMap;

        void Awake()
        {
            Transform parent = transform;
            foreach (VegetationInstance item in map.instances)
            {
                GameObject instance = Instantiate(map.prototypes[item.prototype], item.position, Quaternion.Euler(0f, item.yaw, 0f), parent);
                instance.transform.localScale = Vector3.one * item.scale;
            }
            SpawnedCount = map.instances.Length;
        }
    }
}
