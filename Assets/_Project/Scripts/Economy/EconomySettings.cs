using UnityEngine;

namespace ImperioAnimal.Economy
{
    /// <summary>Números que equilibran la economía. Los precios de cada pieza o especie están en su ficha.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Economía")]
    public sealed class EconomySettings : ScriptableObject
    {
        [Tooltip("Todos los recursos del juego, en el orden en que se muestran.")]
        public ResourceDefinition[] resources = System.Array.Empty<ResourceDefinition>();

        [Header("Comienzo")]
        public float startingMoney = 1500f;

        [Header("Tienda")]
        [Range(0f, 24f)] public float opensAt = 9f;
        [Range(0f, 24f)] public float closesAt = 20f;
        [Tooltip("Clientela adicional de cada tienda a partir de la primera: comparten el mismo pueblo.")]
        [Range(0f, 1f)] public float extraShopShare = 0.35f;
        [Tooltip("Límites del precio de venta, respecto al habitual de cada producto.")]
        public Vector2 shopPriceRange = new Vector2(0.25f, 2.75f);

        [Header("Gastos")]
        [Tooltip("€ por cada mil litros de agua del grifo.")]
        public float waterPerThousandLiters = 2.5f;
    }
}
