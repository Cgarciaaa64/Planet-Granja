using System;
using System.Linq;
using ImperioAnimal.Construction;
using ImperioAnimal.UI;

namespace ImperioAnimal.Game
{
    /// <summary>Conecta el panel de construcción con la herramienta.</summary>
    sealed class ConstructionHud : IDisposable
    {
        static readonly string[] Categories = { "Edificios", "Equipamiento", "Vallas", "Caminos" };

        readonly ConstructionTool _tool;
        readonly BuildPanel _panel;
        string _lastHint;

        public ConstructionHud(ConstructionTool tool, BuildPanel panel)
        {
            _tool = tool;
            _panel = panel;
            BuildableCatalog catalog = tool.Session.State.Catalog;
            panel.SetCatalog(Categories, catalog.items.Select(i => new BuildItem { Id = i.id, Name = i.displayName, Category = (int)i.category, Icon = i.icon }).ToArray());

            panel.OpenChanged += OnOpenChanged;
            panel.ItemClicked += OnItemClicked;
            panel.GridChanged += tool.SetGrid;
            panel.UndoClicked += tool.Undo;
            panel.RedoClicked += tool.Redo;
            panel.MoveClicked += tool.BeginMove;
            panel.DeleteClicked += tool.DeleteSelected;
            panel.GateClicked += tool.ToggleSelectedGate;
            tool.Changed += Refresh;
            tool.Rejected += OnRejected;
            Refresh();
        }

        public void Dispose()
        {
            _panel.OpenChanged -= OnOpenChanged;
            _panel.ItemClicked -= OnItemClicked;
            _panel.GridChanged -= _tool.SetGrid;
            _panel.UndoClicked -= _tool.Undo;
            _panel.RedoClicked -= _tool.Redo;
            _panel.MoveClicked -= _tool.BeginMove;
            _panel.DeleteClicked -= _tool.DeleteSelected;
            _panel.GateClicked -= _tool.ToggleSelectedGate;
            _tool.Changed -= Refresh;
            _tool.Rejected -= OnRejected;
        }

        /// <summary>El texto de ayuda depende del cursor, así que se revisa en cada fotograma.</summary>
        public void Tick()
        {
            bool warning = _tool.Issue != PlacementIssue.None;
            string hint = warning ? Describe(_tool.Issue) : HintFor(_tool);
            if (hint == _lastHint)
                return;
            _lastHint = hint;
            _panel.SetHint(hint, warning);
        }

        void OnOpenChanged(bool open)
        {
            if (!open)
                _tool.SelectItem(null);
        }

        void OnItemClicked(string id)
        {
            BuildableDefinition item = _tool.Session.State.Catalog.Get(id);
            _tool.SelectItem(_tool.Mode == ToolMode.Place && _tool.ActiveItem == item ? null : item);
        }

        void OnRejected(PlacementIssue issue) => _panel.ShowToast(Describe(issue));

        void Refresh()
        {
            _panel.SetActiveItem(_tool.Mode == ToolMode.Place ? _tool.ActiveItem.id : null);
            _panel.SetGrid(_tool.GridEnabled);
            _panel.SetHistory(_tool.Session.CanUndo, _tool.Session.CanRedo);

            if (_tool.Session.State.TryGet(_tool.SelectedId, out PlacedRecord selected))
            {
                BuildableDefinition definition = _tool.Session.State.Catalog.Get(selected.definition);
                string gate = definition.kind != BuildableKind.Gate ? null : selected.open ? "Cerrar puerta" : "Abrir puerta";
                _panel.SetSelection(definition.displayName, _tool.CanMoveSelected, gate);
            }
            else
            {
                _panel.SetSelection(null, false, null);
            }
        }

        static string HintFor(ConstructionTool tool)
        {
            if (tool.Mode == ToolMode.Select)
                return null;
            if (tool.Mode == ToolMode.Move)
                return "Clic: dejar aquí  ·  R: girar  ·  Clic derecho: cancelar";
            return tool.ActiveItem.kind switch
            {
                BuildableKind.Object => "Clic: colocar  ·  R / Mayús+R: girar  ·  Clic derecho: terminar",
                BuildableKind.Gate => tool.IsDrawingLine
                    ? "Mueve el ratón para orientar la puerta  ·  Clic: colocar  ·  Clic derecho: cancelar"
                    : "Clic en un poste o esquina para empezar la puerta  ·  Clic derecho: soltar la pieza",
                _ => tool.IsDrawingLine ? "Clic: siguiente punto  ·  Clic derecho: terminar la línea" : "Clic: empezar la línea  ·  Clic derecho: soltar la pieza",
            };
        }

        static string Describe(PlacementIssue issue) => issue switch
        {
            PlacementIssue.OutsideArea => "Fuera de tu terreno",
            PlacementIssue.Water => "No se puede construir en el agua",
            PlacementIssue.TooSteep => "El terreno tiene demasiada pendiente",
            PlacementIssue.Overlap => "Ese sitio ya está ocupado",
            PlacementIssue.TooShort => "Demasiado corto",
            PlacementIssue.TooLong => "Demasiado largo: máximo 150 m por línea",
            PlacementIssue.NeedsFence => "Coloca la puerta sobre una valla",
            _ => string.Empty,
        };
    }
}
