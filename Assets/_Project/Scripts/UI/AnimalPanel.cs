using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ImperioAnimal.UI
{
    public struct HerdRow
    {
        public int Id;
        public string Name;
        public string Status;
        public bool Alert;
    }

    public struct NeedBar
    {
        public string Label;
        public string Value;
        /// <summary>De 0 a 1.</summary>
        public float Level;
        /// <summary>La leche no es una necesidad: tener poca no es malo.</summary>
        public bool Neutral;
    }

    public struct AnimalCard
    {
        public string Name;
        public string Description;
        public string Activity;
        public NeedBar[] Bars;
        public string MilkLabel;
        public bool CanMilk;
        public string SellLabel;
    }

    /// <summary>Reloj, lista del rebaño y ficha del animal seleccionado.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class AnimalPanel : MonoBehaviour
    {
        const string HiddenClass = "hidden";
        const string ActiveClass = "active";

        readonly List<Button> _speeds = new List<Button>();
        readonly Dictionary<int, (Button row, Label name, Label status)> _rows = new Dictionary<int, (Button, Label, Label)>();
        readonly List<(VisualElement root, Label label, Label value, VisualElement fill)> _bars = new List<(VisualElement, Label, Label, VisualElement)>();
        VisualElement _herd, _card, _barList;
        Button _milk, _milkAll, _sell;
        Label _clock, _name, _description, _activity;

        /// <summary>Índice del botón: 0 pausa, 1 normal, 2 rápido.</summary>
        public event Action<int> SpeedClicked;
        public event Action<int> RowClicked;
        public event Action FocusClicked, MoveClicked, MilkClicked, MilkAllClicked, SellClicked;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _clock = root.Q<Label>("clock");
            _herd = root.Q("herd");
            _card = root.Q("animal");
            _barList = root.Q("bars");
            _name = root.Q<Label>("animal-name");
            _description = root.Q<Label>("animal-description");
            _activity = root.Q<Label>("animal-activity");
            _speeds.Clear();
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                Button button = root.Q<Button>($"speed-{i}");
                button.clicked += () => SpeedClicked?.Invoke(index);
                _speeds.Add(button);
            }
            root.Q<Button>("animal-focus").clicked += () => FocusClicked?.Invoke();
            _milk = root.Q<Button>("animal-milk");
            _milk.clicked += () => MilkClicked?.Invoke();
            _milkAll = root.Q<Button>("milk-all");
            _milkAll.clicked += () => MilkAllClicked?.Invoke();
            _sell = root.Q<Button>("animal-sell");
            _sell.clicked += () => SellClicked?.Invoke();
            root.Q<Button>("animal-move").clicked += () => MoveClicked?.Invoke();
        }

        public void SetClock(string text) => _clock.text = text;

        public void SetSpeed(int active)
        {
            for (int i = 0; i < _speeds.Count; i++)
                _speeds[i].EnableInClassList(ActiveClass, i == active);
        }

        public void SetHerd(IReadOnlyList<HerdRow> rows, int selected)
        {
            _herd.EnableInClassList(HiddenClass, rows.Count == 0);
            var stale = new List<int>(_rows.Keys);
            foreach (HerdRow row in rows)
            {
                stale.Remove(row.Id);
                if (!_rows.TryGetValue(row.Id, out (Button row, Label name, Label status) item))
                    _rows[row.Id] = item = CreateRow(row.Id);
                item.name.text = row.Name;
                item.status.text = row.Status;
                item.row.EnableInClassList("alert", row.Alert);
                item.row.EnableInClassList(ActiveClass, row.Id == selected);
            }
            foreach (int id in stale)
            {
                _rows[id].row.RemoveFromHierarchy();
                _rows.Remove(id);
            }
        }

        /// <param name="label">Nulo para ocultar el botón.</param>
        public void SetMilkAll(string label, bool enabled)
        {
            _milkAll.EnableInClassList(HiddenClass, label == null);
            _milkAll.text = label ?? string.Empty;
            _milkAll.SetEnabled(enabled);
        }

        public void SetAnimal(AnimalCard? card)
        {
            _card.EnableInClassList(HiddenClass, card == null);
            if (card == null)
                return;
            AnimalCard data = card.Value;
            _name.text = data.Name;
            _description.text = data.Description;
            _activity.text = data.Activity;
            _milk.text = data.MilkLabel;
            _milk.SetEnabled(data.CanMilk);
            _sell.text = data.SellLabel;
            while (_bars.Count < data.Bars.Length)
                _bars.Add(CreateBar());
            for (int i = 0; i < _bars.Count; i++)
            {
                bool used = i < data.Bars.Length;
                _bars[i].root.EnableInClassList(HiddenClass, !used);
                if (!used)
                    continue;
                NeedBar bar = data.Bars[i];
                _bars[i].label.text = bar.Label;
                _bars[i].value.text = bar.Value;
                _bars[i].fill.style.width = Length.Percent(Mathf.Clamp01(bar.Level) * 100f);
                _bars[i].fill.EnableInClassList("neutral", bar.Neutral);
                _bars[i].fill.EnableInClassList("low", !bar.Neutral && bar.Level < 0.4f && bar.Level >= 0.15f);
                _bars[i].fill.EnableInClassList("critical", !bar.Neutral && bar.Level < 0.15f);
            }
        }

        (Button, Label, Label) CreateRow(int id)
        {
            var row = new Button(() => RowClicked?.Invoke(id)) { name = $"herd-{id}", focusable = false };
            row.AddToClassList("herd-row");
            var title = new Label { pickingMode = PickingMode.Ignore };
            title.AddToClassList("herd-name");
            var status = new Label { pickingMode = PickingMode.Ignore };
            status.AddToClassList("herd-status");
            row.Add(title);
            row.Add(status);
            _herd.Add(row);
            return (row, title, status);
        }

        (VisualElement, Label, Label, VisualElement) CreateBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("bar");
            var texts = new VisualElement();
            texts.AddToClassList("bar-texts");
            var label = new Label();
            label.AddToClassList("bar-label");
            var value = new Label();
            value.AddToClassList("bar-value");
            texts.Add(label);
            texts.Add(value);
            var track = new VisualElement();
            track.AddToClassList("bar-track");
            var fill = new VisualElement();
            fill.AddToClassList("bar-fill");
            track.Add(fill);
            bar.Add(texts);
            bar.Add(track);
            _barList.Add(bar);
            return (bar, label, value, fill);
        }
    }
}
