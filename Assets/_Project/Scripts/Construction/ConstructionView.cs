using System.Collections.Generic;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>Mantiene la escena igual que <see cref="ConstructionState"/>: objetos, árboles retirados y hierba.</summary>
    public sealed class ConstructionView : MonoBehaviour
    {
        readonly Dictionary<int, PlacedView> _views = new Dictionary<int, PlacedView>();
        ConstructionState _state;
        IWorldGround _ground;
        IVegetation _vegetation;
        IGroundCover _cover;

        public void Initialize(ConstructionState state, IWorldGround ground, IVegetation vegetation, IGroundCover cover)
        {
            _state = state;
            _ground = ground;
            _vegetation = vegetation;
            _cover = cover;
            _state.Changed += OnChanged;
        }

        public bool TryGetView(int id, out PlacedView view) => _views.TryGetValue(id, out view);

        void OnDestroy()
        {
            if (_state != null)
                _state.Changed -= OnChanged;
        }

        void OnChanged(ConstructionChange change)
        {
            if (IsGateToggle(change))
            {
                _views[change.Added[0].id].AnimateGate(change.Added[0].open);
                return;
            }

            foreach (PlacedRecord record in change.Removed)
            {
                _views.Remove(record.id, out PlacedView view);
                Destroy(view.gameObject);
            }
            foreach (PlacedRecord record in change.Added)
                _views.Add(record.id, PlacedView.Create(_state.Catalog.Get(record.definition), record, _ground, transform));

            foreach (int id in change.ClearedVegetation)
                _vegetation.SetRemoved(id, true);
            foreach (int id in change.RestoredVegetation)
                _vegetation.SetRemoved(id, false);

            RefreshGround(change.Removed);
            RefreshGround(change.Added);
        }

        void RefreshGround(PlacedRecord[] records)
        {
            foreach (PlacedRecord record in records)
            {
                if (_state.Catalog.Get(record.definition).CoversGround)
                    _cover.Refresh(_state.FootprintOf(record).Bounds(1f), _state.IsGroundCovered);
            }
        }

        static bool IsGateToggle(ConstructionChange change) =>
            change.Removed.Length == 1 && change.Added.Length == 1 && change.Removed[0].id == change.Added[0].id && change.Removed[0].open != change.Added[0].open;
    }
}
