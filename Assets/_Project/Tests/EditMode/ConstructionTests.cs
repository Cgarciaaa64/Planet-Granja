using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImperioAnimal.Construction;
using ImperioAnimal.Core;
using ImperioAnimal.Game;
using NUnit.Framework;
using UnityEngine;

namespace ImperioAnimal.Tests.EditMode
{
    public sealed class ConstructionTests
    {
        internal sealed class FakeVegetation : IVegetation
        {
            public readonly List<Vector2> Plants = new List<Vector2>();
            public readonly HashSet<int> Removed = new HashSet<int>();

            public void FindInArea(in OrientedRect area, float margin, List<int> results)
            {
                for (int i = 0; i < Plants.Count; i++)
                {
                    if (!Removed.Contains(i) && area.Contains(Plants[i], margin))
                        results.Add(i);
                }
            }

            public void CollectTrunks(Rect area, List<Vector3> circles)
            {
                for (int i = 0; i < Plants.Count; i++)
                {
                    if (!Removed.Contains(i))
                        circles.Add(new Vector3(Plants[i].x, Plants[i].y, 0.4f));
                }
            }

            public void SetRemoved(int id, bool removed)
            {
                if (removed)
                    Removed.Add(id);
                else
                    Removed.Remove(id);
            }
        }

        readonly List<Object> _assets = new List<Object>();
        FlatGround _ground;
        FakeVegetation _vegetation;
        BuildableCatalog _catalog;
        BuildableDefinition _barn, _trough, _fence, _gate, _path;
        ConstructionSession _session;

        [SetUp]
        public void SetUp()
        {
            _barn = Definition("barn", BuildableKind.Object, d => { d.footprint = new Vector2(10f, 6f); d.maxHeightDifference = 2f; d.clearMargin = 2f; });
            _trough = Definition("trough", BuildableKind.Object, d => { d.footprint = new Vector2(2f, 1f); d.maxHeightDifference = 0.4f; });
            _fence = Definition("fence", BuildableKind.Fence, d => d.sectionLength = 3f);
            _gate = Definition("gate", BuildableKind.Gate, d => d.sectionLength = 3f);
            _path = Definition("path", BuildableKind.Path, d => { d.width = 3f; d.sectionLength = 6f; });
            _catalog = ScriptableObject.CreateInstance<BuildableCatalog>();
            _catalog.items = new[] { _barn, _trough, _fence, _gate, _path };
            _assets.Add(_catalog);
            _ground = new FlatGround();
            _vegetation = new FakeVegetation();
            _session = NewSession();
        }

        [TearDown]
        public void TearDown()
        {
            _assets.ForEach(Object.DestroyImmediate);
            _assets.Clear();
        }

        ConstructionSession NewSession()
        {
            var session = new ConstructionSession(_catalog, _ground, _vegetation);
            session.State.Changed += change =>
            {
                foreach (int id in change.ClearedVegetation)
                    _vegetation.SetRemoved(id, true);
                foreach (int id in change.RestoredVegetation)
                    _vegetation.SetRemoved(id, false);
            };
            return session;
        }

        BuildableDefinition Definition(string id, BuildableKind kind, System.Action<BuildableDefinition> setup)
        {
            var definition = ScriptableObject.CreateInstance<BuildableDefinition>();
            definition.id = definition.displayName = id;
            definition.kind = kind;
            setup(definition);
            _assets.Add(definition);
            return definition;
        }

        int Place(BuildableDefinition definition, float x, float z, float yaw = 0f)
        {
            Assert.That(_session.PlaceObject(definition, new Vector2(x, z), yaw, out int id), Is.EqualTo(PlacementIssue.None));
            return id;
        }

        PlacementIssue Line(BuildableDefinition definition, float x0, float z0, float x1, float z1) =>
            _session.PlaceLine(definition, new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z1));

        string Snapshot() => JsonUtility.ToJson(_session.State.Capture());

        [Test]
        public void OrientedRect_OverlapRespectsRotation()
        {
            var a = new OrientedRect(Vector2.zero, new Vector2(10f, 2f), 0f);
            Assert.That(a.Overlaps(new OrientedRect(new Vector2(0f, 4f), new Vector2(10f, 2f), 0f)), Is.False);
            Assert.That(a.Overlaps(new OrientedRect(new Vector2(0f, 4f), new Vector2(10f, 2f), 90f)), Is.True);
            // Giro positivo de Unity: el eje Z local apunta hacia +X.
            Assert.That(Vector2.Distance(new OrientedRect(Vector2.zero, Vector2.one, 90f).AxisY, Vector2.right), Is.LessThan(0.001f));
        }

        [Test]
        public void SpatialGrid_FindsOnlyWhatTouchesTheArea()
        {
            var grid = new SpatialGrid(16f);
            grid.Add(1, new Rect(-40f, -40f, 80f, 2f));
            grid.Add(2, new Rect(100f, 100f, 1f, 1f));
            var found = new List<int>();
            grid.Query(new Rect(-50f, -50f, 100f, 100f), found);
            Assert.That(found, Is.EqualTo(new[] { 1 }));
            grid.Remove(1);
            found.Clear();
            grid.Query(new Rect(-500f, -500f, 1000f, 1000f), found);
            Assert.That(found, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void Objects_CannotOverlapButCanTouch()
        {
            Place(_barn, 0f, 0f);
            Assert.That(_session.PlaceObject(_barn, new Vector2(4f, 3f), 0f, out _), Is.EqualTo(PlacementIssue.Overlap));
            Place(_barn, 10f, 0f);
        }

        [Test]
        public void Placement_RejectsWaterSlopeAndOutside()
        {
            Assert.That(_session.PlaceObject(_barn, new Vector2(498f, 0f), 0f, out _), Is.EqualTo(PlacementIssue.OutsideArea));
            _ground.Shape = (x, z) => 20f + x * 0.5f;
            Assert.That(_session.PlaceObject(_barn, Vector2.zero, 0f, out _), Is.EqualTo(PlacementIssue.TooSteep));
            _ground.Shape = (x, z) => x > 4f ? 11f : 12.5f;
            Assert.That(_session.PlaceObject(_barn, Vector2.zero, 0f, out _), Is.EqualTo(PlacementIssue.Water));
            Assert.That(_session.State.Count, Is.Zero);
            Assert.That(_session.CanUndo, Is.False, "Una orden rechazada no entra en el historial");
        }

        [Test]
        public void Buildings_RestOnHighestGround()
        {
            _ground.Shape = (x, z) => 20f + x * 0.1f;
            int id = Place(_barn, 0f, 0f);
            _session.State.TryGet(id, out PlacedRecord record);
            Assert.That(record.start.y, Is.EqualTo(20.5f).Within(0.01f));
        }

        [Test]
        public void Fence_SplitsIntoSectionsThatFollowTheTerrain()
        {
            _ground.Shape = (x, z) => 20f + Mathf.Sin(x * 0.3f);
            Assert.That(Line(_fence, 0f, 0f, 30f, 0f), Is.EqualTo(PlacementIssue.None));
            PlacedRecord[] records = _session.State.Records.OrderBy(r => r.id).ToArray();
            Assert.That(records.Length, Is.EqualTo(10));
            for (int i = 0; i < records.Length; i++)
            {
                Assert.That(records[i].start.y, Is.EqualTo(_ground.GetHeight(records[i].start.x, 0f)).Within(0.001f));
                if (i > 0)
                    Assert.That(records[i].start, Is.EqualTo(records[i - 1].end), "Sin huecos entre tramos");
            }
            Assert.That(_session.Undo(), Is.True);
            Assert.That(_session.State.Count, Is.Zero, "Toda la línea se deshace de una vez");
        }

        [Test]
        public void Lines_RejectDuplicatesAndBadLengths()
        {
            Assert.That(Line(_fence, 0f, 0f, 12f, 0f), Is.EqualTo(PlacementIssue.None));
            Assert.That(Line(_fence, 0f, 0f, 12f, 0f), Is.EqualTo(PlacementIssue.Overlap));
            Assert.That(Line(_fence, 12f, 0f, 0f, 0f), Is.EqualTo(PlacementIssue.Overlap), "También en sentido contrario");
            Assert.That(Line(_fence, 0f, 0f, 0f, 12f), Is.EqualTo(PlacementIssue.None), "Salir en ángulo desde un poste");
            Assert.That(Line(_path, 6f, -6f, 6f, 6f), Is.EqualTo(PlacementIssue.None), "Un camino puede cruzar una valla");
            Assert.That(Line(_fence, 0f, 50f, 0.5f, 50f), Is.EqualTo(PlacementIssue.TooShort));
            Assert.That(Line(_fence, -100f, 50f, 100f, 50f), Is.EqualTo(PlacementIssue.TooLong));
        }

        [Test]
        public void Fence_CannotCrossABuilding()
        {
            Place(_barn, 0f, 0f);
            Assert.That(Line(_fence, -12f, 0f, 12f, 0f), Is.EqualTo(PlacementIssue.Overlap));
            Assert.That(Line(_fence, -12f, 3.1f, 12f, 3.1f), Is.EqualTo(PlacementIssue.None), "Pegada a la pared sí");
        }

        [Test]
        public void Joints_AreFoundOnlyForTheSameKindOfLine()
        {
            Line(_fence, 0f, 0f, 12f, 0f);
            Assert.That(_session.State.TryFindJoint(_fence, new Vector3(12.6f, 0f, 0.5f), 1.2f, out Vector3 joint), Is.True);
            Assert.That(joint.x, Is.EqualTo(12f).Within(0.001f));
            Assert.That(_session.State.TryFindJoint(_path, new Vector3(12.6f, 0f, 0.5f), 1.2f, out _), Is.False);
        }

        [Test]
        public void Gate_ReplacesOneSectionAndOpens()
        {
            Line(_fence, 0f, 0f, 12f, 0f);
            int section = _session.State.Records.First(r => r.start.x == 3f).id;
            Assert.That(_session.PlaceGate(_gate, section, out int gate), Is.EqualTo(PlacementIssue.None));
            Assert.That(_session.State.Count, Is.EqualTo(4));
            Assert.That(_session.ToggleGate(gate), Is.True);
            _session.State.TryGet(gate, out PlacedRecord record);
            Assert.That(record.open, Is.True);
            Assert.That(_session.PlaceGate(_gate, gate, out _), Is.EqualTo(PlacementIssue.NeedsFence));
            _session.Undo();
            _session.Undo();
            Assert.That(_session.State.TryGet(section, out _), Is.True, "Al deshacer vuelve la valla original");
        }

        [Test]
        public void Gate_StartsAtACorner_AndTheNextFenceJoinsItsOtherEnd()
        {
            Line(_fence, 0f, 0f, 12f, 0f);
            var corner = new Vector3(12f, 20f, 0f);
            Vector3 end = _session.AimGate(_gate, corner, new Vector3(12.4f, 20f, 9f), 15f);
            Assert.That(Vector3.Distance(end, new Vector3(12f, 20f, 3f)), Is.LessThan(0.001f), "En ángulo recto y con su longitud");
            Assert.That(_session.PlaceGate(_gate, corner, end, out int gate), Is.EqualTo(PlacementIssue.None));
            Assert.That(_session.State.Count, Is.EqualTo(5), "No quita ninguna valla");
            Assert.That(_session.State.TryFindJoint(_fence, new Vector3(12.5f, 0f, 3.6f), 1.2f, out Vector3 joint), Is.True);
            Assert.That(joint, Is.EqualTo(end));
            Assert.That(Line(_fence, joint.x, joint.z, 12f, 15f), Is.EqualTo(PlacementIssue.None));
            _session.Undo();
            _session.Undo();
            Assert.That(_session.State.TryGet(gate, out _), Is.False);
            Assert.That(_session.State.Count, Is.EqualTo(4));
        }

        [Test]
        public void Gate_StretchesToReachANearbyPost()
        {
            Line(_fence, 0f, 0f, 12f, 0f);
            Line(_fence, 16f, 0f, 28f, 0f);
            Vector3 end = _session.AimGate(_gate, new Vector3(12f, 20f, 0f), new Vector3(15.3f, 20f, 0.5f), 15f);
            Assert.That(end.x, Is.EqualTo(16f).Within(0.001f));
            Assert.That(_session.PlaceGate(_gate, new Vector3(12f, 20f, 0f), end, out _), Is.EqualTo(PlacementIssue.None));
        }

        [Test]
        public void Gate_FollowsTheLineOfASlantedFence()
        {
            Line(_fence, 0f, 0f, 9f, 5f);
            Vector3 end = _session.AimGate(_gate, new Vector3(9f, 20f, 5f), new Vector3(14f, 20f, 7.4f), 15f);
            Assert.That(Vector2.Angle(new Vector2(end.x - 9f, end.z - 5f), new Vector2(9f, 5f)), Is.LessThan(0.1f));
        }

        [Test]
        public void Gate_AlongAnExistingSection_ReplacesIt()
        {
            Line(_fence, 0f, 0f, 12f, 0f);
            Assert.That(_session.PlaceGate(_gate, new Vector3(6f, 20f, 0f), new Vector3(3f, 20f, 0f), out _), Is.EqualTo(PlacementIssue.None));
            Assert.That(_session.State.Count, Is.EqualTo(4));
            Assert.That(_session.PlaceGate(_gate, new Vector3(6f, 20f, 0f), new Vector3(3f, 20f, 0f), out _), Is.EqualTo(PlacementIssue.Overlap));
        }

        [Test]
        public void Move_IgnoresItselfButNotOthers()
        {
            int id = Place(_barn, 0f, 0f);
            Place(_trough, 20f, 0f);
            Assert.That(_session.MoveObject(id, new Vector2(1f, 0f), 15f), Is.EqualTo(PlacementIssue.None));
            Assert.That(_session.MoveObject(id, new Vector2(19f, 0f), 0f), Is.EqualTo(PlacementIssue.Overlap));
            _session.State.TryGet(id, out PlacedRecord record);
            Assert.That(record.start.x, Is.EqualTo(1f));
            Assert.That(record.yaw, Is.EqualTo(15f));
        }

        [Test]
        public void Vegetation_IsClearedAndComesBackOnUndo()
        {
            _vegetation.Plants.AddRange(new[] { new Vector2(0f, 0f), new Vector2(6.5f, 0f), new Vector2(30f, 0f) });
            Place(_barn, 0f, 0f);
            Assert.That(_vegetation.Removed, Is.EquivalentTo(new[] { 0, 1 }));
            _session.Undo();
            Assert.That(_vegetation.Removed, Is.Empty);
            _session.Redo();
            Assert.That(_vegetation.Removed, Is.EquivalentTo(new[] { 0, 1 }));
        }

        [Test]
        public void UndoRedo_RestoresExactlyTheSameWorld_AfterRandomEditing()
        {
            var random = new System.Random(7);
            var history = new List<string> { Snapshot().Split("\"records\"")[1] };
            for (int i = 0; i < 400 && history.Count < 120; i++)
            {
                int[] ids = _session.State.Records.Select(r => r.id).ToArray();
                int any = ids.Length == 0 ? 0 : ids[random.Next(ids.Length)];
                float x = random.Next(-80, 80), z = random.Next(-80, 80), yaw = random.Next(24) * 15f;
                bool done = random.Next(6) switch
                {
                    0 => _session.PlaceObject(_barn, new Vector2(x, z), yaw, out _) == PlacementIssue.None,
                    1 => Line(_fence, x, z, x + random.Next(-20, 20), z + random.Next(-20, 20)) == PlacementIssue.None,
                    2 => Line(_path, x, z, x + random.Next(-20, 20), z + random.Next(-20, 20)) == PlacementIssue.None,
                    3 => _session.Delete(any),
                    4 => _session.PlaceGate(_gate, any, out _) == PlacementIssue.None,
                    _ => _session.ToggleGate(any),
                };
                if (done)
                    history.Add(Snapshot().Split("\"records\"")[1]);
            }
            Assert.That(history.Count, Is.GreaterThan(60));
            for (int i = history.Count - 2; i >= 0; i--)
            {
                Assert.That(_session.Undo(), Is.True);
                Assert.That(Snapshot().Split("\"records\"")[1], Is.EqualTo(history[i]), $"Deshacer hasta {i}");
            }
            for (int i = 1; i < history.Count; i++)
            {
                Assert.That(_session.Redo(), Is.True);
                Assert.That(Snapshot().Split("\"records\"")[1], Is.EqualTo(history[i]), $"Rehacer hasta {i}");
            }
        }

        [Test]
        public void Save_RoundTripsThroughDisk()
        {
            _vegetation.Plants.Add(Vector2.zero);
            Place(_barn, 0f, 0f, 45f);
            Line(_fence, 20f, 0f, 32f, 0f);
            string expected = Snapshot(), folder = Path.Combine(Path.GetTempPath(), "ImperioAnimalPruebas"), path = Path.Combine(folder, "partida.json");
            try
            {
                SaveFile.Write(path, new GameSave { world = "w", construction = _session.State.Capture() });
                SaveFile.Write(path, new GameSave { world = "w", construction = _session.State.Capture() });
                Assert.That(File.Exists(path + ".bak"), Is.True, "Se conserva la partida anterior");
                Assert.That(SaveFile.TryRead(path, "otro", out _, out _), Is.False, "No carga partidas de otro mundo");
                Assert.That(SaveFile.TryRead(path, "w", out GameSave save, out string error), Is.True, error);

                _vegetation.Removed.Clear();
                _session = NewSession();
                Place(_trough, -50f, 0f);
                Assert.That(_session.Restore(save.construction), Is.Zero);
                Assert.That(Snapshot(), Is.EqualTo(expected));
                Assert.That(_vegetation.Removed, Is.EquivalentTo(new[] { 0 }));
                Assert.That(_session.CanUndo, Is.False);
                int added = Place(_trough, -50f, 0f);
                Assert.That(save.construction.records.Any(r => r.id == added), Is.False, "Los identificadores no se repiten tras cargar");
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Test]
        public void Load_SkipsPiecesThatNoLongerExist()
        {
            Place(_barn, 0f, 0f);
            ConstructionSnapshot snapshot = _session.State.Capture();
            snapshot.records = snapshot.records.Append(new PlacedRecord { id = 99, definition = "retirada" }).ToArray();
            Assert.That(_session.Restore(snapshot), Is.EqualTo(1));
            Assert.That(_session.State.Count, Is.EqualTo(1));
        }
    }
}
