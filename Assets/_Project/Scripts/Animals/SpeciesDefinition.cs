using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>
    /// Todo lo que distingue a una especie. Las necesidades van de 0 (vacía) a 1 (satisfecha) y los ritmos
    /// son por hora de juego. Una especie nueva es una ficha nueva, no una clase nueva.
    /// </summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Especie")]
    public sealed class SpeciesDefinition : ScriptableObject
    {
        [Tooltip("Identificador que se guarda en las partidas. No debe cambiar nunca.")]
        public string id;
        public string displayName;
        public string breed;
        public Texture2D icon;
        public string[] names = System.Array.Empty<string>();

        [Header("Economía (€)")]
        [Tooltip("Animales que se entregan gratis al empezar.")]
        [Min(0)] public int starterCount = 3;
        [Min(1)] public int maxOwned = 40;
        [Min(0f)] public float price = 480f;
        [Tooltip("Parte del precio que se obtiene al vender un animal sano.")]
        [Range(0f, 1f)] public float resaleShare = 0.6f;
        [Tooltip("Si es mayor que cero, se vende por su peso en lugar de por una parte del precio de compra.")]
        [Min(0f)] public float pricePerKilo;
        [Tooltip("Veterinario y cuidados, por animal y día.")]
        [Min(0f)] public float dailyCare = 2f;

        [Header("Nombres según sexo y edad")]
        public string maleName;
        public string youngName;
        public string[] maleNames = System.Array.Empty<string>();

        [Header("Cría")]
        [Tooltip("Días hasta ser adulto. 0 = esta especie no cría.")]
        [Min(0f)] public float maturityDays;
        [Tooltip("Días desde el cortejo hasta el parto.")]
        [Min(0.1f)] public float gestationDays = 3f;
        [Tooltip("Días de descanso tras parir antes de poder criar otra vez.")]
        [Min(0f)] public float recoveryDays = 2f;
        public Vector2Int litter = Vector2Int.one;
        [Tooltip("Precio del premio que hace que una hembra busque pareja (€).")]
        [Min(0f)] public float breedingCost;
        [Tooltip("Tamaño al nacer respecto al adulto.")]
        [Range(0.05f, 1f)] public float birthScale = 0.42f;
        [Tooltip("Peso al nacer de las especies que engordan.")]
        [Min(0f)] public float birthWeight = 4f;
        [Tooltip("Las crías maman de su madre.")]
        public bool nurses = true;
        [Tooltip("Del centro del cuerpo al hocico: a esa distancia se saludan dos animales.")]
        [Min(0.05f)] public float noseReach = 1.7f;
        [Range(0.5f, 1.5f)] public float maleScale = 1f;
        [Tooltip("Los machos también dan el producto, como la lana.")]
        public bool maleProduces;

        /// <summary>A partir de este crecimiento se usa el modelo adulto, aunque todavía pequeño.</summary>
        public const float GrownLook = 0.7f;

        /// <summary>Aspecto distinto del de la hembra adulta. Sin prefab, se usa el de ella.</summary>
        [System.Serializable]
        public struct Model
        {
            public GameObject prefab;
            public Material material;
            [Tooltip("Mallas fijas para verlo a lo lejos: de pie, pastando y tumbado.")]
            public Mesh farStanding, farGrazing, farLying;
        }

        [Header("Otros modelos (vacío = el de la hembra)")]
        public Model maleModel;
        public Model youngModel;

        public Model ModelFor(bool female, float growth)
        {
            if (growth < GrownLook && youngModel.prefab != null)
                return youngModel;
            if (!female && maleModel.prefab != null)
                return maleModel;
            return new Model { prefab = prefab, material = material, farStanding = farStanding, farGrazing = farGrazing, farLying = farLying };
        }

        /// <summary>«Vaca», «Toro» o «Ternero».</summary>
        public string LabelFor(bool female, bool adult) =>
            !adult && !string.IsNullOrEmpty(youngName) ? youngName : !female && !string.IsNullOrEmpty(maleName) ? maleName : displayName;

        [Header("Modelo")]
        public GameObject prefab;
        [Tooltip("Mallas fijas para verla a lo lejos: de pie, pastando y tumbada.")]
        public Mesh farStanding;
        public Mesh farGrazing;
        public Mesh farLying;
        public Material material;

        [Header("Cuerpo")]
        public Vector2 adultWeight = new Vector2(580f, 680f);
        [Tooltip("Kilos al día que engorda bien alimentada, hasta su peso máximo. 0 = ya es adulta.")]
        [Min(0f)] public float growthPerDay;
        [Tooltip("Solo si engorda: peso al comprarla.")]
        public Vector2 startWeight;
        [Tooltip("Peso al que el modelo tiene escala 1. 0 = el tamaño no depende del peso.")]
        [Min(0f)] public float modelWeight;
        [Tooltip("Espacio que ocupa: media longitud del cuerpo, en metros.")]
        [Min(0.1f)] public float bodyRadius = 1.3f;
        [Tooltip("Del centro del animal al borde del comedero cuando come.")]
        [Min(0.1f)] public float reach = 1.2f;
        [Tooltip("Borde más alto del que puede comer o beber.")]
        [Min(0.1f)] public float muzzleHeight = 1.2f;
        [Tooltip("Metros por segundo.")]
        public float walkSpeed = 0.95f;
        public float turnSpeed = 75f;

        [Header("Alimentación")]
        [Tooltip("Recurso que come del comedero.")]
        public string feed = "hay";
        public float foodLoss = 0.055f;
        public float grazeGain = 0.28f;
        public float feederGain = 1.1f;
        [Tooltip("Kilos de alimento para pasar de hambrienta a llena.")]
        public float foodCapacity = 14f;
        [Range(0f, 1f)] public float seekFoodBelow = 0.55f;

        [Header("Agua")]
        public float waterLoss = 0.075f;
        public float drinkGain = 3.2f;
        [Tooltip("Litros para pasar de sedienta a saciada.")]
        public float waterCapacity = 60f;
        [Range(0f, 1f)] public float seekWaterBelow = 0.5f;

        [Header("Descanso")]
        public float energyLoss = 0.06f;
        public float walkEnergyLoss = 0.11f;
        public float restGain = 0.24f;
        [Range(0f, 1f)] public float seekRestBelow = 0.35f;

        [Header("Salud")]
        [Tooltip("Pérdida por hora mientras el hambre o la sed están a cero.")]
        public float healthLoss = 0.05f;
        public float healthGain = 0.03f;

        [Header("Producción")]
        [Tooltip("Recurso que produce; vacío si se cría para vender.")]
        public string product = "milk";
        [Tooltip("Lo que se hace para recogerlo: Ordeñar, Esquilar…")]
        public string harvestVerb = "Ordeñar";
        [Tooltip("Cómo se llama lo que se acumula en el animal.")]
        public string productLabel = "Leche en la ubre";
        [Tooltip("Cantidad mínima para poder recogerlo.")]
        [Min(0f)] public float minHarvest = 0.5f;
        [Tooltip("Se recoge por unidades enteras, como los huevos.")]
        public bool countable;
        [Tooltip("El modelo adelgaza al recoger el producto, como una oveja esquilada.")]
        public bool productIsVisible;
        [Tooltip("Avisar cuando no pueda producir más.")]
        public bool warnWhenFull = true;
        [Tooltip("Cantidad por hora con el animal bien alimentado.")]
        public float productPerHour = 1.15f;
        public float productCapacity = 16f;
    }
}
