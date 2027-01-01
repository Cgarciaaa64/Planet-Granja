using System.Collections;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace ImperioAnimal.Tests.PlayMode
{
    public sealed class WorldSceneTests : GameSceneFixture
    {
        [UnityTest]
        public IEnumerator Scene_LoadsCompleteWorld()
        {
            yield return LoadWorld();
            WorldRuntime world = _game.World;
            Assert.That(world.TileCount, Is.EqualTo(9));
            Assert.That(Object.FindAnyObjectByType<VegetationSpawner>().SpawnedCount, Is.GreaterThan(1000));

            // Las alturas de la escena coinciden con la función que las generó, también en las juntas.
            var sampler = new TerrainSampler(world.Definition);
            foreach (Vector2 p in new[] { new Vector2(70f, -40f), new Vector2(-255.99f, 100f), new Vector2(256.01f, -300f), new Vector2(-230f, 0f) })
                Assert.That(world.GetHeight(p.x, p.y), Is.EqualTo(sampler.Height(p.x, p.y)).Within(0.35f), p.ToString());
        }

        [UnityTest]
        public IEnumerator Interface_UsesThePrebuiltFont()
        {
            yield return LoadWorld();
            var documents = Object.FindObjectsByType<UIDocument>();
            Assert.That(documents.Length, Is.EqualTo(4));
            foreach (var document in documents)
            {
                document.rootVisualElement.Query<TextElement>().ForEach(text =>
                    Assert.That(text.resolvedStyle.unityFontDefinition.fontAsset?.name, Is.EqualTo("InterfaceFont"), $"{document.name}: «{text.text}»"));
            }
        }

        [UnityTest]
        public IEnumerator Raycast_HitsGroundAndWater()
        {
            yield return LoadWorld();
            WorldRuntime world = _game.World;
            Assert.That(world.TryRaycast(new Ray(new Vector3(70f, 500f, -40f), Vector3.down), 1000f, out Vector3 ground), Is.True);
            Assert.That(ground.y, Is.EqualTo(world.GetHeight(70f, -40f)).Within(0.1f));

            Vector2 lake = world.Definition.lakeCenter;
            Assert.That(world.TryRaycast(new Ray(new Vector3(lake.x, 500f, lake.y), Vector3.down), 1000f, out Vector3 water), Is.True);
            Assert.That(water.y, Is.EqualTo(world.WaterLevel).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator Keyboard_PansRotatesTiltsAndZooms()
        {
            yield return LoadWorld();

            CameraRigState before = Rig.Target;
            Press(_keyboard.wKey, queueEventOnly: true);
            yield return Frames(5);
            Release(_keyboard.wKey, queueEventOnly: true);
            yield return Frames(2);
            Vector3 moved = Rig.Target.Focus - before.Focus;
            Vector3 forward = Quaternion.Euler(0f, before.Yaw, 0f) * Vector3.forward;
            Assert.That(Vector3.Dot(new Vector3(moved.x, 0f, moved.z).normalized, forward), Is.GreaterThan(0.99f));

            before = Rig.Target;
            Press(_keyboard.eKey, queueEventOnly: true);
            yield return Frames(5);
            Release(_keyboard.eKey, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(Rig.Target.Yaw, Is.GreaterThan(before.Yaw));

            before = Rig.Target;
            Press(_keyboard.tKey, queueEventOnly: true);
            yield return Frames(5);
            Release(_keyboard.tKey, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(Rig.Target.Pitch, Is.GreaterThan(before.Pitch));

            before = Rig.Target;
            Press(_keyboard.pageUpKey, queueEventOnly: true);
            yield return Frames(5);
            Release(_keyboard.pageUpKey, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(Rig.Target.Distance, Is.LessThan(before.Distance));

            Press(_keyboard.homeKey, queueEventOnly: true);
            yield return null;
            Release(_keyboard.homeKey, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(Rig.Target.Distance, Is.EqualTo(130f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator Mouse_ZoomsRotatesAndDrags()
        {
            yield return LoadWorld();

            CameraRigState before = Rig.Target;
            Set(_mouse.scroll, new Vector2(0f, 1f), queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(Rig.Target.Distance, Is.LessThan(before.Distance));

            before = Rig.Target;
            Press(_mouse.middleButton, queueEventOnly: true);
            yield return null;
            Move(_mouse.position, _mouse.position.ReadValue() + new Vector2(50f, 0f), new Vector2(50f, 0f), queueEventOnly: true);
            yield return null;
            Release(_mouse.middleButton, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(Rig.Target.Yaw, Is.GreaterThan(before.Yaw + 5f));

            before = Rig.Target;
            Press(_mouse.rightButton, queueEventOnly: true);
            yield return null;
            Move(_mouse.position, _mouse.position.ReadValue() + new Vector2(0f, -60f), new Vector2(0f, -60f), queueEventOnly: true);
            yield return null;
            Release(_mouse.rightButton, queueEventOnly: true);
            yield return Frames(2);
            Vector3 forward = Quaternion.Euler(0f, before.Yaw, 0f) * Vector3.forward;
            Assert.That(Vector3.Dot(Rig.Target.Focus - before.Focus, forward), Is.GreaterThan(0.5f), "Arrastrar hacia abajo acerca lo que está delante");
        }

        [UnityTest]
        public IEnumerator Controls_AreOnlyInsideTheMenu()
        {
            yield return LoadWorld();
            VisualElement root = _game.Menu.GetComponent<UIDocument>().rootVisualElement;
            VisualElement menu = root.Q("menu"), main = root.Q("main"), controls = root.Q("controls");
            Assert.That(menu.ClassListContains("hidden"), Is.True, "Nada en pantalla al empezar");

            string[] order = main.Query<Button>().ToList().ConvertAll(b => b.name).ToArray();
            Assert.That(System.Array.IndexOf(order, "open-controls"), Is.EqualTo(System.Array.IndexOf(order, "resume") + 1));
            Assert.That(System.Array.IndexOf(order, "save"), Is.EqualTo(System.Array.IndexOf(order, "open-controls") + 1));

            yield return Tap(_keyboard.escapeKey);
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = root.Q<Button>("open-controls");
                root.Q<Button>("open-controls").SendEvent(submit);
            }
            yield return Frames(2);
            Assert.That(_game.Menu.AreControlsOpen, Is.True);
            Assert.That(main.ClassListContains("hidden") && !controls.ClassListContains("hidden"), Is.True);
            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.Menu.AreControlsOpen, Is.False);
            Assert.That(_game.Menu.IsMenuOpen, Is.True, "Esc vuelve primero al menú");
            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.Menu.IsMenuOpen, Is.False);

            yield return Tap(_keyboard.f1Key);
            Assert.That(_game.Menu.AreControlsOpen, Is.True, "F1 las abre directamente");
            yield return Tap(_keyboard.f1Key);
            Assert.That(_game.Menu.IsMenuOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Menu_BlocksCamera()
        {
            yield return LoadWorld();

            Press(_keyboard.escapeKey, queueEventOnly: true);
            yield return null;
            Release(_keyboard.escapeKey, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(_game.Menu.IsMenuOpen, Is.True);

            CameraRigState before = Rig.Target;
            Press(_keyboard.wKey, queueEventOnly: true);
            yield return Frames(5);
            Release(_keyboard.wKey, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(Rig.Target.Focus, Is.EqualTo(before.Focus));

            Press(_keyboard.escapeKey, queueEventOnly: true);
            yield return null;
            Release(_keyboard.escapeKey, queueEventOnly: true);
            yield return Frames(2);
            Assert.That(_game.CameraRig.InputBlocked, Is.False);
        }

        [UnityTest]
        public IEnumerator Camera_StaysAboveSurfaceAcrossTheMap()
        {
            yield return LoadWorld();
            for (int i = 0; i < 60; i++)
            {
                Rig.SetTarget(new CameraRigState
                {
                    Focus = new Vector3(-480f + i * 16f, 0f, Mathf.Sin(i * 0.7f) * 480f),
                    Yaw = i * 37f,
                    Pitch = 10f,
                    Distance = 20f + i * 6f,
                });
                Rig.Snap();
                yield return null;
                Vector3 position = _game.CameraRig.transform.position;
                float surface = Mathf.Max(_game.World.GetHeight(position.x, position.z), _game.World.WaterLevel);
                Assert.That(position.y, Is.GreaterThan(surface + 1.5f), $"Paso {i}");
            }
        }
    }
}
