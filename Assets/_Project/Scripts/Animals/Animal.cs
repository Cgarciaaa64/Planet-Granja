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
        /// <summary>Saludo de una pareja antes de criar.</summary>
        Courting,
        /// <summary>Una cría mama de su madre.</summary>
        Nursing,
    }

    /// <summary>Por qué no se le puede dar ahora el premio de cría.</summary>
    public enum BreedingIssue
    {
        None,
        NotPossible,
        TooYoung,
        AlreadyLooking,
        Pregnant,
        Resting,
        Weak,
        NoMale,
        HerdFull,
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
        /// <summary>Ha recibido el premio y busca pareja.</summary>
        public bool inSeason;
        /// <summary>Días que faltan para el parto; 0 si no está preñada.</summary>
        public float gestationLeft;
        public int expected;
        /// <summary>Días de descanso que le quedan tras el último parto.</summary>
        public float restLeft;
        /// <summary>Padre de las crías en camino.</summary>
        public int mate;
        public int mother;
        public int father;

        [NonSerialized] internal SpeciesDefinition Definition;
        [NonSerialized] internal readonly List<Vector2> Path = new List<Vector2>();
        [NonSerialized] internal Activity Next;
        [NonSerialized] internal float Remaining, NextDuration, TargetHeading, Waited, IgnoreOthersFor, Pending;
        [NonSerialized] internal int PathIndex, PathVersion;
        [NonSerialized] internal FacilitySlot Slot;
        /// <summary>Destino alcanzable del paseo actual; el último paso hasta el comedero va aparte.</summary>
        [NonSerialized] internal Vector2 Goal;
        [NonSerialized] internal double RetryFacilityAt, RetryPartnerAt, RetryNursingAt;
        /// <summary>Pareja con la que está o a la que espera; 0 si ninguna.</summary>
        [NonSerialized] internal int Companion;

        public Activity Activity { get; internal set; }
        public DetailLevel Level { get; internal set; }
        /// <summary>Velocidad real en m/s; la usa la animación.</summary>
        public float Speed { get; internal set; }

        /// <summary>Altura del borde del que come o bebe; 0 si no está en un comedero.</summary>
        public float RimHeight => Slot != null && (Activity == Activity.Eating || Activity == Activity.Drinking) ? Slot.Facility.RimHeight : 0f;

        /// <summary>De 0 a 1: cuánto producto lleva encima. Solo cambia el aspecto si la especie lo muestra.</summary>
        public float ProductLevel => !Definition.productIsVisible ? 1f : IsAdult ? vitals.product / Definition.productCapacity : 0.2f;

        /// <summary>De 0 (recién nacido) a 1 (adulto).</summary>
        public float Growth => Definition.maturityDays <= 0f ? 1f : Mathf.Clamp01(ageDays / Definition.maturityDays);
        public bool IsAdult => Growth >= 1f;
        public bool IsPregnant => gestationLeft > 0f;
        public bool IsNursling => Definition.nurses && Growth < 0.6f;

        /// <summary>Lo busca pero no ha encontrado el modo de llegar hasta un macho.</summary>
        public bool CannotReachMate => inSeason && RetryPartnerAt > 0.0;

        /// <summary>Los machos y las crías no dan producto, salvo que la especie diga otra cosa.</summary>
        public float Productivity => IsAdult && (female || Definition.maleProduces) ? 1f : 0f;

        /// <summary>Tamaño del cuerpo respecto al modelo: crece con la edad o con el peso, según la especie.</summary>
        public float Scale => (Definition.modelWeight > 0f ? Mathf.Pow(weight / Definition.modelWeight, 1f / 3f) : Mathf.Lerp(Definition.birthScale, 1f, Growth)) * (female ? 1f : Definition.maleScale);

        public SpeciesDefinition.Model Model => Definition.ModelFor(female, Growth);

        /// <summary>Peso actual en kilos.</summary>
        public float CurrentWeight => Definition.modelWeight > 0f ? weight : weight * Mathf.Pow(Mathf.Lerp(Definition.birthScale, 1f, Growth), 3f);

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
