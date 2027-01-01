using System.Collections.Generic;
using ImperioAnimal.Construction;
using ImperioAnimal.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImperioAnimal.Animals
{
    /// <summary>
    /// Representa a los animales según su nivel: cuerpo animado cerca, y figuras fijas dibujadas en bloque,
    /// sin objeto propio, a lo lejos. También muestra lo que queda en comederos y bebederos.
    /// </summary>
    public sealed class HerdView : MonoBehaviour
    {
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        const int BatchSize = 256;
        const float ScreenPickRadius = 22f;

        sealed class FarBatch
        {
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            public readonly List<float> Seeds = new List<float>();
        }

        [SerializeField] Material markerMaterial;

        readonly Dictionary<int, AnimalView> _views = new Dictionary<int, AnimalView>();
        readonly Dictionary<(Mesh, Material), FarBatch> _far = new Dictionary<(Mesh, Material), FarBatch>();
        readonly Matrix4x4[] _matrices = new Matrix4x4[BatchSize];
        readonly float[] _seeds = new float[BatchSize];
        AnimalSimulation _simulation;
        ConstructionView _construction;
        IWorldGround _ground;
        MaterialPropertyBlock _block;
        Mesh _marker;

        /// <summary>Cuerpos animados que hay ahora en la escena.</summary>
        public int VisibleBodies => _views.Count;

        public void Configure(Material marker) => markerMaterial = marker;

        public void Initialize(AnimalSimulation simulation, IWorldGround ground, ConstructionView construction)
        {
            _simulation = simulation;
            _ground = ground;
            _construction = construction;
            _block = new MaterialPropertyBlock();
            _marker = CreateMarker();
            _simulation.Removed += OnRemoved;
        }

        void OnDestroy()
        {
            if (_simulation != null)
                _simulation.Removed -= OnRemoved;
            Destroy(_marker);
        }

        public bool TryGetView(int id, out AnimalView view) => _views.TryGetValue(id, out view);

        public void Refresh(float deltaTime)
        {
            foreach (FarBatch batch in _far.Values)
            {
                batch.Matrices.Clear();
                batch.Seeds.Clear();
            }
            foreach (Animal animal in _simulation.Animals)
            {
                if (animal.Level == DetailLevel.Far)
                {
                    DropView(animal.id);
                    AddFar(animal);
                    continue;
                }
                if (!_views.TryGetValue(animal.id, out AnimalView view))
                {
                    view = Instantiate(_simulation.DefinitionOf(animal).prefab, transform).AddComponent<AnimalView>();
                    view.Bind(animal, _ground);
                    _views.Add(animal.id, view);
                }
                view.Refresh(deltaTime);
            }
            DrawFar();
            DrawMarker();
            foreach (Facility facility in _simulation.Facilities.All)
            {
                if (facility.Capacity > 0f && _construction.TryGetView(facility.Id, out PlacedView piece) && piece.TryGetComponent(out FillLevel level))
                    level.SetLevel(_simulation.Facilities.AmountIn(facility.Id) / facility.Capacity);
            }
        }

        /// <summary>Animal bajo el cursor. De lejos basta con acertar cerca: apenas ocupa unos píxeles.</summary>
        public bool TryPick(Camera camera, Vector2 pointer, out int id)
        {
            id = 0;
            Ray ray = camera.ScreenPointToRay(pointer);
            bool blocked = Physics.Raycast(ray, out RaycastHit hit, 3000f);
            if (blocked)
            {
                AnimalView view = hit.collider.GetComponentInParent<AnimalView>();
                if (view != null)
                {
                    id = view.Animal.id;
                    return true;
                }
            }
            float best = ScreenPickRadius;
            foreach (Animal animal in _simulation.Animals)
            {
                Vector3 center = PositionOf(animal) + Vector3.up;
                Vector3 screen = camera.WorldToScreenPoint(center);
                float distance = Vector2.Distance(screen, pointer);
                // No vale si hay un edificio delante.
                if (screen.z <= 0f || distance >= best || (blocked && hit.distance < screen.z - 4f))
                    continue;
                best = distance;
                id = animal.id;
            }
            return id != 0;
        }

        Vector3 PositionOf(Animal animal) => _views.TryGetValue(animal.id, out AnimalView view)
            ? view.transform.position
            : new Vector3(animal.position.x, _ground.GetHeight(animal.position.x, animal.position.y), animal.position.y);

        void AddFar(Animal animal)
        {
            SpeciesDefinition species = _simulation.DefinitionOf(animal);
            Mesh mesh = animal.Activity == Activity.Lying ? species.farLying
                : animal.Activity == Activity.Standing || animal.Activity == Activity.Walking ? species.farStanding : species.farGrazing;
            if (!_far.TryGetValue((mesh, species.material), out FarBatch batch))
                _far[(mesh, species.material)] = batch = new FarBatch();
            batch.Matrices.Add(Matrix4x4.TRS(PositionOf(animal), Quaternion.Euler(0f, animal.heading, 0f), Vector3.one));
            batch.Seeds.Add(animal.coatSeed);
        }

        void DrawFar()
        {
            foreach (KeyValuePair<(Mesh mesh, Material material), FarBatch> pair in _far)
            {
                List<Matrix4x4> matrices = pair.Value.Matrices;
                for (int start = 0; start < matrices.Count; start += BatchSize)
                {
                    int count = Mathf.Min(BatchSize, matrices.Count - start);
                    matrices.CopyTo(start, _matrices, 0, count);
                    pair.Value.Seeds.CopyTo(start, _seeds, 0, count);
                    _block.Clear();
                    _block.SetFloatArray(SeedId, _seeds);
                    var parameters = new RenderParams(pair.Key.material)
                    {
                        matProps = _block,
                        shadowCastingMode = ShadowCastingMode.On,
                        receiveShadows = true,
                        worldBounds = new Bounds(Vector3.zero, Vector3.one * 4000f),
                    };
                    Graphics.RenderMeshInstanced(parameters, pair.Key.mesh, 0, _matrices, count);
                }
            }
        }

        void DrawMarker()
        {
            if (!_simulation.TryGet(_simulation.FocusedId, out Animal selected))
                return;
            float height = 2.15f + 0.08f * Mathf.Sin(Time.unscaledTime * 3f);
            Graphics.RenderMesh(new RenderParams(markerMaterial), _marker, 0,
                Matrix4x4.TRS(PositionOf(selected) + Vector3.up * height, Quaternion.Euler(0f, Time.unscaledTime * 60f, 0f), Vector3.one));
        }

        void DropView(int id)
        {
            if (_views.Remove(id, out AnimalView view))
                Destroy(view.gameObject);
        }

        void OnRemoved(Animal animal) => DropView(animal.id);

        /// <summary>Rombo que flota sobre el animal seleccionado.</summary>
        static Mesh CreateMarker()
        {
            var points = new[] { new Vector3(0f, 0.2f, 0f), new Vector3(0f, -0.26f, 0f), new Vector3(0.13f, 0f, 0f), new Vector3(0f, 0f, 0.13f), new Vector3(-0.13f, 0f, 0f), new Vector3(0f, 0f, -0.13f) };
            var vertices = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = points[2 + i], b = points[2 + (i + 1) % 4];
                vertices.AddRange(new[] { points[0], b, a, points[1], a, b });
            }
            var triangles = new int[vertices.Count];
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = i;
            var mesh = new Mesh { name = "Marcador" };
            mesh.SetVertices(vertices);
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
