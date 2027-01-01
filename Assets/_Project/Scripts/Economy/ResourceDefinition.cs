using UnityEngine;

namespace ImperioAnimal.Economy
{
    /// <summary>Algo que se almacena, se compra o se vende.</summary>
    [CreateAssetMenu(menuName = "Imperio Animal/Recurso")]
    public sealed class ResourceDefinition : ScriptableObject
    {
        [Tooltip("Identificador que se guarda en las partidas. No debe cambiar nunca.")]
        public string id;
        public string displayName;
        public string unit;
        [Tooltip("Lo que cabe sin construir ningún almacén.")]
        [Min(0f)] public float baseCapacity;
        [Tooltip("Cantidad al empezar una partida.")]
        [Min(0f)] public float startAmount;

        [Header("Precios (€ por unidad; 0 = no se comercia)")]
        [Min(0f)] public float purchasePrice;
        [Min(0f)] public float wholesalePrice;
        [Tooltip("Cuánto sube o baja el precio del mayorista de un día a otro.")]
        [Range(0f, 0.5f)] public float priceSwing;
        [Tooltip("Precio que los clientes de la tienda consideran normal.")]
        [Min(0f)] public float retailPrice;
        [Tooltip("Cantidad al día que compran los clientes de una tienda a precio normal. 0 = no se vende en la tienda.")]
        [Min(0f)] public float shopDemand;

        public bool IsFeed => purchasePrice > 0f;
        public bool IsProduct => wholesalePrice > 0f;
    }
}
