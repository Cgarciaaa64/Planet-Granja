using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ImperioAnimal.CameraSystem;
using ImperioAnimal.Game;
using UnityEngine;

namespace ImperioAnimal.Diagnostics
{
    /// <summary>
    /// Recorrido automático para comprobar imagen y rendimiento en el juego compilado.
    /// Solo actúa si se inicia con <c>-ia-tour "carpeta"</c>; guarda capturas y un informe, y cierra el juego.
    /// </summary>
    public sealed class CaptureTour : MonoBehaviour
    {
        const string Argument = "-ia-tour";
        const string FarmArgument = "-ia-farm"; // Opcional: construye una granja de muestra y la recorre.
        const string StopsArgument = "-ia-stops"; // Opcional: cuántas paradas hacer.
        const int WarmupFrames = 60;
        const float SampleSeconds = 3f;

        [Serializable]
        struct Stop
        {
            public string name;
            public Vector2 focus;
            public float yaw, pitch, distance;
        }

        [SerializeField] GameBootstrap game;

        [SerializeField] Stop[] stops =
        {
            new Stop { name = "01_inicio", focus = new Vector2(70f, -40f), yaw = -38f, pitch = 21f, distance = 130f },
            new Stop { name = "02_cerca", focus = new Vector2(80f, -20f), yaw = 25f, pitch = 14f, distance = 16f },
            new Stop { name = "03_lago", focus = new Vector2(-130f, 150f), yaw = -50f, pitch = 20f, distance = 95f },
            new Stop { name = "04_rio", focus = new Vector2(-250f, -120f), yaw = 160f, pitch = 28f, distance = 90f },
            new Stop { name = "05_bosque", focus = new Vector2(-95f, 70f), yaw = 60f, pitch = 25f, distance = 60f },
            new Stop { name = "06_aerea", focus = new Vector2(0f, 0f), yaw = 0f, pitch = 62f, distance = 420f },
            new Stop { name = "07_montana", focus = new Vector2(200f, 350f), yaw = 20f, pitch = 12f, distance = 160f },
        };

        static readonly Stop[] FarmStops =
        {
            new Stop { name = "11_granja", focus = new Vector2(70f, -38f), yaw = -30f, pitch = 27f, distance = 75f },
            new Stop { name = "12_corral", focus = new Vector2(76f, -30f), yaw = 28f, pitch = 20f, distance = 26f },
            new Stop { name = "13_establo", focus = new Vector2(50f, -22f), yaw = 25f, pitch = 14f, distance = 24f },
            new Stop { name = "14_granero", focus = new Vector2(52f, -58f), yaw = 215f, pitch = 14f, distance = 26f },
            new Stop { name = "145_animales", focus = new Vector2(82f, -69f), yaw = 15f, pitch = 17f, distance = 17f },
            new Stop { name = "15_panel", focus = new Vector2(70f, -38f), yaw = 40f, pitch = 35f, distance = 60f },
        };

        CameraRigController CameraRig => game.CameraRig;

        public void Configure(GameBootstrap bootstrap) => game = bootstrap;

        void Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, FarmArgument) >= 0)
                stops = FarmStops;
            int index = Array.IndexOf(args, Argument);
            if (index >= 0 && index + 1 < args.Length)
            {
                int limit = Array.IndexOf(args, StopsArgument);
                int count = limit >= 0 && limit + 1 < args.Length ? int.Parse(args[limit + 1]) : stops.Length;
                StartCoroutine(Run(args[index + 1], Mathf.Clamp(count, 1, stops.Length)));
            }
        }

        IEnumerator Run(string folder, int count)
        {
            Directory.CreateDirectory(folder);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            yield return null;
            CameraRig.InputBlocked = true;

            var report = new StringBuilder();
            if (stops == FarmStops)
            {
                game.Business.Ledger.Record(5000000, Economy.MoneyCategory.Construction);
                report.AppendLine(SampleFarm.Build(game.Construction, game.Animals));
            }
            report.AppendLine($"{SystemInfo.graphicsDeviceName} | {SystemInfo.processorType} | {Screen.width}x{Screen.height}");
            for (int s = 0; s < count; s++)
            {
                Stop stop = stops[s];
                if (stop.name == "15_panel")
                {
                    game.BuildPanel.SetOpen(true);
                    game.EconomyPanel.SetOpen(true);
                }
                CameraRig.Rig.SetTarget(new CameraRigState
                {
                    Focus = new Vector3(stop.focus.x, 0f, stop.focus.y),
                    Yaw = stop.yaw,
                    Pitch = stop.pitch,
                    Distance = stop.distance,
                });
                CameraRig.Rig.Snap();
                for (int i = 0; i < WarmupFrames; i++)
                    yield return null;

                var frames = new List<float>();
                float end = Time.realtimeSinceStartup + SampleSeconds;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    frames.Add(Time.unscaledDeltaTime * 1000f);
                }
                frames.Sort();
                float sum = 0f;
                foreach (float ms in frames)
                    sum += ms;
                float average = sum / frames.Count;
                float p99 = frames[Mathf.Min(frames.Count - 1, (int)(frames.Count * 0.99f))];
                report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}: {1:F1} fps de media ({2:F2} ms), p99 {3:F2} ms", stop.name, 1000f / average, average, p99));

                ScreenCapture.CaptureScreenshot(Path.Combine(folder, stop.name + ".png"));
                yield return null;
                yield return null;
            }
            File.WriteAllText(Path.Combine(folder, "informe.txt"), report.ToString());
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
