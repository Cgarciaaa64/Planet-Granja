using System;
using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>Una pieza construida, como dato puro: es lo que se guarda en la partida.</summary>
    [Serializable]
    public struct PlacedRecord
    {
        public int id;
        public string definition;
        /// <summary>Objetos: posición. Vallas y caminos: principio del tramo.</summary>
        public Vector3 start;
        /// <summary>Vallas y caminos: final del tramo.</summary>
        public Vector3 end;
        public float yaw;
        /// <summary>Puertas: abierta.</summary>
        public bool open;

        public float Length => new Vector2(end.x - start.x, end.z - start.z).magnitude;
    }

    /// <summary>Todo lo construido y la vegetación retirada, listo para guardar.</summary>
    [Serializable]
    public sealed class ConstructionSnapshot
    {
        public int nextId = 1;
        public PlacedRecord[] records = Array.Empty<PlacedRecord>();
        public int[] removedVegetation = Array.Empty<int>();
    }

    /// <summary>
    /// Cambio atómico y reversible. Colocar, eliminar, mover y abrir puertas son combinaciones de
    /// «quitar unas piezas, añadir otras y retirar vegetación», así que un solo tipo cubre todo el historial.
    /// </summary>
    public sealed class ConstructionChange
    {
        public PlacedRecord[] Removed = Array.Empty<PlacedRecord>();
        public PlacedRecord[] Added = Array.Empty<PlacedRecord>();
        public int[] ClearedVegetation = Array.Empty<int>();
        public int[] RestoredVegetation = Array.Empty<int>();
        /// <summary>Céntimos que cobra (negativo) o devuelve (positivo).</summary>
        public long Money;

        public ConstructionChange Inverse() => new ConstructionChange
        {
            Removed = Added,
            Added = Removed,
            ClearedVegetation = RestoredVegetation,
            RestoredVegetation = ClearedVegetation,
            Money = -Money,
        };
    }
}
