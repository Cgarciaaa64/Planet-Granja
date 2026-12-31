using ImperioAnimal.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImperioAnimal.Construction
{
    /// <summary>Objeto visible de una pieza construida. Permite saber qué pieza hay bajo el cursor.</summary>
    public sealed class PlacedView : MonoBehaviour
    {
        Mesh _ownedMesh;
        LinearPanel _panel;

        public int Id { get; private set; }

        public static PlacedView Create(BuildableDefinition definition, in PlacedRecord record, IWorldGround ground, Transform parent)
        {
            GameObject instance;
            Mesh mesh = null;
            if (definition.kind == BuildableKind.Path)
            {
                instance = new GameObject(definition.displayName);
                instance.transform.SetParent(parent, false);
                mesh = PathMesh.Build(record.start, record.end, definition.width, ground);
                instance.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = instance.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = definition.pathMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                instance = Instantiate(definition.prefab, parent);
                instance.name = definition.displayName;
            }
            PlacedView view = instance.AddComponent<PlacedView>();
            view.Id = record.id;
            view._ownedMesh = mesh;
            view._panel = instance.GetComponent<LinearPanel>();
            view.Pose(record);
            return view;
        }

        public void Pose(in PlacedRecord record)
        {
            if (_panel != null)
            {
                _panel.Fit(record.start, record.end);
                _panel.SetOpen(record.open, false);
            }
            else
            {
                transform.SetPositionAndRotation(record.start, Quaternion.Euler(0f, record.yaw, 0f));
            }
        }

        public void AnimateGate(bool open) => _panel.SetOpen(open, true);

        void OnDestroy()
        {
            if (_ownedMesh != null)
                Destroy(_ownedMesh);
        }
    }
}
