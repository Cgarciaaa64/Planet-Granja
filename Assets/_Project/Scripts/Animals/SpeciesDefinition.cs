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
        [Tooltip("Veterinario y cuidados, por animal y día.")]
        [Min(0f)] public float dailyCare = 2f;

        [Header("Modelo")]
        public GameObject prefab;
        [Tooltip("Mallas fijas para verla a lo lejos: de pie, pastando y tumbada.")]
        public Mesh farStanding;
        public Mesh farGrazing;
        public Mesh farLying;
        public Material material;

        [Header("Cuerpo")]
        public Vector2 adultWeight = new Vector2(580f, 680f);
        [Tooltip("Metros por segundo.")]
        public float walkSpeed = 0.95f;
        public float turnSpeed = 75f;

        [Header("Alimentación")]
        public float foodLoss = 0.055f;
        public float grazeGain = 0.28f;
        public float feederGain = 1.1f;
        [Tooltip("Kilos de forraje para pasar de hambrienta a llena.")]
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
        [Tooltip("Litros por hora con la vaca bien alimentada.")]
        public float milkPerHour = 1.15f;
        public float milkCapacity = 16f;
    }
}
