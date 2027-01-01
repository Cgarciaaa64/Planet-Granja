using System;
using ImperioAnimal.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ImperioAnimal.Animals
{
    /// <summary>Colocar, mover y seleccionar animales con el ratón.</summary>
    public sealed class AnimalTool : MonoBehaviour
    {
        const float MaxRayDistance = 3000f;
        const float ClickSlop = 6f;

        [SerializeField] InputActionAsset inputActions;
        [SerializeField] Material validMaterial;
        [SerializeField] Material invalidMaterial;

        AnimalSimulation _simulation;
        HerdView _view;
        IWorldGround _ground;
        Camera _camera;
        InputAction _primary, _cancel, _point, _move;
        GameObject _ghost;
        Vector2 _cancelPress;
        float _heading;
        int _movingId;

        /// <summary>Especie que se está colocando o moviendo; nula si no hay herramienta activa.</summary>
        public SpeciesDefinition ActiveSpecies { get; private set; }
        /// <summary>Sexo del próximo animal que se coloque.</summary>
        public bool PlaceFemale { get; private set; } = true;

        public bool IsActive => ActiveSpecies != null;
        public bool IsMoving => _movingId != 0;
        public int SelectedId => _simulation.FocusedId;
        public bool CanPlaceHere { get; private set; } = true;
        public bool InputBlocked { get; set; }
        public Func<Vector2, bool> IsPointerOverUI { get; set; }

        public event Action Changed;
        /// <summary>¿Se puede pagar otro animal de esta especie?</summary>
        public Func<SpeciesDefinition, bool> CanAcquire { get; set; } = _ => true;
        /// <summary>¿Seguir con la misma especie después de colocar uno? Evita compras por accidente.</summary>
        public Func<SpeciesDefinition, bool> KeepPlacing { get; set; } = _ => true;
        /// <summary>Se ha colocado un animal nuevo.</summary>
        public event Action<SpeciesDefinition> Acquired;
        public event Action NotEnoughMoney;
        /// <summary>El jugador ha intentado dejar un animal donde no cabe.</summary>
        public event Action Rejected;

        public void Configure(InputActionAsset actions, Material valid, Material invalid)
        {
            inputActions = actions;
            validMaterial = valid;
            invalidMaterial = invalid;
        }

        public void Initialize(AnimalSimulation simulation, HerdView view, IWorldGround ground, Camera sceneCamera)
        {
            _simulation = simulation;
            _view = view;
            _ground = ground;
            _camera = sceneCamera;
            InputActionMap map = inputActions.FindActionMap("Construction", true);
            _primary = map.FindAction("Primary", true);
            _cancel = map.FindAction("Cancel", true);
            _point = map.FindAction("Point", true);
            _move = map.FindAction("Move", true);
        }

        public void BeginPlacing(SpeciesDefinition species)
        {
            Stop();
            Select(0);
            if (species != null && _simulation.AvailableOf(species) > 0)
                Begin(species, PlaceFemale);
            Changed?.Invoke();
        }

        public void SetSex(bool female)
        {
            PlaceFemale = female;
            if (IsActive && !IsMoving)
            {
                SpeciesDefinition species = ActiveSpecies;
                Stop();
                Begin(species, female);
            }
            Changed?.Invoke();
        }

        public void BeginMovingSelected()
        {
            if (!_simulation.TryGet(SelectedId, out Animal animal))
                return;
            Stop();
            _movingId = animal.id;
            Begin(_simulation.DefinitionOf(animal), animal.female, animal.Growth);
            _ghost.transform.localScale = Vector3.one * animal.Scale;
            _heading = animal.heading;
            Changed?.Invoke();
        }

        public void Select(int id)
        {
            if (_simulation.FocusedId == id)
                return;
            _simulation.FocusedId = id;
            Changed?.Invoke();
        }

        /// <returns>Falso si no había nada que cancelar.</returns>
        public bool CancelStep()
        {
            if (IsActive)
                Stop();
            else if (SelectedId != 0)
                _simulation.FocusedId = 0;
            else
                return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Selecciona el animal que haya bajo el cursor.</summary>
        public bool TrySelectAt(Vector2 pointer)
        {
            bool found = _view.TryPick(_camera, pointer, out int id);
            Select(found ? id : 0);
            return found;
        }

        void Update()
        {
            if (_simulation == null || InputBlocked)
            {
                if (_ghost != null)
                    _ghost.SetActive(false);
                return;
            }
            Vector2 pointer = _point.ReadValue<Vector2>();
            if (!IsActive)
            {
                if (_move.WasPressedThisFrame())
                    BeginMovingSelected();
                return;
            }

            if (_cancel.WasPressedThisFrame())
                _cancelPress = pointer;
            if (_cancel.WasReleasedThisFrame() && Vector2.Distance(_cancelPress, pointer) < ClickSlop)
            {
                CancelStep();
                return;
            }

            Vector3 point = default;
            bool onWorld = !IsPointerOverUI(pointer) && _ground.TryRaycast(_camera.ScreenPointToRay(pointer), MaxRayDistance, out point);
            _ghost.SetActive(onWorld);
            if (!onWorld)
            {
                CanPlaceHere = true;
                return;
            }
            var position = new Vector2(point.x, point.z);
            CanPlaceHere = _simulation.CanStand(ActiveSpecies, position, _movingId);
            _ghost.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, _heading, 0f));
            Material material = CanPlaceHere ? validMaterial : invalidMaterial;
            foreach (Renderer part in _ghost.GetComponentsInChildren<Renderer>(true))
                part.sharedMaterial = material;
            if (_primary.WasPressedThisFrame())
                Place(position);
        }

        void Place(Vector2 position)
        {
            if (!CanPlaceHere)
            {
                Rejected?.Invoke();
                return;
            }
            SpeciesDefinition species = ActiveSpecies;
            if (IsMoving)
            {
                _simulation.TryMove(_movingId, position);
                Stop();
            }
            else
            {
                if (!CanAcquire(species))
                {
                    NotEnoughMoney?.Invoke();
                    return;
                }
                if (_simulation.TryAdd(species, position, _heading, out _, PlaceFemale))
                    Acquired?.Invoke(species);
                _heading = Mathf.Repeat(_heading + 105f, 360f);
                if (_simulation.AvailableOf(species) == 0 || !KeepPlacing(species))
                    Stop();
            }
            Changed?.Invoke();
        }

        void Begin(SpeciesDefinition species, bool female, float growth = 1f)
        {
            ActiveSpecies = species;
            _heading = 140f;
            _ghost = Instantiate(species.ModelFor(female, growth).prefab, transform);
            _ghost.name = "Vista previa";
            foreach (Collider part in _ghost.GetComponentsInChildren<Collider>())
                part.enabled = false;
            _ghost.GetComponent<AnimalRig>().Snap(default, null);
            _ghost.SetActive(false);
        }

        void Stop()
        {
            if (_ghost != null)
                Destroy(_ghost);
            _ghost = null;
            ActiveSpecies = null;
            _movingId = 0;
            CanPlaceHere = true;
        }
    }
}
