using System.Collections;
using System.IO;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.Construction;
using ImperioAnimal.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace ImperioAnimal.Tests.PlayMode
{
    /// <summary>Las tres vacas en la escena real, colocadas y atendidas como lo haría el jugador.</summary>
    public sealed class AnimalSceneTests : GameSceneFixture
    {
        IEnumerator LoadPen()
        {
            yield return LoadWorld();
            _game.SavePath = Path.Combine(Application.temporaryCachePath, "pruebas", "vacas.json");
            Look(70f, -34f, 60f);
            ConstructionSession session = _game.Construction;
            BuildableCatalog catalog = session.State.Catalog;
            Vector3[] corners = { new Vector3(56f, 0f, -46f), new Vector3(86f, 0f, -46f), new Vector3(86f, 0f, -22f), new Vector3(56f, 0f, -22f) };
            for (int i = 0; i < 4; i++)
                Assert.That(session.PlaceLine(catalog.Get("fence-wood"), corners[i], corners[(i + 1) % 4]), Is.EqualTo(PlacementIssue.None));
            session.PlaceObject(catalog.Get("feeder"), new Vector2(64f, -28f), 0f, out _);
            session.PlaceObject(catalog.Get("drinker"), new Vector2(78f, -28f), 0f, out _);
            yield return new WaitForFixedUpdate();
            yield return Frames(2);
        }

        void Look(float x, float z, float distance)
        {
            Rig.SetTarget(new CameraRigState { Focus = new Vector3(x, 0f, z), Yaw = 0f, Pitch = 80f, Distance = distance });
            Rig.Snap();
        }

        IEnumerator Click(float x, float z)
        {
            Vector3 screen = _game.CameraRig.GetComponent<Camera>().WorldToScreenPoint(new Vector3(x, _game.World.GetHeight(x, z), z));
            Set(_mouse.position, (Vector2)screen, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(_game.Menu.IsPointerOver(screen), Is.False, $"La interfaz tapa ({x}, {z})");
            yield return Tap(_mouse.leftButton);
        }

        static IEnumerator PressButton(Component panel, string name)
        {
            Button button = panel.GetComponent<UIDocument>().rootVisualElement.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return Frames(2);
        }

        IEnumerator PlaceThreeCows()
        {
            yield return Tap(_keyboard.bKey);
            yield return PressButton(_game.BuildPanel, "tab-4");
            yield return PressButton(_game.BuildPanel, "item-cow");
            Assert.That(_game.AnimalTool.IsActive, Is.True);
            yield return Click(66f, -36f);
            yield return Click(71f, -34f);
            yield return Click(76f, -36f);
        }

        [UnityTest]
        public IEnumerator Player_PlacesTheThreeGiftedCowsInThePen()
        {
            yield return LoadPen();
            yield return PlaceThreeCows();
            Assert.That(_game.Animals.Animals.Count, Is.EqualTo(3));
            Assert.That(_game.AnimalTool.IsActive, Is.False, "Tras las tres gratuitas se suelta la herramienta, para no comprar sin querer");
            Assert.That(_game.HerdView.VisibleBodies, Is.EqualTo(3));
            Assert.That(_game.AnimalTool.SelectedId, Is.Zero, "El clic que coloca no debe seleccionar");
            Assert.That(_game.Business.PriceOf(_game.Animals.Species.First()), Is.GreaterThan(0), "La cuarta ya cuesta dinero");
            Assert.That(_game.Construction.State.Records.Any(r => r.definition == "cow"), Is.False);
        }

        [UnityTest]
        public IEnumerator Cows_StayInsideAndKeepTheirFeetOnTheGround()
        {
            yield return LoadPen();
            yield return PlaceThreeCows();
            _game.Clock.SetSpeed(3f);
            float end = Time.time + 9f;
            bool walked = false;
            while (Time.time < end)
            {
                yield return null;
                foreach (Animal cow in _game.Animals.Animals)
                {
                    walked |= cow.Activity == Activity.Walking;
                    Assert.That(cow.position.x, Is.InRange(56f, 86f));
                    Assert.That(cow.position.y, Is.InRange(-46f, -22f));
                    Assert.That(_game.HerdView.TryGetView(cow.id, out AnimalView view), Is.True);
                    Vector3 place = view.transform.position;
                    Assert.That(place.y, Is.EqualTo(_game.World.GetHeight(place.x, place.z)).Within(0.02f));
                    Assert.That(Vector2.Distance(new Vector2(place.x, place.z), cow.position), Is.LessThan(1f));
                }
            }
            Assert.That(walked, Is.True);
        }

        [UnityTest]
        public IEnumerator ClickingACow_ShowsItsCard_AndPauseStopsTime()
        {
            yield return LoadPen();
            yield return PlaceThreeCows();
            yield return Tap(_keyboard.spaceKey);
            Assert.That(_game.Clock.Speed, Is.Zero);
            double hours = _game.Clock.Hours;
            Animal cow = _game.Animals.Animals[1];
            Vector2 position = cow.position;
            yield return new WaitForFixedUpdate();
            yield return Click(position.x, position.y);
            Assert.That(_game.AnimalTool.SelectedId, Is.EqualTo(cow.id));
            yield return new WaitForSecondsRealtime(0.4f);
            VisualElement root = _game.AnimalPanel.GetComponent<UIDocument>().rootVisualElement;
            Assert.That(root.Q<Label>("animal-name").text, Is.EqualTo(cow.name));
            Assert.That(root.Q("animal").ClassListContains("hidden"), Is.False);
            Assert.That(_game.Clock.Hours, Is.EqualTo(hours));
            Assert.That(cow.position, Is.EqualTo(position));

            yield return Tap(_keyboard.spaceKey);
            Assert.That(_game.Clock.Speed, Is.EqualTo(1f));
            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.AnimalTool.SelectedId, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Feeder_ShowsItsContentAndCanBeRefilled()
        {
            yield return LoadPen();
            int feeder = _game.Construction.State.Records.First(r => r.definition == "feeder").id;
            _game.Animals.Facilities.Consume(feeder, 30f);
            yield return Click(64f, -28f);
            Assert.That(_game.Tool.SelectedId, Is.EqualTo(feeder));
            Assert.That(_game.BuildPanel.GetComponent<UIDocument>().rootVisualElement.Q<Label>("selection-info").text, Does.Contain("10 de 40 kg"));
            yield return PressButton(_game.BuildPanel, "refill");
            Assert.That(_game.Animals.Facilities.AmountIn(feeder), Is.EqualTo(40f));
        }

        [UnityTest]
        public IEnumerator FarCows_HaveNoBodyButKeepLiving()
        {
            yield return LoadPen();
            yield return PlaceThreeCows();
            Look(-450f, 450f, 60f);
            yield return Frames(3);
            Assert.That(_game.HerdView.VisibleBodies, Is.Zero);
            Assert.That(_game.Animals.Animals.All(a => a.Level == DetailLevel.Far), Is.True);
            float milk = _game.Animals.Animals.Sum(a => a.vitals.product);
            _game.Clock.SetSpeed(3f);
            yield return new WaitForSeconds(3f);
            Assert.That(_game.Animals.Animals.Sum(a => a.vitals.product), Is.GreaterThan(milk));
            Look(70f, -34f, 60f);
            yield return Frames(3);
            Assert.That(_game.HerdView.VisibleBodies, Is.EqualTo(3));
        }

        /// <summary>Un solo píxel infinito basta para que el resplandor lo convierta en un destello de toda la pantalla.</summary>
        [UnityTest]
        public IEnumerator Cows_NeverProduceFlashes()
        {
            const int width = 480, height = 270, frames = 360;
            yield return LoadPen();
            yield return PlaceThreeCows();
            var camera = _game.CameraRig.GetComponent<Camera>();
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat) { antiAliasing = 4 };
            var image = new Texture2D(width, height, TextureFormat.RGBAFloat, false);
            // Sin posprocesado: interesa el valor real de cada píxel, antes de que el resplandor lo extienda.
            camera.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            camera.targetTexture = target;
            try
            {
                for (int i = 0; i < frames; i++)
                {
                    Animal cow = _game.Animals.Animals[i / 40 % 3];
                    Rig.SetTarget(new CameraRigState { Focus = new Vector3(cow.position.x, 0f, cow.position.y), Yaw = i * 3.7f, Pitch = 12f + i / 90 * 14f, Distance = i / 60 % 2 == 0 ? 8f : 20f });
                    Rig.Snap();
                    yield return null;
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    foreach (Vector4 pixel in image.GetPixelData<Vector4>(0))
                    {
                        // Escrita así, la comparación también falla con valores no numéricos.
                        bool sane = pixel.x < 4f && pixel.y < 4f && pixel.z < 4f && pixel.x > -0.01f && pixel.y > -0.01f && pixel.z > -0.01f;
                        if (!sane)
                            Assert.Fail($"Píxel fuera de rango en el fotograma {i}: {pixel}");
                    }
                }
            }
            finally
            {
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.Destroy(target);
                Object.Destroy(image);
            }
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_BringsTheCowsBack()
        {
            yield return LoadPen();
            yield return PlaceThreeCows();
            string[] names = _game.Animals.Animals.Select(a => a.name).ToArray();
            yield return Tap(_keyboard.f5Key);
            _game.Animals.Restore(new HerdSnapshot());
            Assert.That(_game.Animals.Animals, Is.Empty);
            yield return Tap(_keyboard.f9Key);
            yield return Frames(2);
            Assert.That(_game.Animals.Animals.Select(a => a.name), Is.EqualTo(names));
            Assert.That(_game.HerdView.VisibleBodies, Is.EqualTo(3));
        }
    }
}
