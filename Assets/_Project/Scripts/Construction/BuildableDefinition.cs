using UnityEngine;

namespace ImperioAnimal.Construction
{
    public enum BuildableKind
    {
        Object,
        Fence,
        /// <summary>Sustituye a un tramo de valla ya construido.</summary>
        Gate,
        Path,
    }

    /// <summary>Para qué le sirve a un animal.</summary>
    public enum FacilityKind
    {
        None,
        Feeder,
        Drinker,
        Shelter,
    }

    public enum BuildableCategory
    {
        Buildings,
        Equipment,
        Fences,
        Paths,
    }

    /// <summary>Todo lo que hay que saber de una pieza construible. Añadir una nueva no requiere código.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Pieza construible")]
    public sealed class BuildableDefinition : ScriptableObject
    {
        [Tooltip("Identificador que se guarda en las partidas. No debe cambiar nunca.")]
        public string id;
        public string displayName;
        public BuildableKind kind;
        public BuildableCategory category;
        public Texture2D icon;

        [Tooltip("Modelo. En las vallas y puertas debe llevar LinearPanel.")]
        public GameObject prefab;
        [Tooltip("Solo caminos.")]
        public Material pathMaterial;

        [Header("Huella (m)")]
        [Tooltip("Objetos: ancho (X) y fondo (Z).")]
        public Vector2 footprint = Vector2.one;
        [Tooltip("Vallas y caminos: grosor o anchura.")]
        [Min(0.05f)] public float width = 0.2f;
        [Tooltip("Vallas y caminos: longitud ideal de cada tramo.")]
        [Min(0.5f)] public float sectionLength = 3f;

        [Header("Colocación")]
        [Tooltip("Objetos: desnivel máximo del terreno bajo la huella.")]
        [Min(0f)] public float maxHeightDifference = 1f;
        [Tooltip("Vegetación que se retira alrededor de la huella.")]
        [Min(0f)] public float clearMargin = 0.5f;

        [Header("Economía (€)")]
        [Tooltip("Por pieza; en vallas y caminos, por tramo.")]
        [Min(0f)] public float cost;
        [Min(0f)] public float dailyUpkeep;
        [Tooltip("Identificadores de los recursos que almacena, separados por comas.")]
        public string storedResource;
        [Min(0f)] public float storageCapacity;
        [Tooltip("Vende leche al público.")]
        public bool isShop;

        [Header("Animales")]
        public FacilityKind facility;
        [Tooltip("Recurso que se sirve en un comedero.")]
        public string content;
        [Tooltip("Altura del borde: decide qué animales alcanzan.")]
        [Min(0f)] public float rimHeight;
        [Tooltip("Separación entre puestos, en metros. 0 = la normal para animales grandes.")]
        [Min(0f)] public float slotSpacing;
        [Tooltip("Solo refugios: tamaño máximo de animal que entra. 0 = cualquiera.")]
        [Min(0f)] public float maxBodyRadius;
        [Tooltip("Kilos de forraje o litros de agua que caben.")]
        [Min(0f)] public float capacity;
        [Tooltip("Muros que cortan el paso, en metros desde el centro. Sin muros, toda la huella es un obstáculo.")]
        public Rect[] walls = System.Array.Empty<Rect>();

        public bool IsLinear => kind != BuildableKind.Object;
        public bool IsFenceLike => kind == BuildableKind.Fence || kind == BuildableKind.Gate;
        public bool CoversGround => kind == BuildableKind.Object || kind == BuildableKind.Path;
    }
}
