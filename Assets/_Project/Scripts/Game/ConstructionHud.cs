using System;
using System.Linq;
using System.Collections.Generic;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using ImperioAnimal.Economy;
using ImperioAnimal.UI;

namespace ImperioAnimal.Game
{
    /// <summary>Conecta el panel de construcción con la herramienta.</summary>
    sealed class ConstructionHud : IDisposable
    {
        static readonly string[] Categories = { "Edificios", "Equipamiento", "Vallas", "Caminos", "Animales" };
        const int AnimalCategory = 4;

        readonly ConstructionTool _tool;
        readonly BuildPanel _panel;
        readonly AnimalSimulation _animals;
        readonly FarmBusiness _business;
        readonly AnimalTool _animalTool;
        string _lastHint;

        public ConstructionHud(ConstructionTool tool, BuildPanel panel, AnimalSimulation animals, AnimalTool animalTool, FarmBusiness business)
        {
            _animals = animals;
            _business = business;
            _animalTool = animalTool;
            _tool = tool;
            _panel = panel;
            BuildableCatalog catalog = tool.Session.State.Catalog;
            IEnumerable<BuildItem> pieces = catalog.items.Select(i => new BuildItem { Id = i.id, Name = i.displayName, Category = (int)i.category, Icon = i.icon, Price = PriceOf(i) });
            IEnumerable<BuildItem> species = animals.Species.Select(s => new BuildItem { Id = s.id, Name = s.displayName, Category = AnimalCategory, Icon = s.icon });
            panel.SetCatalog(Categories, pieces.Concat(species).ToArray());

            panel.OpenChanged += OnOpenChanged;
            panel.ItemClicked += OnItemClicked;
            panel.SexClicked += animalTool.SetSex;
            panel.CategoryChanged += RefreshSex;
            panel.GridChanged += tool.SetGrid;
            panel.UndoClicked += tool.Undo;
            panel.RedoClicked += tool.Redo;
            panel.MoveClicked += tool.BeginMove;
            panel.DeleteClicked += tool.DeleteSelected;
            panel.GateClicked += tool.ToggleSelectedGate;
            panel.RefillClicked += OnRefillClicked;
            animalTool.Changed += Refresh;
            animals.Added += OnHerdChanged;
            animals.Removed += OnHerdChanged;
            animalTool.Acquired += OnAnimalAcquired;
            animalTool.NotEnoughMoney += OnNotEnoughMoney;
            tool.Changed += Refresh;
            tool.Rejected += OnRejected;
            OnHerdChanged(null);
            Refresh();
        }

        public void Dispose()
        {
            _panel.OpenChanged -= OnOpenChanged;
            _panel.ItemClicked -= OnItemClicked;
            _panel.SexClicked -= _animalTool.SetSex;
            _panel.CategoryChanged -= RefreshSex;
            _panel.GridChanged -= _tool.SetGrid;
            _panel.UndoClicked -= _tool.Undo;
            _panel.RedoClicked -= _tool.Redo;
            _panel.MoveClicked -= _tool.BeginMove;
            _panel.DeleteClicked -= _tool.DeleteSelected;
            _panel.GateClicked -= _tool.ToggleSelectedGate;
            _panel.RefillClicked -= OnRefillClicked;
            _animalTool.Changed -= Refresh;
            _animals.Added -= OnHerdChanged;
            _animals.Removed -= OnHerdChanged;
            _animalTool.Acquired -= OnAnimalAcquired;
            _animalTool.NotEnoughMoney -= OnNotEnoughMoney;
            _tool.Changed -= Refresh;
            _tool.Rejected -= OnRejected;
        }

        /// <summary>El texto de ayuda depende del cursor, así que se revisa en cada fotograma.</summary>
        public void Tick()
        {
            RefreshFacility();
            bool warning = _tool.Issue != PlacementIssue.None;
            string hint = warning ? Describe(_tool.Issue) : HintFor(_tool);
            if (_animalTool.IsActive)
            {
                warning = !_animalTool.CanPlaceHere;
                hint = warning ? "Aquí no puede estar" : _animalTool.IsMoving ? "Clic: dejar aquí  ·  Clic derecho: cancelar" : $"Clic: colocar  ·  {_animalTool.ActiveSpecies.LabelFor(_animalTool.PlaceFemale, true)}  ·  Clic derecho: terminar";
            }
            if (!warning && _tool.CurrentCost > 0)
                hint = $"{Money.Text(_tool.CurrentCost)}  ·  {hint}";
            if (hint == _lastHint)
                return;
            _lastHint = hint;
            _panel.SetHint(hint, warning);
        }

        void OnOpenChanged(bool open)
        {
            if (open)
                return;
            _tool.SelectItem(null);
            if (_animalTool.IsActive)
                _animalTool.CancelStep();
        }

        void OnItemClicked(string id)
        {
            SpeciesDefinition species = _animals.Species.FirstOrDefault(s => s.id == id);
            if (species != null)
            {
                bool wasActive = _animalTool.ActiveSpecies == species;
                _tool.SelectItem(null);
                _animalTool.BeginPlacing(wasActive ? null : species);
                return;
            }
            _animalTool.BeginPlacing(null);
            BuildableDefinition item = _tool.Session.State.Catalog.Get(id);
            _tool.SelectItem(_tool.Mode == ToolMode.Place && _tool.ActiveItem == item ? null : item);
        }

        static string PriceOf(BuildableDefinition item) =>
            item.cost <= 0f ? "Gratis" : Money.Text(Money.FromEuros(item.cost)) + (item.IsLinear && item.kind != BuildableKind.Gate ? $" / {item.sectionLength:F0} m" : string.Empty);

        void OnAnimalAcquired(SpeciesDefinition species)
        {
            _business.Acquire(species);
            OnHerdChanged(null);
        }

        void OnNotEnoughMoney() => _panel.ShowToast(Describe(PlacementIssue.NoMoney));

        void OnRefillClicked()
        {
            float kilos = _business.RefillFeeder(_tool.SelectedId);
            _animals.Facilities.TryGet(_tool.SelectedId, out Facility facility);
            string feed = _business.Find(facility.Content).displayName.ToLower();
            _panel.ShowToast(kilos >= 0.5f ? $"{kilos:F0} kg de {feed} al comedero" : $"No queda {feed}: cómpralo en Cuentas (C)");
        }

        /// <summary>Tras cargar una partida cambian los precios y la dotación.</summary>
        public void RefreshAnimals() => OnHerdChanged(null);

        void OnHerdChanged(Animal _)
        {
            foreach (SpeciesDefinition species in _animals.Species)
            {
                int left = _animals.AvailableOf(species);
                long price = _business.PriceOf(species);
                int gifts = Math.Max(0, species.starterCount - _business.GiftedAnimals);
                _panel.SetItemState(species.id, species.displayName, price == 0 ? $"Gratis (quedan {gifts})" : Money.Text(price), left > 0);
            }
        }

        /// <summary>El contenido de comederos y bebederos cambia solo, sin que intervenga el jugador.</summary>
        void RefreshFacility()
        {
            if (!_animals.Facilities.TryGet(_tool.SelectedId, out Facility facility) || facility.Capacity <= 0f)
            {
                _panel.SetSelectionInfo(null, false);
                return;
            }
            float amount = _animals.Facilities.AmountIn(facility.Id);
            bool feeder = facility.Kind == FacilityKind.Feeder;
            _panel.SetSelectionInfo(feeder ? $"{_business.Find(facility.Content).displayName}: {amount:F0} de {facility.Capacity:F0} kg" : $"Agua: {amount:F0} de {facility.Capacity:F0} L (se rellena sola)", feeder && amount < facility.Capacity - 0.5f);
        }

        void RefreshSex() => _panel.SetSex(_panel.Category == AnimalCategory, _animalTool.PlaceFemale);

        void OnRejected(PlacementIssue issue) => _panel.ShowToast(Describe(issue));

        void Refresh()
        {
            _panel.SetActiveItem(_tool.Mode == ToolMode.Place ? _tool.ActiveItem.id : _animalTool.IsActive && !_animalTool.IsMoving ? _animalTool.ActiveSpecies.id : null);
            _panel.SetGrid(_tool.GridEnabled);
            RefreshSex();
            _panel.SetHistory(_tool.Session.CanUndo, _tool.Session.CanRedo);

            if (_tool.Session.State.TryGet(_tool.SelectedId, out PlacedRecord selected))
            {
                BuildableDefinition definition = _tool.Session.State.Catalog.Get(selected.definition);
                string gate = definition.kind != BuildableKind.Gate ? null : selected.open ? "Cerrar puerta" : "Abrir puerta";
                _panel.SetSelection(definition.displayName, _tool.CanMoveSelected, gate);
                _panel.SetDeleteLabel($"Eliminar ({Money.Signed(_tool.Session.RefundFor(selected.id))})");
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
            PlacementIssue.NoMoney => "No tienes suficiente dinero",
            PlacementIssue.AnimalInTheWay => "Hay un animal en medio",
            PlacementIssue.NeedsFence => "Coloca la puerta sobre una valla",
            _ => string.Empty,
        };
    }
}
