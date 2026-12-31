using System.Collections;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

namespace ImperioAnimal.Tests.PlayMode
{
    /// <summary>Carga la escena real y la maneja con teclado y ratón simulados.</summary>
    public abstract class GameSceneFixture : InputTestFixture
    {
        protected Keyboard _keyboard;
        protected Mouse _mouse;
        protected GameBootstrap _game;

        protected CameraRig Rig => _game.CameraRig.Rig;

        protected IEnumerator LoadWorld()
        {
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            Set(_mouse.position, new Vector2(Screen.width * 0.5f, Screen.height * 0.6f));
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<GameBootstrap>();
            Assert.That(_game, Is.Not.Null);
        }

        // Los eventos se encolan y los procesa el siguiente fotograma, igual que con un dispositivo real.
        protected static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        protected IEnumerator Tap(ButtonControl button)
        {
            Press(button, queueEventOnly: true);
            yield return Frames(2);
            Release(button, queueEventOnly: true);
            yield return Frames(2);
        }
    }
}
