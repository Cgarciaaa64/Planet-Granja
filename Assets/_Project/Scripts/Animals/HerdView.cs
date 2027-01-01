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
        static readonly int ProductId = Shader.PropertyToID("_Product");
        static readonly int YouthId = Shader.PropertyToID("_Youth");
        const int BatchSize = 256;
        const float ScreenPickRadius = 22f;

        sealed class FarBatch
        {
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            public readonly List<float> Seeds = new List<float>();
            public readonly List<float> Products = new List<float>();
            public readonly List<float> Youths = new List<float>();
        }

        [SerializeField] Material markerMaterial;
        [SerializeField] Material heartMaterial;

        readonly Dictionary<int, AnimalView> _views = new Dictionary<int, AnimalView>();
        readonly Dictionary<(Mesh, Material), FarBatch> _far = new Dictionary<(Mesh, Material), FarBatch>();
        readonly Matrix4x4[] _matrices = new Matrix4x4[BatchSize];
        readonly float[] _seeds = new float[BatchSize];
        readonly float[] _products = new float[BatchSize];
        readonly float[] _youths = new float[BatchSize];
        AnimalSimulation _simulation;
        ConstructionView _construction;
        IWorldGround _ground;
        MaterialPropertyBlock _block;
        Mesh _marker, _heart;
        Camera _camera;

        /// <summary>Cuerpos animados que hay ahora en la escena.</summary>
        public int VisibleBodies => _views.Count;

        public void Configure(Material marker, Material heart)
        {
            markerMaterial = marker;
            heartMaterial = heart;
        }

        public void Initialize(AnimalSimulation simulation, IWorldGround ground, ConstructionView construction, Camera sceneCamera)
        {
            _camera = sceneCamera;
            _simulation = simulation;
            _ground = ground;
            _construction = construction;
            _block = new MaterialPropertyBlock();
            _marker = CreateMarker();
            _heart = CreateHeart();
            _simulation.Removed += OnRemoved;
        }

        void OnDestroy()
        {
            if (_simulation != null)
                _simulation.Removed -= OnRemoved;
            Destroy(_marker);
            Destroy(_heart);
        }

        public bool TryGetView(int id, out AnimalView view) => _views.TryGetValue(id, out view);

        public void Refresh(float deltaTime)
        {
            foreach (FarBatch batch in _far.Values)
            {
                batch.Matrices.Clear();
                batch.Seeds.Clear();
                batch.Products.Clear();
                batch.Youths.Clear();
            }
            foreach (Animal animal in _simulation.Animals)
            {
                if (animal.Level == DetailLevel.Far)
                {
                    DropView(animal.id);
                    AddFar(animal);
                    continue;
                }
                GameObject prefab = animal.Model.prefab;
                if (_views.TryGetValue(animal.id, out AnimalView view) && view.Prefab != prefab)
                {
                    DropView(animal.id); // La cría ha crecido.
                    view = null;
                }
                if (view == null)
                {
                    view = Instantiate(prefab, transform).AddComponent<AnimalView>();
                    view.Bind(animal, prefab, _ground);
                    _views.Add(animal.id, view);
                }
                view.Refresh(deltaTime);
            }
            DrawFar();
            DrawMarker();
            DrawHearts();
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
                Vector3 center = PositionOf(animal) + Vector3.up * (_simulation.DefinitionOf(animal).muzzleHeight * 0.8f);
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
            SpeciesDefinition.Model model = animal.Model;
            Material material = model.material;
            Mesh mesh = animal.Activity switch
            {
                Activity.Lying => model.farLying,
                Activity.Grazing or Activity.Eating or Activity.Drinking => model.farGrazing,
                _ => model.farStanding,
            };
            if (!_far.TryGetValue((mesh, material), out FarBatch batch))
                _far[(mesh, material)] = batch = new FarBatch();
            batch.Matrices.Add(Matrix4x4.TRS(PositionOf(animal), Quaternion.Euler(0f, animal.heading, 0f), Vector3.one * animal.Scale));
            batch.Seeds.Add(animal.coatSeed);
            batch.Products.Add(animal.ProductLevel);
            batch.Youths.Add(1f - animal.Growth);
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
                    pair.Value.Products.CopyTo(start, _products, 0, count);
                    _block.SetFloatArray(SeedId, _seeds);
                    pair.Value.Youths.CopyTo(start, _youths, 0, count);
                    _block.SetFloatArray(ProductId, _products);
                    _block.SetFloatArray(YouthId, _youths);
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
            float height = _simulation.DefinitionOf(selected).muzzleHeight * selected.Scale + 0.95f + 0.08f * Mathf.Sin(Time.unscaledTime * 3f);
            Graphics.RenderMesh(new RenderParams(markerMaterial), _marker, 0,
                Matrix4x4.TRS(PositionOf(selected) + Vector3.up * height, Quaternion.Euler(0f, Time.unscaledTime * 60f, 0f), Vector3.one));
        }

        /// <summary>Corazones que suben entre los dos mientras se cortejan.</summary>
        void DrawHearts()
        {
            var parameters = new RenderParams(heartMaterial);
            foreach (Animal animal in _simulation.Animals)
            {
                if (animal.Activity != Activity.Courting || !animal.female || animal.Level == DetailLevel.Far)
                    continue;
                SpeciesDefinition species = _simulation.DefinitionOf(animal);
                float radians = animal.heading * Mathf.Deg2Rad, size = Mathf.Lerp(0.07f, 0.2f, species.bodyRadius / 1.3f);
                Vector3 middle = PositionOf(animal) + new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians)) * species.noseReach + Vector3.up * (species.muzzleHeight * 1.05f);
                for (int i = 0; i < 3; i++)
                {
                    float t = Mathf.Repeat(Time.time * 0.45f + i / 3f, 1f), sway = Mathf.Sin(Time.time * 2f + i * 2.1f) * size * 0.9f;
                    Vector3 position = middle + Vector3.up * (t * size * 6f) + _camera.transform.right * sway;
                    float grow = size * Mathf.Sin(Mathf.Sqrt(t) * Mathf.PI);
                    Graphics.RenderMesh(parameters, _heart, 0, Matrix4x4.TRS(position, _camera.transform.rotation, Vector3.one * grow));
                }
            }
        }

        static Mesh CreateHeart()
        {
            const int points = 28;
            var vertices = new List<Vector3> { new Vector3(0f, 0f, -0.22f) };
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points, s = Mathf.Sin(a);
                vertices.Add(new Vector3(16f * s * s * s, 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a), 0f) / 16f);
            }
            var triangles = new List<int>();
            for (int i = 0; i < points; i++)
                triangles.AddRange(new[] { 0, 1 + i, 1 + (i + 1) % points });
            var mesh = new Mesh { name = "Corazón" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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
