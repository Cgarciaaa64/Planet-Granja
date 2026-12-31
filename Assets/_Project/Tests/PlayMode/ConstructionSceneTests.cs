using System.Collections;
using System.IO;
using System.Linq;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.Construction;
using ImperioAnimal.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace ImperioAnimal.Tests.PlayMode
{
    /// <summary>Construye como lo haría el jugador: abre el panel, elige piezas y hace clic en el terreno.</summary>
    public sealed class ConstructionSceneTests : GameSceneFixture
    {
        ConstructionState State => _game.Construction.State;

        IEnumerator LoadAndLookAt(float x, float z, float distance = 70f)
        {
            yield return LoadWorld();
            _game.SavePath = Path.Combine(Application.temporaryCachePath, "pruebas", "partida.json");
            Look(x, z, distance);
            yield return Frames(2);
        }

        void Look(float x, float z, float distance)
        {
            Rig.SetTarget(new CameraRigState { Focus = new Vector3(x, 0f, z), Yaw = 0f, Pitch = 80f, Distance = distance });
            Rig.Snap();
        }

        IEnumerator PointAt(float x, float z)
        {
            var world = new Vector3(x, _game.World.GetHeight(x, z), z);
            Vector3 screen = _game.CameraRig.GetComponent<Camera>().WorldToScreenPoint(world);
            Set(_mouse.position, (Vector2)screen, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(_game.Menu.IsPointerOver(screen), Is.False, $"La interfaz tapa el punto ({x}, {z})");
        }

        IEnumerator Click(float x, float z)
        {
            yield return PointAt(x, z);
            yield return Tap(_mouse.leftButton);
        }

        /// <summary>Pulsa un botón de la interfaz.</summary>
        static IEnumerator PressButton(string name)
        {
            VisualElement root = Object.FindAnyObjectByType<BuildPanel>().GetComponent<UIDocument>().rootVisualElement;
            Button button = root.Q<Button>(name);
            Assert.That(button, Is.Not.Null, $"No existe el botón {name}");
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return Frames(2);
        }

        int CountOf(string id) => State.Records.Count(r => r.definition == id);

        [UnityTest]
        public IEnumerator Player_BuildsAClosedPenWithGateTroughAndShelter()
        {
            yield return LoadAndLookAt(70f, -40f);
            yield return Tap(_keyboard.bKey);
            Assert.That(_game.BuildPanel.IsOpen, Is.True);

            yield return PressButton("tab-2");
            yield return PressButton("item-fence-wood");
            Assert.That(_game.Tool.Mode, Is.EqualTo(ToolMode.Place));
            yield return Click(62f, -40f);
            yield return Click(62f, -28f);
            yield return Click(80f, -28f);
            yield return Click(80f, -40f);
            Assert.That(_game.Tool.IsDrawingLine, Is.True);
            // A medio metro del primer poste: debe cerrar exactamente en él.
            yield return Click(62.5f, -39.6f);
            Assert.That(_game.Tool.IsDrawingLine, Is.False, "El recinto cerrado termina la línea");
            Assert.That(CountOf("fence-wood"), Is.EqualTo(20));
            foreach (PlacedRecord section in State.Records)
                Assert.That(State.Records.Count(r => r.start == section.end), Is.EqualTo(1), "Cada tramo enlaza con el siguiente");

            yield return PressButton("item-gate-wood");
            yield return Click(69.5f, -28f);
            Assert.That(CountOf("gate-wood"), Is.EqualTo(1));
            Assert.That(CountOf("fence-wood"), Is.EqualTo(19));

            yield return PressButton("tab-1");
            yield return PressButton("item-drinker");
            yield return Click(66f, -34f);
            yield return Click(66f, -34f);
            Assert.That(CountOf("drinker"), Is.EqualTo(1), "El segundo clic en el mismo sitio se rechaza");
            yield return PressButton("tab-0");
            yield return PressButton("item-shelter");
            yield return Click(75f, -34f);
            Assert.That(CountOf("shelter"), Is.EqualTo(1));

            Assert.That(Object.FindObjectsByType<PlacedView>().Length, Is.GreaterThanOrEqualTo(State.Count));
        }

        [UnityTest]
        public IEnumerator Player_PlacesAGateFromACornerAndContinuesTheFence()
        {
            yield return LoadAndLookAt(70f, -40f);
            yield return Tap(_keyboard.bKey);
            yield return PressButton("tab-2");
            yield return PressButton("item-fence-wood");
            yield return Click(62f, -40f);
            yield return Click(62f, -28f);
            yield return Tap(_mouse.rightButton);

            yield return PressButton("item-gate-wood");
            yield return Click(62.4f, -28.3f);
            Assert.That(_game.Tool.IsDrawingLine, Is.True);
            Assert.That(State.Count, Is.EqualTo(4), "El primer clic solo marca la esquina");
            yield return Click(69f, -28.4f);
            Assert.That(_game.Tool.IsDrawingLine, Is.False);
            Assert.That(CountOf("fence-wood"), Is.EqualTo(4), "No sustituye ninguna valla");
            PlacedRecord gate = State.Records.Single(r => r.definition == "gate-wood");
            Assert.That(new Vector2(gate.start.x, gate.start.z), Is.EqualTo(new Vector2(62f, -28f)));
            Assert.That(Vector2.Distance(new Vector2(gate.end.x, gate.end.z), new Vector2(65f, -28f)), Is.LessThan(0.01f));

            yield return PressButton("item-fence-wood");
            yield return Click(65.4f, -28.4f);
            yield return Click(74f, -28f);
            Assert.That(State.Records.Count(r => r.definition == "fence-wood" && r.start == gate.end), Is.EqualTo(1), "La valla continúa desde el otro extremo");
        }

        [UnityTest]
        public IEnumerator Selection_MovesRotatesOpensAndDeletes()
        {
            yield return LoadAndLookAt(70f, -40f);
            BuildableCatalog catalog = State.Catalog;
            _game.Construction.PlaceObject(catalog.Get("drinker"), new Vector2(66f, -40f), 0f, out int drinker);
            _game.Construction.PlaceLine(catalog.Get("fence-wood"), new Vector3(74f, 0f, -34f), new Vector3(83f, 0f, -34f));
            _game.Construction.PlaceGate(catalog.Get("gate-wood"), State.Records.First(r => r.start.x > 76f && r.start.x < 78f).id, out int gate);
            yield return new WaitForFixedUpdate();
            yield return null;

            yield return Click(66f, -40f);
            Assert.That(_game.Tool.SelectedId, Is.EqualTo(drinker));
            yield return Tap(_keyboard.mKey);
            yield return Tap(_keyboard.rKey);
            yield return Click(70f, -44f);
            State.TryGet(drinker, out PlacedRecord moved);
            Assert.That(new Vector2(moved.start.x, moved.start.z), Is.EqualTo(new Vector2(70f, -44f)));
            Assert.That(moved.yaw, Is.EqualTo(15f));

            _game.Tool.CancelStep();
            yield return PointAt(78.5f, -34f);
            yield return Tap(_mouse.leftButton);
            Assert.That(_game.Tool.SelectedId, Is.EqualTo(gate));
            yield return PressButton("gate");
            State.TryGet(gate, out PlacedRecord record);
            Assert.That(record.open, Is.True);

            int before = State.Count;
            yield return Tap(_keyboard.deleteKey);
            Assert.That(State.Count, Is.EqualTo(before - 1));
            Assert.That(_game.Tool.SelectedId, Is.Zero);

            Press(_keyboard.leftCtrlKey, queueEventOnly: true);
            yield return Tap(_keyboard.zKey);
            Assert.That(State.Count, Is.EqualTo(before), "Ctrl+Z");
            yield return Tap(_keyboard.yKey);
            Assert.That(State.Count, Is.EqualTo(before - 1), "Ctrl+Y");
            Release(_keyboard.leftCtrlKey, queueEventOnly: true);
            yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator Escape_ClosesOneLevelAtATime()
        {
            yield return LoadAndLookAt(70f, -40f);
            yield return Tap(_keyboard.bKey);
            yield return PressButton("tab-2");
            yield return PressButton("item-fence-wire");
            yield return Click(70f, -36f);
            Assert.That(_game.Tool.IsDrawingLine, Is.True);

            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.Tool.IsDrawingLine, Is.False);
            Assert.That(_game.Tool.Mode, Is.EqualTo(ToolMode.Place));
            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.Tool.Mode, Is.EqualTo(ToolMode.Select));
            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.BuildPanel.IsOpen, Is.False);
            Assert.That(_game.Menu.IsMenuOpen, Is.False);
            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.Menu.IsMenuOpen, Is.True);
            Assert.That(State.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RightDrag_MovesCameraWithoutCancellingTheTool()
        {
            yield return LoadAndLookAt(70f, -40f);
            _game.Tool.SelectItem(State.Catalog.Get("feeder"));
            yield return PointAt(70f, -40f);
            CameraRigState before = Rig.Target;
            Press(_mouse.rightButton, queueEventOnly: true);
            yield return Frames(2);
            Move(_mouse.position, _mouse.position.ReadValue() + new Vector2(60f, 0f), new Vector2(60f, 0f), queueEventOnly: true);
            yield return Frames(2);
            Release(_mouse.rightButton, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(Rig.Target.Focus, Is.Not.EqualTo(before.Focus));
            Assert.That(_game.Tool.Mode, Is.EqualTo(ToolMode.Place));

            yield return Tap(_mouse.rightButton);
            Assert.That(_game.Tool.Mode, Is.EqualTo(ToolMode.Select), "Un clic derecho sin arrastrar sí la suelta");
        }

        [UnityTest]
        public IEnumerator Building_ClearsTreesAndGrass_AndUndoBringsThemBack()
        {
            yield return LoadWorld();
            BuildableDefinition shelter = State.Catalog.Get("shelter");
            // Busca un sitio del bosque donde quepa y haya árboles.
            Vector2? site = null;
            for (int i = 0; i < 4000 && site == null; i++)
            {
                var candidate = new Vector2(-200f + i % 80 * 5f, -200f + i / 80 * 8f);
                var plants = new System.Collections.Generic.List<int>();
                _game.Vegetation.FindInArea(new Core.OrientedRect(candidate, shelter.footprint, 0f), shelter.clearMargin, plants);
                if (plants.Count > 0 && GrassAt(candidate) > 0 && _game.Construction.Rules.Check(_game.Construction.PlanObject(shelter, candidate, 0f)) == PlacementIssue.None)
                    site = candidate;
            }
            Assert.That(site, Is.Not.Null);

            int grass = GrassAt(site.Value);
            _game.Construction.PlaceObject(shelter, site.Value, 0f, out _);
            int[] removed = State.Capture().removedVegetation;
            Assert.That(removed, Is.Not.Empty);
            Assert.That(removed.All(_game.Vegetation.IsRemoved), Is.True);
            Assert.That(GrassAt(site.Value), Is.Zero);

            _game.Construction.Undo();
            Assert.That(removed.Any(_game.Vegetation.IsRemoved), Is.False);
            Assert.That(GrassAt(site.Value), Is.EqualTo(grass));
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_RestoresTheFarm()
        {
            yield return LoadAndLookAt(70f, -40f);
            BuildableCatalog catalog = State.Catalog;
            _game.Construction.PlaceObject(catalog.Get("barn"), new Vector2(70f, -40f), 30f, out _);
            _game.Construction.PlaceLine(catalog.Get("path-gravel"), new Vector3(60f, 0f, -20f), new Vector3(90f, 0f, -20f));
            string saved = JsonUtility.ToJson(State.Capture());
            yield return Tap(_keyboard.f5Key);
            Assert.That(File.Exists(_game.SavePath), Is.True);

            _game.Construction.Delete(State.Records.First().id);
            _game.Construction.PlaceObject(catalog.Get("feeder"), new Vector2(40f, -40f), 0f, out _);
            yield return Tap(_keyboard.f9Key);
            Assert.That(JsonUtility.ToJson(State.Capture()), Is.EqualTo(saved));
            yield return Frames(2);
            Assert.That(Object.FindObjectsByType<PlacedView>().Length, Is.EqualTo(State.Count));
        }

        /// <summary>Matas de hierba en un cuadrado de tres metros.</summary>
        int GrassAt(Vector2 point)
        {
            for (int i = 0; i < _game.World.TileCount; i++)
            {
                Terrain tile = _game.World.GetTile(i);
                Vector3 origin = tile.transform.position;
                int x = Mathf.FloorToInt(point.x - origin.x) - 1, z = Mathf.FloorToInt(point.y - origin.z) - 1;
                TerrainData data = tile.terrainData;
                if (x < 0 || z < 0 || x + 3 > data.detailResolution || z + 3 > data.detailResolution)
                    continue;
                int total = 0;
                for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
                    total += data.GetDetailLayer(x, z, 3, 3, layer).Cast<int>().Sum();
                return total;
            }
            return 0;
        }
    }
}
