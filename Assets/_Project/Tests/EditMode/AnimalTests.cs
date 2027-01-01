using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using ImperioAnimal.Game;
using NUnit.Framework;
using UnityEngine;

namespace ImperioAnimal.Tests.EditMode
{
    public sealed class AnimalTests
    {
        const float Hour = 60f;
        static readonly Rect Pen = new Rect(-15f, -15f, 30f, 30f);
        static readonly Vector3 Near = new Vector3(0f, 30f, 0f);
        static readonly Vector3 Middle = new Vector3(0f, 30f, 150f);
        static readonly Vector3 Away = new Vector3(0f, 30f, 2000f);

        readonly List<Object> _assets = new List<Object>();
        FlatGround _ground;
        ConstructionTests.FakeVegetation _vegetation;
        BuildableDefinition _fence, _gate, _feeder, _drinker, _shelter;
        SpeciesDefinition _cow;
        SimulationSettings _settings;
        ConstructionSession _construction;
        NavGrid _navigation;
        FacilityRegistry _facilities;
        AnimalSimulation _simulation;

        [SetUp]
        public void SetUp()
        {
            _fence = Piece("fence", BuildableKind.Fence, d => d.width = 0.2f);
            _gate = Piece("gate", BuildableKind.Gate, d => d.width = 0.2f);
            _feeder = Piece("feeder", BuildableKind.Object, d => { d.footprint = new Vector2(2.6f, 1.1f); d.facility = FacilityKind.Feeder; d.capacity = 40f; d.content = "hay"; });
            _drinker = Piece("drinker", BuildableKind.Object, d => { d.footprint = new Vector2(2.2f, 0.9f); d.facility = FacilityKind.Drinker; d.capacity = 200f; });
            _shelter = Piece("shelter", BuildableKind.Object, d =>
            {
                d.footprint = new Vector2(6f, 4f);
                d.facility = FacilityKind.Shelter;
                d.walls = new[] { new Rect(-2.95f, -1.95f, 5.9f, 0.3f), new Rect(-2.95f, -1.95f, 0.3f, 3.9f), new Rect(2.65f, -1.95f, 0.3f, 3.9f) };
            });
            var catalog = Asset<BuildableCatalog>();
            catalog.items = new[] { _fence, _gate, _feeder, _drinker, _shelter };
            _cow = Asset<SpeciesDefinition>();
            _cow.id = "cow";
            _cow.displayName = "Vaca";
            _cow.names = new[] { "Lola", "Paca", "Luna", "Perla" };
            _settings = Asset<SimulationSettings>();
            _ground = new FlatGround();
            _vegetation = new ConstructionTests.FakeVegetation();
            _construction = new ConstructionSession(catalog, _ground, _vegetation);
            BuildSimulation();
        }

        [TearDown]
        public void TearDown()
        {
            _assets.ForEach(Object.DestroyImmediate);
            _assets.Clear();
        }

        void BuildSimulation()
        {
            _navigation = new NavGrid(_ground, new FarmObstacles(_construction.State, _vegetation));
            _facilities = new FacilityRegistry(_construction.State);
            _simulation = new AnimalSimulation(new[] { _cow }, _ground, _navigation, _facilities, _settings, p => !_construction.State.IsGroundCovered(p));
        }

        T Asset<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _assets.Add(asset);
            return asset;
        }

        BuildableDefinition Piece(string id, BuildableKind kind, System.Action<BuildableDefinition> setup)
        {
            var piece = Asset<BuildableDefinition>();
            piece.id = piece.displayName = id;
            piece.kind = kind;
            setup(piece);
            return piece;
        }

        void BuildPen()
        {
            Vector3[] corners = { new Vector3(Pen.xMin, 0f, Pen.yMin), new Vector3(Pen.xMax, 0f, Pen.yMin), new Vector3(Pen.xMax, 0f, Pen.yMax), new Vector3(Pen.xMin, 0f, Pen.yMax) };
            for (int i = 0; i < 4; i++)
                Assert.That(_construction.PlaceLine(_fence, corners[i], corners[(i + 1) % 4]), Is.EqualTo(PlacementIssue.None));
        }

        int Place(BuildableDefinition piece, float x, float z, float yaw = 0f)
        {
            Assert.That(_construction.PlaceObject(piece, new Vector2(x, z), yaw, out int id), Is.EqualTo(PlacementIssue.None));
            return id;
        }

        Animal AddCow(float x, float z)
        {
            Assert.That(_simulation.TryAdd(_cow, new Vector2(x, z), 0f, out Animal cow), Is.True);
            return cow;
        }

        void Run(float hours, Vector3 viewer, float step, System.Action check = null)
        {
            int steps = Mathf.CeilToInt(hours * Hour / step);
            for (int i = 0; i < steps; i++)
            {
                _simulation.Tick(step, viewer);
                check?.Invoke();
            }
        }

        static void AssertSame(Vitals a, Vitals b, float tolerance)
        {
            Assert.That(a.food, Is.EqualTo(b.food).Within(tolerance));
            Assert.That(a.water, Is.EqualTo(b.water).Within(tolerance));
            Assert.That(a.energy, Is.EqualTo(b.energy).Within(tolerance));
            Assert.That(a.health, Is.EqualTo(b.health).Within(tolerance));
            Assert.That(a.milk, Is.EqualTo(b.milk).Within(tolerance * 20f));
        }

        // ---- Necesidades ----

        [Test]
        public void Vitals_OneLongStepEqualsManyShortOnes()
        {
            var random = new System.Random(3);
            float Next(float min, float max) => min + (float)random.NextDouble() * (max - min);
            for (int i = 0; i < 60; i++)
            {
                var start = new Vitals { food = Next(0f, 1f), water = Next(0f, 1f), energy = Next(0f, 1f), health = Next(0.05f, 1f), milk = Next(0f, 16f) };
                var rates = new VitalRates(Next(-0.2f, 0.3f), Next(-0.2f, 0.3f), Next(-0.2f, 0.3f));
                Vitals once = start, many = start;
                VitalsModel.Advance(ref once, _cow, rates, 24f);
                for (int k = 0; k < 24 * 60; k++)
                    VitalsModel.Advance(ref many, _cow, rates, 1f / 60f);
                AssertSame(once, many, 0.004f);
            }
        }

        [Test]
        public void Vitals_NeglectHurtsAndCareHeals()
        {
            var vitals = new Vitals { food = 0.2f, water = 0.2f, energy = 1f, health = 1f, milk = 2f };
            var idle = new VitalRates(-_cow.foodLoss, -_cow.waterLoss, -_cow.energyLoss);
            VitalsModel.Advance(ref vitals, _cow, idle, 30f);
            Assert.That(vitals.water, Is.Zero);
            Assert.That(vitals.health, Is.LessThan(0.5f));
            float milk = vitals.product;
            VitalsModel.Advance(ref vitals, _cow, idle, 100f);
            Assert.That(vitals.health, Is.EqualTo(VitalsModel.MinHealth));
            Assert.That(vitals.product, Is.EqualTo(milk), "Una vaca enferma no da leche");

            VitalsModel.Advance(ref vitals, _cow, new VitalRates(1f, 1f, 0f), 60f);
            Assert.That(vitals.health, Is.EqualTo(1f).Within(0.001f));
            Assert.That(vitals.product, Is.EqualTo(_cow.productCapacity), "La ubre se llena y se detiene");
        }

        // ---- Caminos ----

        [Test]
        public void Paths_GoThroughOpenGatesOnly()
        {
            BuildPen();
            var path = new List<Vector2>();
            var none = new List<Vector3>();
            Vector2 inside = Vector2.zero, outside = new Vector2(0f, 25f);
            Assert.That(_navigation.TryFindPath(inside, outside, none, path), Is.False, "Recinto cerrado");

            int section = _construction.State.Records.First(r => r.start.z == Pen.yMax && r.end.z == Pen.yMax && Mathf.Min(r.start.x, r.end.x) == 0f).id;
            _construction.PlaceGate(_gate, section, out int gate);
            Assert.That(_navigation.TryFindPath(inside, outside, none, path), Is.False, "Puerta cerrada");
            _construction.ToggleGate(gate);
            Assert.That(_navigation.TryFindPath(inside, outside, none, path), Is.True, "Puerta abierta");
            Assert.That(path[^1], Is.EqualTo(outside));
            Vector2 previous = inside;
            foreach (Vector2 point in path)
            {
                Assert.That(_navigation.HasLineOfSight(previous, point), Is.True);
                previous = point;
            }
            _construction.ToggleGate(gate);
            Assert.That(_navigation.TryFindPath(inside, outside, none, path), Is.False, "Vuelta a cerrar");
        }

        [Test]
        public void Terrain_WaterTreesAndCliffsAreNotWalkable()
        {
            _ground.Shape = (x, z) => x > 20f ? 11f : x < -20f ? 20f + (-20f - x) * 2f : 20f;
            _vegetation.Plants.Add(new Vector2(0f, 10f));
            BuildSimulation();
            Assert.That(_navigation.IsWalkable(new Vector2(0f, 0f)), Is.True);
            Assert.That(_navigation.IsWalkable(new Vector2(25f, 0f)), Is.False, "Agua");
            Assert.That(_navigation.IsWalkable(new Vector2(-30f, 0f)), Is.False, "Pared");
            Assert.That(_navigation.IsWalkable(new Vector2(0f, 10f)), Is.False, "Árbol");
            Assert.That(_navigation.IsWalkable(new Vector2(600f, 0f)), Is.False, "Fuera del terreno");
        }

        [Test]
        public void Shelter_CanBeEnteredFromTheFrontOnly()
        {
            Place(_shelter, 0f, 0f);
            Assert.That(_navigation.IsWalkable(new Vector2(0f, 0f)), Is.True);
            Assert.That(_navigation.HasLineOfSight(new Vector2(0f, 6f), Vector2.zero), Is.True);
            Assert.That(_navigation.HasLineOfSight(new Vector2(0f, -6f), Vector2.zero), Is.False);
            Assert.That(_navigation.HasLineOfSight(new Vector2(6f, 0f), Vector2.zero), Is.False);
        }

        // ---- Vida en el corral ----

        [TestCase(0.05f, "cerca")]
        [TestCase(0.3f, "media")]
        [TestCase(5f, "lejos")]
        public void ThreeCows_LiveTwoDaysInAPen_AtEveryDetailLevel(float step, string where)
        {
            Vector3 viewer = where == "cerca" ? Near : where == "media" ? Middle : Away;
            BuildPen();
            int feeder = Place(_feeder, 6f, 6f), drinker = Place(_drinker, -6f, 6f);
            Place(_shelter, 0f, -10f);
            for (int i = 0; i < 3; i++)
                AddCow(-4f + i * 4f, 0f);

            var seen = new HashSet<Activity>();
            float hours = 0f;
            Run(48f, viewer, step, () =>
            {
                hours += step / Hour;
                if (_facilities.AmountIn(feeder) < 5f)
                    _facilities.Fill(feeder, 100f);
                foreach (Animal cow in _simulation.Animals)
                {
                    seen.Add(cow.Activity);
                    // Al doblar una esquina puede pisar un poco una celda ocupada: el margen de medio metro lo absorbe.
                    if (!Pen.Contains(cow.position) || !_navigation.TryFindNearestWalkable(cow.position, 0.45f, out _))
                        Assert.Fail($"{cow.name} está en {cow.position} a las {hours:F1} h ({cow.Activity})");
                }
            });

            DetailLevel expected = where == "cerca" ? DetailLevel.Near : where == "media" ? DetailLevel.Medium : DetailLevel.Far;
            foreach (Animal cow in _simulation.Animals)
            {
                Assert.That(cow.Level, Is.EqualTo(expected));
                Assert.That(cow.vitals.health, Is.EqualTo(1f).Within(0.01f), $"{cow.name}: comida {cow.vitals.food:F2}, agua {cow.vitals.water:F2}");
                Assert.That(cow.vitals.food, Is.GreaterThan(0.25f));
                Assert.That(cow.vitals.water, Is.GreaterThan(0.25f));
                Assert.That(cow.vitals.energy, Is.GreaterThan(0.1f));
                Assert.That(cow.vitals.product, Is.EqualTo(_cow.productCapacity), "En dos días la ubre se llena");
            }
            Assert.That(seen, Is.EquivalentTo(new[] { Activity.Standing, Activity.Walking, Activity.Grazing, Activity.Eating, Activity.Drinking, Activity.Lying }), "Hacen de todo");
        }

        [Test]
        public void MilkProduction_IsTheSameNearAndFar()
        {
            _cow.productCapacity = 1000f;
            float Produce(Vector3 viewer, float step)
            {
                BuildSimulation();
                for (int i = 0; i < 3; i++)
                    AddCow(-4f + i * 4f, 0f);
                foreach (Animal cow in _simulation.Animals)
                    cow.vitals.product = 0f;
                Run(48f, viewer, step);
                return _simulation.Animals.Sum(a => a.vitals.product);
            }
            BuildPen();
            Place(_feeder, 6f, 6f);
            Place(_drinker, -6f, 6f);
            float near = Produce(Near, 0.05f), far = Produce(Away, 5f);
            Assert.That(near, Is.GreaterThan(100f));
            Assert.That(far, Is.EqualTo(near).Within(near * 0.05f));
        }

        [Test]
        public void Eating_EmptiesTheFeederByWhatIsEaten()
        {
            BuildPen();
            int feeder = Place(_feeder, 6f, 6f);
            Animal cow = AddCow(0f, 0f);
            cow.vitals = new Vitals { food = 0.3f, water = 1f, energy = 1f, health = 1f };
            for (int i = 0; i < 4000 && cow.Activity != Activity.Eating; i++)
                _simulation.Tick(0.05f, Near);
            Assert.That(cow.Activity, Is.EqualTo(Activity.Eating));
            float food = cow.vitals.food;
            for (int i = 0; i < 4000 && cow.Activity == Activity.Eating; i++)
                _simulation.Tick(0.05f, Near);
            Assert.That(40f - _facilities.AmountIn(feeder), Is.EqualTo((cow.vitals.food - food) * _cow.foodCapacity).Within(0.4f));
            Assert.That(cow.vitals.food, Is.GreaterThan(0.9f));
        }

        [Test]
        public void WithoutWater_CowsSuffer()
        {
            BuildPen();
            Place(_feeder, 6f, 6f);
            Animal cow = AddCow(0f, 0f);
            Run(40f, Away, 5f);
            Assert.That(cow.vitals.water, Is.Zero);
            Assert.That(cow.vitals.health, Is.LessThan(0.6f));
        }

        [Test]
        public void ClosingTheGateOrDeletingTheTrough_NeverBreaksACow()
        {
            BuildPen();
            int feeder = Place(_feeder, 6f, 6f);
            Animal cow = AddCow(0f, 0f);
            cow.vitals = new Vitals { food = 0.2f, water = 1f, energy = 1f, health = 1f };
            for (int i = 0; i < 4000 && cow.Activity != Activity.Eating; i++)
                _simulation.Tick(0.05f, Near);
            for (int i = 0; i < 20; i++)
                _simulation.Tick(0.05f, Near);
            _construction.Delete(feeder);
            Assert.That(cow.Activity, Is.Not.EqualTo(Activity.Eating));
            Run(0.5f, Near, 0.05f);
            _construction.Undo();
            Assert.That(_facilities.AmountIn(feeder), Is.LessThan(40f), "Deshacer devuelve el comedero con lo que tenía");
            Run(1f, Near, 0.05f);
        }

        [Test]
        public void Herd_IsLimitedAndNeedsRoom()
        {
            _cow.maxOwned = 3;
            AddCow(0f, 0f);
            Assert.That(_simulation.TryAdd(_cow, new Vector2(0.5f, 0f), 0f, out _), Is.False, "Encima de otra no");
            AddCow(4f, 0f);
            AddCow(8f, 0f);
            Assert.That(_simulation.TryAdd(_cow, new Vector2(12f, 0f), 0f, out _), Is.False, "Límite de la especie");
            Assert.That(_simulation.Animals.Select(a => a.name).Distinct().Count(), Is.EqualTo(3));
            Assert.That(_simulation.Animals.All(a => _cow.names.Contains(a.name)), Is.True);

            _construction.Rules.IsOccupied = _simulation.IsOccupied;
            Assert.That(_construction.PlaceObject(_feeder, new Vector2(4f, 0f), 0f, out _), Is.EqualTo(PlacementIssue.AnimalInTheWay));
        }

        [Test]
        public void SaveAndLoad_KeepsEveryCow()
        {
            BuildPen();
            int feeder = Place(_feeder, 6f, 6f);
            AddCow(0f, 0f);
            AddCow(5f, 0f);
            Run(6f, Near, 0.1f);
            string json = JsonUtility.ToJson(new GameSave { herd = _simulation.Capture() });
            var expected = _simulation.Animals.Select(a => (a.id, a.name, a.position, a.vitals.product, a.coatSeed, a.weight)).ToArray();
            float hay = _facilities.AmountIn(feeder);

            BuildSimulation();
            Assert.That(_simulation.Restore(JsonUtility.FromJson<GameSave>(json).herd), Is.Zero);
            Assert.That(_facilities.AmountIn(feeder), Is.EqualTo(hay).Within(0.001f));
            Assert.That(_simulation.Animals.Count, Is.EqualTo(2));
            for (int i = 0; i < 2; i++)
            {
                Animal cow = _simulation.Animals[i];
                Assert.That((cow.id, cow.name, cow.coatSeed, cow.weight), Is.EqualTo((expected[i].id, expected[i].name, expected[i].coatSeed, expected[i].weight)));
                Assert.That(Vector2.Distance(cow.position, expected[i].position), Is.LessThan(0.01f));
                Assert.That(cow.vitals.product, Is.EqualTo(expected[i].product).Within(0.001f));
            }
            Run(2f, Near, 0.1f);
        }

        [Test]
        public void OldSaves_WithoutAnimalsStillLoad()
        {
            var save = JsonUtility.FromJson<GameSave>("{\"version\":1,\"world\":\"w\",\"construction\":{\"nextId\":1,\"records\":[],\"removedVegetation\":[]}}");
            Assert.That(_simulation.Restore(save.herd), Is.Zero);
            Assert.That(_simulation.Animals, Is.Empty);
        }

        [Test]
        public void DetailLevel_DoesNotFlickerAtTheBorder()
        {
            float border = _settings.nearDistance;
            Assert.That(_settings.LevelFor(border - 1f, DetailLevel.Medium), Is.EqualTo(DetailLevel.Near));
            Assert.That(_settings.LevelFor(border + 1f, DetailLevel.Near), Is.EqualTo(DetailLevel.Near));
            Assert.That(_settings.LevelFor(border + 1f, DetailLevel.Medium), Is.EqualTo(DetailLevel.Medium));
            Assert.That(_settings.LevelFor(5000f, DetailLevel.Medium), Is.EqualTo(DetailLevel.Far));
        }
    }
}
