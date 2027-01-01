using UnityEngine;

namespace ImperioAnimal.Economy
{
    /// <summary>Números que equilibran la economía. Los precios de cada pieza o especie están en su ficha.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Economía")]
    public sealed class EconomySettings : ScriptableObject
    {
        public ResourceDefinition milk;
        public ResourceDefinition hay;

        [Header("Comienzo")]
        public float startingMoney = 1500f;

        [Header("Tienda")]
        [Range(0f, 24f)] public float opensAt = 9f;
        [Range(0f, 24f)] public float closesAt = 20f;
        [Tooltip("Litros al día que compran los clientes de una tienda a precio normal.")]
        public float litersPerDay = 75f;
        [Tooltip("Clientela adicional de cada tienda a partir de la primera: comparten el mismo pueblo.")]
        [Range(0f, 1f)] public float extraShopShare = 0.35f;
        public Vector2 shopPriceRange = new Vector2(0.5f, 6f);

        [Header("Gastos")]
        [Tooltip("€ por cada mil litros de agua del grifo.")]
        public float waterPerThousandLiters = 2.5f;
    }
}
