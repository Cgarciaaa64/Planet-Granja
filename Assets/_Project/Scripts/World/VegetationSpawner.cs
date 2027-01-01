using System;
using System.Collections.Generic;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.World
{
    /// <summary>Crea los objetos del mapa de vegetación. El GPU Resident Drawer los agrupa al dibujarlos.</summary>
    public sealed class VegetationSpawner : MonoBehaviour, IVegetation
    {
        const float CellSize = 16f;

        [SerializeField] VegetationMap map;

        readonly SpatialGrid _grid = new SpatialGrid(CellSize);
        readonly List<int> _query = new List<int>();
        GameObject[] _objects = Array.Empty<GameObject>();

        public int SpawnedCount => _objects.Length;

        public void Configure(VegetationMap vegetationMap) => map = vegetationMap;

        void Awake()
        {
            Transform parent = transform;
            _objects = new GameObject[map.instances.Length];
            for (int i = 0; i < _objects.Length; i++)
            {
                VegetationInstance item = map.instances[i];
                GameObject instance = Instantiate(map.prototypes[item.prototype], item.position, Quaternion.Euler(0f, item.yaw, 0f), parent);
                instance.transform.localScale = Vector3.one * item.scale;
                _objects[i] = instance;
                _grid.Add(i, new Rect(item.position.x, item.position.z, 0f, 0f));
            }
        }

        public void FindInArea(in OrientedRect area, float margin, List<int> results)
        {
            _query.Clear();
            _grid.Query(area.Bounds(margin), _query);
            foreach (int id in _query)
            {
                Vector3 position = map.instances[id].position;
                if (_objects[id].activeSelf && area.Contains(new Vector2(position.x, position.z), margin))
                    results.Add(id);
            }
        }

        public void SetRemoved(int id, bool removed)
        {
            // Una partida puede venir de una versión del mundo con más plantas.
            if (id >= 0 && id < _objects.Length)
                _objects[id].SetActive(!removed);
        }

        public void CollectTrunks(Rect area, List<Vector3> circles)
        {
            const float margin = 3f; // Radio de la roca más grande.
            _query.Clear();
            _grid.Query(new Rect(area.x - margin, area.y - margin, area.width + margin * 2f, area.height + margin * 2f), _query);
            foreach (int id in _query)
            {
                VegetationInstance item = map.instances[id];
                if (_objects[id].activeSelf)
                    circles.Add(new Vector3(item.position.x, item.position.z, map.blockingRadii[item.prototype] * item.scale));
            }
        }

        public bool IsRemoved(int id) => !_objects[id].activeSelf;
    }
}
