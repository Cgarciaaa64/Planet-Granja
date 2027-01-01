using System;
using System.IO;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using ImperioAnimal.Economy;
using UnityEngine;

namespace ImperioAnimal.Game
{
    /// <summary>Contenido de una partida guardada. Cada fase añadirá aquí su parte.</summary>
    [Serializable]
    public sealed class GameSave
    {
        public const int CurrentVersion = 3;

        public int version = CurrentVersion;
        /// <summary>Mundo al que pertenece: los árboles retirados solo tienen sentido en él.</summary>
        public string world;
        public ConstructionSnapshot construction;
        /// <summary>Desde la versión 2. En partidas anteriores no hay animales.</summary>
        public HerdSnapshot herd = new HerdSnapshot();
        public double hours;
        /// <summary>Desde la versión 3.</summary>
        public BusinessSnapshot business = new BusinessSnapshot();
    }

    /// <summary>Lee y escribe partidas en disco.</summary>
    public static class SaveFile
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "Partidas", "partida.json");

        public static void Write(string path, GameSave save)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Se escribe aparte y se sustituye al final: un corte a medias no estropea la partida anterior.
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(save, true));
            if (File.Exists(path))
                File.Replace(temporary, path, path + ".bak");
            else
                File.Move(temporary, path);
        }

        public static bool TryRead(string path, string world, out GameSave save, out string error)
        {
            save = null;
            error = null;
            if (!File.Exists(path))
            {
                error = "No hay ninguna partida guardada";
                return false;
            }
            try
            {
                save = JsonUtility.FromJson<GameSave>(File.ReadAllText(path));
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogException(exception);
            }
            if (save?.construction?.records == null || save.construction.removedVegetation == null)
                error = "La partida guardada está dañada";
            else if (save.version > GameSave.CurrentVersion)
                error = "La partida es de una versión más nueva del juego";
            else if (save.world != world)
                error = "La partida pertenece a otro mundo";
            return error == null;
        }
    }
}
