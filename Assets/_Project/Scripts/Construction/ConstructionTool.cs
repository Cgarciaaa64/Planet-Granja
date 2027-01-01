using System;
using System.Collections.Generic;
using ImperioAnimal.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ImperioAnimal.Construction
{
    public enum ToolMode
    {
        Select,
        Place,
        Move,
    }

    /// <summary>Convierte ratón y teclado en órdenes para <see cref="ConstructionSession"/>.</summary>
    public sealed class ConstructionTool : MonoBehaviour
    {
        const float MaxRayDistance = 3000f;
        const float GridSize = 1f;
        const float GridAngle = 15f;
        const float FreeDegreesPerSecond = 90f;
        const float ClickSlop = 6f;

        [SerializeField] InputActionAsset inputActions;
        [SerializeField] Material validMaterial;
        [SerializeField] Material invalidMaterial;
        [SerializeField] Material highlightMaterial;

        readonly List<PlacedRecord> _plan = new List<PlacedRecord>();
        readonly List<MeshFilter> _highlighted = new List<MeshFilter>();
        InputActionMap _map;
        InputAction _primary, _cancel, _rotate, _reverse, _grid, _delete, _move, _undo, _redo, _point;
        Camera _camera;
        IWorldGround _ground;
        ConstructionView _view;
        PlacementPreview _preview;
        Vector3? _lineStart;
        Vector2 _cancelPress;
        float _yaw;
        int _highlightedId, _unblockedFrame = -1;
        bool _inputBlocked;

        public ConstructionSession Session { get; private set; }
        public ToolMode Mode { get; private set; }
        /// <summary>Pieza elegida para colocar o mover.</summary>
        public BuildableDefinition ActiveItem { get; private set; }
        public int SelectedId { get; private set; }
        public bool GridEnabled { get; private set; } = true;
        public bool IsDrawingLine => _lineStart.HasValue;
        /// <summary>Céntimos que costaría lo que se está mostrando.</summary>
        public long CurrentCost { get; private set; }
        /// <summary>Motivo por el que no se puede construir en el cursor.</summary>
        public PlacementIssue Issue { get; private set; }
        /// <summary>Al desbloquear se ignora el clic en curso: ya lo ha usado quien tenía el control.</summary>
        public bool InputBlocked
        {
            get => _inputBlocked;
            set
            {
                if (_inputBlocked && !value)
                    _unblockedFrame = Time.frameCount;
                _inputBlocked = value;
            }
        }
        public Func<Vector2, bool> IsPointerOverUI { get; set; }

        /// <summary>Consulta previa al seleccionar: devuelve verdadero si otro sistema se queda con el clic.</summary>
        public Func<Vector2, bool> SelectElsewhere { get; set; }

        /// <summary>Ha cambiado la herramienta, la selección, la cuadrícula o el historial.</summary>
        public event Action Changed;
        /// <summary>El jugador ha intentado construir donde no se puede.</summary>
        public event Action<PlacementIssue> Rejected;

        public void Configure(InputActionAsset actions, Material valid, Material invalid, Material highlight)
        {
            inputActions = actions;
            validMaterial = valid;
            invalidMaterial = invalid;
            highlightMaterial = highlight;
        }

        public void Initialize(ConstructionSession session, ConstructionView view, IWorldGround ground, Camera sceneCamera)
        {
            Session = session;
            _view = view;
            _ground = ground;
            _camera = sceneCamera;
            _preview = new PlacementPreview(ground, transform, validMaterial, invalidMaterial);
            Session.State.Changed += OnStateChanged;

            _map = inputActions.FindActionMap("Construction", true);
            _primary = _map.FindAction("Primary", true);
            _cancel = _map.FindAction("Cancel", true);
            _rotate = _map.FindAction("Rotate", true);
            _reverse = _map.FindAction("Reverse", true);
            _grid = _map.FindAction("ToggleGrid", true);
            _delete = _map.FindAction("Delete", true);
            _move = _map.FindAction("Move", true);
            _undo = _map.FindAction("Undo", true);
            _redo = _map.FindAction("Redo", true);
            _point = _map.FindAction("Point", true);
            _map.Enable();
        }

        void OnEnable() => _map?.Enable();
        void OnDisable() => _map?.Disable();

        void OnDestroy()
        {
            if (Session != null)
                Session.State.Changed -= OnStateChanged;
        }

        // ---- Órdenes, también para los botones de la interfaz ----

        public void SelectItem(BuildableDefinition item)
        {
            ResetTool();
            SelectedId = 0;
            ActiveItem = item;
            Mode = item == null ? ToolMode.Select : ToolMode.Place;
            Changed?.Invoke();
        }

        /// <summary>Deshace un paso de la herramienta: línea, pieza elegida y, por último, selección.</summary>
        /// <returns>Falso si no había nada que cancelar.</returns>
        public bool CancelStep()
        {
            if (_lineStart.HasValue)
                _lineStart = null;
            else if (Mode != ToolMode.Select)
                ResetTool();
            else if (SelectedId != 0)
                SelectedId = 0;
            else
                return false;
            Changed?.Invoke();
            return true;
        }

        public bool CanMoveSelected => Session.State.TryGet(SelectedId, out PlacedRecord record) && !Session.State.Catalog.Get(record.definition).IsLinear;

        public void BeginMove()
        {
            if (!CanMoveSelected)
                return;
            Session.State.TryGet(SelectedId, out PlacedRecord record);
            ResetTool();
            Mode = ToolMode.Move;
            ActiveItem = Session.State.Catalog.Get(record.definition);
            _yaw = record.yaw;
            Changed?.Invoke();
        }

        public void DeleteSelected()
        {
            if (SelectedId == 0)
                return;
            ResetTool();
            Session.Delete(SelectedId);
        }

        public void ToggleSelectedGate() => Session.ToggleGate(SelectedId);

        public void SetGrid(bool value)
        {
            GridEnabled = value;
            if (value)
                _yaw = Mathf.Round(_yaw / GridAngle) * GridAngle;
            Changed?.Invoke();
        }

        public void Undo()
        {
            _lineStart = null;
            if (Session.CanUndo && !Session.Undo())
                Rejected?.Invoke(PlacementIssue.NoMoney);
        }

        public void Redo()
        {
            _lineStart = null;
            if (Session.CanRedo && !Session.Redo())
                Rejected?.Invoke(PlacementIssue.NoMoney);
        }

        // ---- Bucle ----

        void Update()
        {
            if (Session == null)
                return;
            if (InputBlocked)
            {
                _preview.Hide();
                return;
            }

            ReadShortcuts();
            Vector2 pointer = _point.ReadValue<Vector2>();
            bool overUI = IsPointerOverUI != null && IsPointerOverUI(pointer);
            Ray ray = _camera.ScreenPointToRay(pointer);
            Vector3 point = default;
            bool onWorld = !overUI && _ground.TryRaycast(ray, MaxRayDistance, out point);
            bool click = _primary.WasPressedThisFrame() && !overUI && Time.frameCount != _unblockedFrame;

            int hoveredFence = 0;
            if (Mode == ToolMode.Select)
            {
                if (click)
                    Select(SelectElsewhere != null && SelectElsewhere(pointer) ? 0 : Pick(ray, point, onWorld));
            }
            else if (!onWorld)
            {
                _preview.Hide();
                Issue = PlacementIssue.None;
            }
            else if (ActiveItem.kind == BuildableKind.Gate)
            {
                hoveredFence = UpdateGate(ray, point, click);
            }
            else if (ActiveItem.IsLinear)
            {
                UpdateLine(ActiveItem.IsFenceLike ? AimAtFence(ray, point) : point, click);
            }
            else
            {
                UpdateObject(point, click);
            }
            Highlight(hoveredFence != 0 ? hoveredFence : SelectedId);
        }

        void ReadShortcuts()
        {
            if (_cancel.WasPressedThisFrame())
                _cancelPress = _point.ReadValue<Vector2>();
            // El botón derecho también arrastra el terreno: solo cancela si no se ha movido.
            if (_cancel.WasReleasedThisFrame() && Vector2.Distance(_cancelPress, _point.ReadValue<Vector2>()) < ClickSlop)
                CancelStep();

            if (_grid.WasPressedThisFrame())
                SetGrid(!GridEnabled);
            if (_undo.WasPressedThisFrame())
                Undo();
            if (_redo.WasPressedThisFrame())
                Redo();
            if (_delete.WasPressedThisFrame())
                DeleteSelected();
            if (_move.WasPressedThisFrame())
                BeginMove();

            float direction = _reverse.IsPressed() ? -1f : 1f;
            if (GridEnabled && _rotate.WasPressedThisFrame())
                _yaw += GridAngle * direction;
            else if (!GridEnabled && _rotate.IsPressed())
                _yaw += FreeDegreesPerSecond * direction * Time.unscaledDeltaTime;
        }

        void UpdateObject(Vector3 point, bool click)
        {
            Vector2 position = SnapToGrid(point);
            int moving = Mode == ToolMode.Move ? SelectedId : 0;
            PlacedRecord record = Session.PlanObject(ActiveItem, position, _yaw);
            _plan.Clear();
            _plan.Add(record);
            Issue = CheckMoney(Session.Rules.Check(record, moving), moving == 0);
            _preview.Show(ActiveItem, _plan, Issue == PlacementIssue.None);
            if (!click || !Accept())
                return;

            if (Mode == ToolMode.Move)
            {
                ResetTool();
                Session.MoveObject(moving, position, _yaw);
            }
            else
            {
                Session.PlaceObject(ActiveItem, position, _yaw, out _);
            }
        }

        void UpdateLine(Vector3 point, bool click)
        {
            Vector3 end = SnapLinePoint(point);
            bool drawing = _lineStart.HasValue;
            // Antes del primer clic se enseña un tramo de muestra.
            Vector3 start = drawing ? _lineStart.Value : end;
            if (!drawing)
                end = start + Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * ActiveItem.sectionLength;

            Session.PlanLine(ActiveItem, start, end, _plan);
            Issue = Session.CheckLine(_plan);
            if (!drawing && Issue == PlacementIssue.Overlap)
                Issue = PlacementIssue.None; // Empezar en un poste ya construido es lo normal.
            Issue = CheckMoney(Issue, drawing);
            _preview.Show(ActiveItem, _plan, Issue == PlacementIssue.None);
            if (!click)
                return;

            if (!drawing)
            {
                _lineStart = start;
                Changed?.Invoke();
            }
            else if (Accept())
            {
                bool closes = Session.State.TryFindJoint(ActiveItem, end, 0.05f, out _);
                Session.PlaceLine(ActiveItem, start, end);
                // La línea continúa desde aquí, salvo que se haya cerrado el recinto.
                _lineStart = closes ? null : (Vector3?)end;
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// Primer clic: poste o esquina de la que parte la puerta. Segundo clic: hacia dónde va.
        /// Al apuntar al centro de un tramo de valla también se puede sustituir directamente.
        /// </summary>
        int UpdateGate(Ray ray, Vector3 point, bool click)
        {
            Vector3 aim = AimAtFence(ray, point);
            _plan.Clear();
            if (_lineStart.HasValue)
            {
                Vector3 end = Session.AimGate(ActiveItem, _lineStart.Value, aim, GridEnabled ? GridAngle : 0f);
                _plan.Add(Session.PlanGate(ActiveItem, _lineStart.Value, end));
                Issue = CheckMoney(Session.CheckGate(_plan[0]), true);
                _preview.Show(ActiveItem, _plan, Issue == PlacementIssue.None);
                if (click && Accept())
                {
                    Vector3 start = _lineStart.Value;
                    _lineStart = null;
                    Session.PlaceGate(ActiveItem, start, end, out _);
                }
                return 0;
            }

            int hovered = Session.State.TryFindJoint(ActiveItem, aim, 1f, out _) ? 0 : Pick(ray, point, true);
            if (Session.CheckGate(hovered) == PlacementIssue.None)
            {
                Session.State.TryGet(hovered, out PlacedRecord fence);
                fence.definition = ActiveItem.id;
                _plan.Add(fence);
                Issue = CheckMoney(PlacementIssue.None, true);
                _preview.Show(ActiveItem, _plan, Issue == PlacementIssue.None);
                if (click && Accept())
                    Session.PlaceGate(ActiveItem, hovered, out _);
                return hovered;
            }

            Vector3 corner = SnapLinePoint(aim);
            _plan.Add(Session.PlanGate(ActiveItem, corner, corner + Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * ActiveItem.sectionLength));
            Issue = Session.CheckGate(_plan[0]);
            if (Issue == PlacementIssue.Overlap)
                Issue = PlacementIssue.None; // Aún no está orientada: solo importa dónde empieza.
            _preview.Show(ActiveItem, _plan, Issue == PlacementIssue.None);
            if (click)
            {
                _lineStart = corner;
                Changed?.Invoke();
            }
            return 0;
        }

        /// <summary>Al señalar una valla con la cámara inclinada, el suelo bajo el cursor queda detrás: vale el punto de la valla.</summary>
        Vector3 AimAtFence(Ray ray, Vector3 groundPoint)
        {
            if (!Physics.Raycast(ray, out RaycastHit hit, MaxRayDistance))
                return groundPoint;
            PlacedView view = hit.collider.GetComponentInParent<PlacedView>();
            bool isFence = view != null && Session.State.TryGet(view.Id, out PlacedRecord record) && Session.State.Catalog.Get(record.definition).IsFenceLike;
            return isFence ? hit.point : groundPoint;
        }

        PlacementIssue CheckMoney(PlacementIssue issue, bool charged)
        {
            CurrentCost = charged ? Session.CostOf(_plan) : 0;
            return issue == PlacementIssue.None && !Session.CanAfford(CurrentCost) ? PlacementIssue.NoMoney : issue;
        }

        bool Accept()
        {
            if (Issue == PlacementIssue.None)
                return true;
            Rejected?.Invoke(Issue);
            return false;
        }

        int Pick(Ray ray, Vector3 groundPoint, bool onWorld)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, MaxRayDistance))
            {
                PlacedView view = hit.collider.GetComponentInParent<PlacedView>();
                if (view != null)
                    return view.Id;
            }
            return onWorld && Session.State.TryFindPath(new Vector2(groundPoint.x, groundPoint.z), out PlacedRecord path) ? path.id : 0;
        }

        void Select(int id)
        {
            if (SelectedId == id)
                return;
            SelectedId = id;
            Changed?.Invoke();
        }

        void ResetTool()
        {
            _preview.Hide();
            _lineStart = null;
            Mode = ToolMode.Select;
            ActiveItem = null;
            Issue = PlacementIssue.None;
            CurrentCost = 0;
        }

        void OnStateChanged(ConstructionChange change)
        {
            if (SelectedId != 0 && !Session.State.TryGet(SelectedId, out _))
            {
                SelectedId = 0;
                if (Mode == ToolMode.Move)
                    ResetTool();
            }
            _highlightedId = 0;
            Changed?.Invoke();
        }

        Vector2 SnapToGrid(Vector3 point) => GridEnabled
            ? new Vector2(Mathf.Round(point.x / GridSize), Mathf.Round(point.z / GridSize)) * GridSize
            : new Vector2(point.x, point.z);

        Vector3 SnapLinePoint(Vector3 point)
        {
            // Un poste cercano manda sobre la cuadrícula: así los recintos cierran siempre.
            if (Session.State.TryFindJoint(ActiveItem, point, 1.2f, out Vector3 joint))
                return joint;
            Vector2 snapped = SnapToGrid(point);
            return new Vector3(snapped.x, _ground.GetHeight(snapped.x, snapped.y), snapped.y);
        }

        void Highlight(int id)
        {
            if (id != _highlightedId)
            {
                _highlightedId = id;
                _highlighted.Clear();
                if (id != 0 && _view.TryGetView(id, out PlacedView view))
                    view.GetComponentsInChildren(_highlighted);
            }
            if (Mode == ToolMode.Move)
                return;
            var parameters = new RenderParams(highlightMaterial);
            foreach (MeshFilter filter in _highlighted)
            {
                if (filter == null)
                    continue;
                for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
                    Graphics.RenderMesh(parameters, filter.sharedMesh, i, filter.transform.localToWorldMatrix);
            }
        }
    }
}
