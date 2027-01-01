using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ImperioAnimal.UI
{
    /// <summary>Lo que el panel necesita saber de una pieza.</summary>
    public struct BuildItem
    {
        public string Id;
        public string Name;
        public int Category;
        public Texture2D Icon;
        public bool Unavailable;
        /// <summary>Precio ya escrito; nulo si no se muestra.</summary>
        public string Price;
    }

    /// <summary>Panel de construcción. Solo dibuja y avisa: no sabe cómo funciona el juego.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BuildPanel : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string ActiveClass = "active";
        const float ToastSeconds = 2.6f;

        readonly Dictionary<string, Button> _cards = new Dictionary<string, Button>();
        readonly List<Button> _tabs = new List<Button>();
        IReadOnlyList<BuildItem> _items = Array.Empty<BuildItem>();
        VisualElement _sex, _drawer, _tabRow, _cardRow, _selection;
        Button _female, _male, _toggle, _undo, _redo, _move, _delete, _gate, _refill;
        Toggle _grid;
        Label _hint, _toast, _selectionName, _selectionInfo;
        string _activeItem;
        float _toastUntil;

        public bool IsOpen { get; private set; }
        public int Category { get; private set; }

        public event Action<bool> OpenChanged;
        public event Action<string> ItemClicked;
        /// <summary>Verdadero para hembra.</summary>
        public event Action<bool> SexClicked;
        public event Action CategoryChanged;
        public event Action<bool> GridChanged;
        public event Action UndoClicked, RedoClicked, MoveClicked, DeleteClicked, GateClicked, RefillClicked;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _drawer = root.Q("drawer");
            _tabRow = root.Q("tabs");
            _cardRow = root.Q("cards");
            _selection = root.Q("selection");
            _selectionName = root.Q<Label>("selection-name");
            _hint = root.Q<Label>("hint");
            _toast = root.Q<Label>("toast");
            _toggle = root.Q<Button>("build-toggle");
            _undo = root.Q<Button>("undo");
            _redo = root.Q<Button>("redo");
            _move = root.Q<Button>("move");
            _delete = root.Q<Button>("delete");
            _gate = root.Q<Button>("gate");
            _refill = root.Q<Button>("refill");
            _selectionInfo = root.Q<Label>("selection-info");
            _sex = root.Q("sex");
            _female = root.Q<Button>("sex-female");
            _female.clicked += () => SexClicked?.Invoke(true);
            _male = root.Q<Button>("sex-male");
            _male.clicked += () => SexClicked?.Invoke(false);
            _grid = root.Q<Toggle>("grid");

            _toggle.clicked += () => SetOpen(!IsOpen);
            _undo.clicked += () => UndoClicked?.Invoke();
            _redo.clicked += () => RedoClicked?.Invoke();
            _move.clicked += () => MoveClicked?.Invoke();
            _delete.clicked += () => DeleteClicked?.Invoke();
            _gate.clicked += () => GateClicked?.Invoke();
            _refill.clicked += () => RefillClicked?.Invoke();
            _grid.RegisterValueChangedCallback(change => GridChanged?.Invoke(change.newValue));
        }

        void Update()
        {
            if (_toastUntil > 0f && Time.unscaledTime > _toastUntil)
            {
                _toastUntil = 0f;
                _toast.AddToClassList(HiddenClass);
            }
        }

        public void SetCatalog(IReadOnlyList<string> categories, IReadOnlyList<BuildItem> items)
        {
            _items = items;
            _tabRow.Clear();
            _tabs.Clear();
            for (int i = 0; i < categories.Count; i++)
            {
                int index = i;
                var tab = new Button(() => ShowCategory(index)) { text = categories[i], name = $"tab-{i}", focusable = false };
                tab.AddToClassList("tab");
                _tabRow.Add(tab);
                _tabs.Add(tab);
            }
            ShowCategory(0);
        }

        public void SetOpen(bool open)
        {
            if (IsOpen == open)
                return;
            IsOpen = open;
            _drawer.EnableInClassList(HiddenClass, !open);
            _toggle.EnableInClassList(ActiveClass, open);
            OpenChanged?.Invoke(open);
        }

        public void ShowCategory(int category)
        {
            Category = category;
            for (int i = 0; i < _tabs.Count; i++)
                _tabs[i].EnableInClassList(ActiveClass, i == category);

            _cardRow.Clear();
            _cards.Clear();
            foreach (BuildItem item in _items)
            {
                if (item.Category != category)
                    continue;
                string id = item.Id;
                var card = new Button(() => ItemClicked?.Invoke(id)) { name = $"item-{id}", focusable = false };
                card.AddToClassList("card");
                card.SetEnabled(!item.Unavailable);
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("card-icon");
                icon.style.backgroundImage = item.Icon;
                var label = new Label(item.Name) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("card-name");
                card.Add(icon);
                card.Add(label);
                if (item.Price != null)
                {
                    var price = new Label(item.Price) { pickingMode = PickingMode.Ignore };
                    price.AddToClassList("card-price");
                    card.Add(price);
                }
                _cardRow.Add(card);
                _cards.Add(id, card);
            }
            SetActiveItem(_activeItem);
            CategoryChanged?.Invoke();
        }

        /// <summary>Muestra la elección de sexo en lugar de la cuadrícula, que no afecta a los animales.</summary>
        public void SetSex(bool visible, bool female)
        {
            _sex.EnableInClassList(HiddenClass, !visible);
            _grid.EnableInClassList(HiddenClass, visible);
            _female.EnableInClassList(ActiveClass, female);
            _male.EnableInClassList(ActiveClass, !female);
        }

        public void SetActiveItem(string id)
        {
            _activeItem = id;
            foreach (KeyValuePair<string, Button> card in _cards)
                card.Value.EnableInClassList(ActiveClass, card.Key == id);
        }

        public void SetHistory(bool canUndo, bool canRedo)
        {
            _undo.SetEnabled(canUndo);
            _redo.SetEnabled(canRedo);
        }

        public void SetGrid(bool value) => _grid.SetValueWithoutNotify(value);

        /// <param name="gateLabel">Texto del botón de la puerta, o nulo si no es una puerta.</param>
        public void SetSelection(string displayName, bool canMove, string gateLabel)
        {
            _selection.EnableInClassList(HiddenClass, displayName == null);
            _selectionName.text = displayName ?? string.Empty;
            _move.EnableInClassList(HiddenClass, !canMove);
            _gate.EnableInClassList(HiddenClass, gateLabel == null);
            _gate.text = gateLabel ?? string.Empty;
        }

        public void SetDeleteLabel(string text) => _delete.text = text;

        /// <param name="info">Contenido de un comedero o bebedero; nulo si no tiene.</param>
        public void SetSelectionInfo(string info, bool canRefill)
        {
            _selectionInfo.EnableInClassList(HiddenClass, info == null);
            _selectionInfo.text = info ?? string.Empty;
            _refill.EnableInClassList(HiddenClass, !canRefill);
        }

        /// <summary>Cambia el texto de una tarjeta y si se puede elegir.</summary>
        public void SetItemState(string id, string label, string price, bool available)
        {
            var items = new List<BuildItem>(_items);
            int index = items.FindIndex(i => i.Id == id);
            BuildItem item = items[index];
            if (item.Name == label && item.Price == price && item.Unavailable == !available)
                return;
            item.Name = label;
            item.Price = price;
            item.Unavailable = !available;
            items[index] = item;
            _items = items;
            if (item.Category == Category)
                ShowCategory(Category);
        }

        public void SetHint(string text, bool warning)
        {
            _hint.EnableInClassList(HiddenClass, string.IsNullOrEmpty(text));
            _hint.EnableInClassList("warning", warning);
            _hint.text = text;
        }

        public void ShowToast(string text)
        {
            _toast.text = text;
            _toast.RemoveFromClassList(HiddenClass);
            _toastUntil = Time.unscaledTime + ToastSeconds;
        }
    }
}
