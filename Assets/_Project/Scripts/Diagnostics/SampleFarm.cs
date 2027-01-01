using System.Diagnostics;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using UnityEngine;

namespace ImperioAnimal.Diagnostics
{
    /// <summary>Granja de muestra construida con las mismas órdenes que usa el jugador.</summary>
    static class SampleFarm
    {
        public static string Build(ConstructionSession session, AnimalSimulation animals)
        {
            var watch = Stopwatch.StartNew();
            BuildableCatalog c = session.State.Catalog;
            int rejected = 0;
            void Count(PlacementIssue issue) => rejected += issue == PlacementIssue.None ? 0 : 1;
            void Object(string id, float x, float z, float yaw) => Count(session.PlaceObject(c.Get(id), new Vector2(x, z), yaw, out _));
            void Line(string id, params float[] points)
            {
                for (int i = 0; i + 3 < points.Length; i += 2)
                    Count(session.PlaceLine(c.Get(id), new Vector3(points[i], 0f, points[i + 1]), new Vector3(points[i + 2], 0f, points[i + 3])));
            }

            Object("barn", 46f, -58f, 90f);
            Object("stable", 50f, -20f, 180f);
            Object("milk-tank", 51f, -69f, 90f);
            Object("farm-shop", 52f, -32f, 90f);
            Object("shelter", 92f, -14f, 180f);
            Line("fence-wood", 64f, -45f, 100f, -45f, 100f, -9f, 64f, -9f, 64f, -45f);
            Line("fence-wire", 64f, -80f, 100f, -80f, 100f, -54f, 64f, -54f, 64f, -80f);
            Object("feeder", 80f, -24f, 0f);
            Object("feeder", 84f, -24f, 0f);
            Object("drinker", 74f, -36f, 90f);
            Object("drinker", 80f, -66f, 0f);
            Line("path-gravel", 60f, -78f, 60f, -4f);
            Line("path-dirt", 60f, -49.5f, 108f, -49.5f);
            Gate(session, "gate-wood", new Vector2(81f, -45f), true);
            Gate(session, "gate-metal", new Vector2(81f, -54f), false);
            Object("low-feeder", 70f, -64f, 0f);
            Object("low-drinker", 74f, -64f, 0f);
            Object("coop", 95f, -58f, 180f);
            void Herd(string id, int count, float x, float z)
            {
                SpeciesDefinition species = animals.Species.First(s => s.id == id);
                for (int i = 0; i < count; i++)
                    animals.TryAdd(species, new Vector2(x + i % 5 * 3.2f, z + i / 5 * 3f), 150f + i * 70f, out _);
            }
            Herd("cow", 5, 74f, -32f);
            Herd("sheep", 10, 72f, -41f);
            Herd("goat", 5, 83f, -18f);
            Herd("pig", 10, 68f, -76f);
            Herd("hen", 10, 84f, -62f);
            return $"Granja de muestra: {session.State.Count} piezas, {animals.Animals.Count} animales, {rejected} órdenes rechazadas, {watch.Elapsed.TotalMilliseconds:F0} ms";
        }

        static void Gate(ConstructionSession session, string id, Vector2 near, bool open)
        {
            foreach (PlacedRecord record in session.State.Capture().records)
            {
                if (session.State.Catalog.Get(record.definition).kind != BuildableKind.Fence || !session.State.FootprintOf(record).Contains(near, 0.3f))
                    continue;
                session.PlaceGate(session.State.Catalog.Get(id), record.id, out int gate);
                if (open)
                    session.ToggleGate(gate);
                return;
            }
        }
    }
}
