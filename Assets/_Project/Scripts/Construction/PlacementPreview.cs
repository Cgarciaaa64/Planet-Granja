using System.Collections.Generic;
using ImperioAnimal.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImperioAnimal.Construction
{
    /// <summary>Silueta de lo que se va a construir: verde si cabe, roja si no.</summary>
    sealed class PlacementPreview
    {
        readonly IWorldGround _ground;
        readonly Transform _parent;
        readonly Material _valid, _invalid;
        readonly List<PlacedView> _views = new List<PlacedView>();
        readonly List<Renderer> _renderers = new List<Renderer>();
        BuildableDefinition _definition;

        public PlacementPreview(IWorldGround ground, Transform parent, Material valid, Material invalid)
        {
            _ground = ground;
            _parent = parent;
            _valid = valid;
            _invalid = invalid;
        }

        public void Show(BuildableDefinition definition, IReadOnlyList<PlacedRecord> records, bool valid)
        {
            // Los caminos tienen una malla distinta en cada posición; el resto reutiliza sus objetos.
            if (_definition != definition || definition.kind == BuildableKind.Path)
                Hide();
            _definition = definition;
            for (int i = _views.Count - 1; i >= records.Count; i--)
            {
                Object.Destroy(_views[i].gameObject);
                _views.RemoveAt(i);
            }
            for (int i = 0; i < records.Count; i++)
            {
                if (i < _views.Count)
                    _views[i].Pose(records[i]);
                else
                    _views.Add(CreateGhost(definition, records[i]));
                Paint(_views[i], valid ? _valid : _invalid);
            }
        }

        public void Hide()
        {
            foreach (PlacedView view in _views)
                Object.Destroy(view.gameObject);
            _views.Clear();
            _definition = null;
        }

        PlacedView CreateGhost(BuildableDefinition definition, in PlacedRecord record)
        {
            PlacedView view = PlacedView.Create(definition, record, _ground, _parent);
            foreach (Collider collider in view.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            foreach (Renderer renderer in view.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            return view;
        }

        void Paint(PlacedView view, Material material)
        {
            view.GetComponentsInChildren(_renderers);
            foreach (Renderer renderer in _renderers)
            {
                if (renderer.sharedMaterial == material)
                    continue;
                var materials = new Material[renderer.sharedMaterials.Length];
                System.Array.Fill(materials, material);
                renderer.sharedMaterials = materials;
            }
        }
    }
}
