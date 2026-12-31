using System;
using System.Collections.Generic;
using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>Piezas disponibles, en el orden en que se muestran.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Catálogo de construcción")]
    public sealed class BuildableCatalog : ScriptableObject
    {
        public BuildableDefinition[] items = Array.Empty<BuildableDefinition>();

        Dictionary<string, BuildableDefinition> _byId;

        public bool TryGet(string id, out BuildableDefinition definition)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, BuildableDefinition>();
                foreach (BuildableDefinition item in items)
                    _byId.Add(item.id, item);
            }
            definition = null;
            return id != null && _byId.TryGetValue(id, out definition);
        }

        public BuildableDefinition Get(string id) =>
            TryGet(id, out BuildableDefinition definition) ? definition : throw new KeyNotFoundException($"No existe la pieza «{id}» en el catálogo.");

        void OnValidate() => _byId = null;
    }
}
