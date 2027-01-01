using System;
using System.Collections.Generic;
using UnityEngine;

namespace ImperioAnimal.Economy
{
    [Serializable]
    public struct StoredAmount
    {
        public string resource;
        public float amount;
    }

    /// <summary>Recursos almacenados en la granja, cada uno con su límite.</summary>
    public sealed class Inventory
    {
        readonly Dictionary<string, float> _amounts = new Dictionary<string, float>();
        readonly Dictionary<string, float> _capacities = new Dictionary<string, float>();

        public event Action Changed;

        public float AmountOf(ResourceDefinition resource) => _amounts.TryGetValue(resource.id, out float amount) ? amount : 0f;
        public float CapacityOf(ResourceDefinition resource) => _capacities.TryGetValue(resource.id, out float capacity) ? capacity : 0f;
        public float SpaceFor(ResourceDefinition resource) => Mathf.Max(0f, CapacityOf(resource) - AmountOf(resource));

        /// <summary>Al perder un almacén no se tira nada: simplemente no cabe más hasta gastar el exceso.</summary>
        public void SetCapacity(ResourceDefinition resource, float capacity)
        {
            _capacities[resource.id] = capacity;
            Changed?.Invoke();
        }

        /// <returns>Lo que ha cabido.</returns>
        public float Add(ResourceDefinition resource, float amount)
        {
            float accepted = Mathf.Min(Mathf.Max(0f, amount), SpaceFor(resource));
            Set(resource, AmountOf(resource) + accepted);
            return accepted;
        }

        /// <returns>Lo que se ha podido sacar.</returns>
        public float Take(ResourceDefinition resource, float amount)
        {
            float taken = Mathf.Min(Mathf.Max(0f, amount), AmountOf(resource));
            Set(resource, AmountOf(resource) - taken);
            return taken;
        }

        public void Set(ResourceDefinition resource, float amount)
        {
            _amounts[resource.id] = Mathf.Max(0f, amount);
            Changed?.Invoke();
        }
    }
}
