using UnityEngine;

namespace ImperioAnimal.World
{
    /// <summary>Parámetros de los que nace el mundo. Tras cambiarlos hay que regenerarlo desde el menú del editor.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Definición de mundo")]
    public sealed class WorldDefinition : ScriptableObject
    {
        [Header("Teselas")]
        public int seed = 20261;
        [Min(1)] public int tilesPerSide = 3;
        [Min(64f)] public float tileSize = 512f;
        [Min(50f)] public float maxHeight = 320f;

        [Header("Zona jugable")]
        [Tooltip("Lado del cuadrado central que recorre la cámara. El resto es paisaje de fondo.")]
        [Min(100f)] public float playableSize = 1000f;
        [Tooltip("Pradera llana donde empieza la granja.")]
        public Vector2 meadowCenter = new Vector2(70f, -40f);
        public float meadowRadius = 150f;

        [Header("Agua")]
        public float waterLevel = 12f;
        public float riverX = -230f;
        public float riverHalfWidth = 13f;
        public Vector2 lakeCenter = new Vector2(-190f, 190f);
        public Vector2 lakeRadius = new Vector2(125f, 90f);

        public float WorldSize => tilesPerSide * tileSize;
        public Rect PlayableArea => new Rect(-playableSize * 0.5f, -playableSize * 0.5f, playableSize, playableSize);

        /// <summary>Esquina inferior de una tesela. El mundo está centrado en el origen.</summary>
        public Vector3 GetTileOrigin(int tileX, int tileZ) =>
            new Vector3(tileX * tileSize - WorldSize * 0.5f, 0f, tileZ * tileSize - WorldSize * 0.5f);
    }
}
