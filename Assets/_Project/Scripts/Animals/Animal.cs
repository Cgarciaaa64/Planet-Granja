using System;
using System.Collections.Generic;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    public enum Activity
    {
        Standing,
        Walking,
        Grazing,
        Eating,
        Drinking,
        Lying,
    }

    /// <summary>Con cuánto detalle se calcula un animal ahora mismo.</summary>
    public enum DetailLevel
    {
        Near,
        Medium,
        Far,
    }

    /// <summary>Un animal como dato puro. Lo público se guarda; lo interno se reconstruye al cargar.</summary>
    [Serializable]
    public sealed class Animal
    {
        public int id;
        public string species;
        public string name;
        public bool female = true;
        public float ageDays;
        public float weight;
        public int coatSeed;
        public Vector2 position;
        /// <summary>Grados alrededor del eje Y; 0 mira a +Z.</summary>
        public float heading;
        public Vitals vitals;
        public uint random;

        [NonSerialized] internal SpeciesDefinition Definition;
        [NonSerialized] internal readonly List<Vector2> Path = new List<Vector2>();
        [NonSerialized] internal Activity Next;
        [NonSerialized] internal float Remaining, NextDuration, TargetHeading, Waited, IgnoreOthersFor, Pending;
        [NonSerialized] internal int PathIndex, PathVersion;
        [NonSerialized] internal FacilitySlot Slot;
        [NonSerialized] internal double RetryFacilityAt;

        public Activity Activity { get; internal set; }
        public DetailLevel Level { get; internal set; }
        /// <summary>Velocidad real en m/s; la usa la animación.</summary>
        public float Speed { get; internal set; }

        /// <summary>Azar propio de cada animal: no depende del orden en que se calculen ni de los fotogramas.</summary>
        internal float NextRandom()
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return (random >> 8) * (1f / 16777216f);
        }

        internal float NextRandom(float min, float max) => min + (max - min) * NextRandom();
    }

    [Serializable]
    public sealed class HerdSnapshot
    {
        public int nextId = 1;
        public Animal[] animals = Array.Empty<Animal>();
        public FacilityAmount[] facilities = Array.Empty<FacilityAmount>();
    }
}
