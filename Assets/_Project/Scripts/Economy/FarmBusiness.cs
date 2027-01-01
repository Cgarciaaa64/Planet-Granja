using System;
using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Economy
{
    [Serializable]
    public sealed class BusinessSnapshot
    {
        /// <summary>Distingue «partida sin economía» (anterior a la Fase 4) de una con saldo cero.</summary>
        public bool valid;
        public long balance;
        public DaySummary today = new DaySummary();
        public DaySummary[] history = Array.Empty<DaySummary>();
        public StoredAmount[] stock = Array.Empty<StoredAmount>();
        /// <summary>Solo en partidas de la Fase 4, cuando la tienda vendía únicamente leche.</summary>
        public float shopPrice;
        public StoredAmount[] shopPrices = Array.Empty<StoredAmount>();
        public int giftedAnimals;
        public float unpaidWater;
    }

    /// <summary>
    /// Negocio de la granja: ordeñar, almacenar, vender y pagar. Une construcción y animales con el dinero,
    /// sin interfaz ni escena.
    /// </summary>
    public sealed class FarmBusiness
    {
        const int PriceSeed = 8831;

        readonly EconomySettings _settings;
        readonly ConstructionState _construction;
        readonly AnimalSimulation _animals;
        readonly Dictionary<string, float> _shopPrices = new Dictionary<string, float>();
        float _unpaidWater;
        /// <summary>Fracciones de céntimo de las ventas continuas de la tienda.</summary>
        double _shopCents;

        public FarmBusiness(EconomySettings settings, ConstructionState construction, AnimalSimulation animals)
        {
            _settings = settings;
            _construction = construction;
            _animals = animals;
            Ledger = new Ledger(Money.FromEuros(settings.startingMoney));
            MeasureBuildings();
            ResetStock();
            construction.Changed += _ => MeasureBuildings();
        }

        public Ledger Ledger { get; }
        public Inventory Inventory { get; } = new Inventory();
        public IReadOnlyList<ResourceDefinition> Resources => _settings.resources;

        public int ShopCount { get; private set; }
        /// <summary>Animales de la dotación inicial ya entregados.</summary>
        public int GiftedAnimals { get; private set; }

        public bool LastWasGift { get; private set; }

        /// <summary>Ha terminado un día y se han cobrado sus gastos.</summary>
        public event Action<DaySummary> DayClosed;

        // ---- Precios ----

        public ResourceDefinition Find(string id) =>
            Array.Find(_settings.resources, r => r.id == id) ?? throw new KeyNotFoundException($"No existe el recurso «{id}».");

        /// <summary>€ por unidad que paga hoy el mayorista. Sube y baja suavemente, igual en todas las partidas.</summary>
        public float WholesalePriceOf(ResourceDefinition resource) => WholesalePriceOn(resource, Ledger.Today.day);

        public float WholesalePriceOn(ResourceDefinition resource, int day)
        {
            int seed = PriceSeed;
            foreach (char letter in resource.id)
                seed = seed * 31 + letter;
            return resource.wholesalePrice * (1f + resource.priceSwing * Mathf.Clamp(Noise.Gradient(day * 0.37f, 0.5f, seed) * 1.6f, -1f, 1f));
        }

        /// <summary>€ por unidad que pide la tienda.</summary>
        public float ShopPriceOf(ResourceDefinition resource) => _shopPrices.TryGetValue(resource.id, out float price) ? price : resource.retailPrice;

        public void SetShopPrice(ResourceDefinition resource, float euros) => _shopPrices[resource.id] =
            Mathf.Clamp(Mathf.Round(euros * 20f) / 20f, resource.retailPrice * _settings.shopPriceRange.x, resource.retailPrice * _settings.shopPriceRange.y);

        /// <summary>Unidades por día que comprarían los clientes: cuanto más caro, menos.</summary>
        public float DemandPerDay(ResourceDefinition resource, float price)
        {
            if (ShopCount == 0 || resource.shopDemand <= 0f)
                return 0f;
            float interest = Mathf.Clamp(1.8f - 0.8f * price / resource.retailPrice, 0f, 1.5f);
            return resource.shopDemand * interest * (1f + _settings.extraShopShare * (ShopCount - 1));
        }

        public bool IsShopOpen(double hours)
        {
            double time = hours % 24.0;
            return ShopCount > 0 && time >= _settings.opensAt && time < _settings.closesAt;
        }

        // ---- Recoger y vender ----

        /// <summary>Cuánto se le puede recoger ahora a un animal, sin contar el espacio del almacén.</summary>
        public float HarvestableFrom(Animal animal)
        {
            SpeciesDefinition species = _animals.DefinitionOf(animal);
            if (string.IsNullOrEmpty(species.product) || animal.vitals.product < species.minHarvest)
                return 0f;
            return species.countable ? Mathf.Floor(animal.vitals.product) : animal.vitals.product;
        }

        /// <returns>Cantidad recogida. Lo que no cabe en el almacén se queda en el animal.</returns>
        public float Harvest(int id)
        {
            if (!_animals.TryGet(id, out Animal animal))
                return 0f;
            float amount = HarvestableFrom(animal);
            if (amount <= 0f)
                return 0f;
            SpeciesDefinition species = _animals.DefinitionOf(animal);
            ResourceDefinition resource = Find(species.product);
            amount = Mathf.Min(amount, Inventory.SpaceFor(resource));
            if (species.countable)
                amount = Mathf.Floor(amount + 0.001f);
            animal.vitals.product -= amount;
            Inventory.Add(resource, amount);
            return amount;
        }

        /// <returns>Lo recogido de cada recurso.</returns>
        public Dictionary<ResourceDefinition, float> HarvestAll()
        {
            var totals = new Dictionary<ResourceDefinition, float>();
            foreach (Animal animal in _animals.Animals)
            {
                float amount = Harvest(animal.id);
                if (amount <= 0f)
                    continue;
                ResourceDefinition resource = Find(_animals.DefinitionOf(animal).product);
                totals.TryGetValue(resource, out float total);
                totals[resource] = total + amount;
            }
            return totals;
        }

        /// <returns>Céntimos ingresados.</returns>
        public long Sell(ResourceDefinition resource, float amount)
        {
            if (!resource.IsProduct)
                return 0;
            long income = Money.FromEuros(Inventory.Take(resource, amount) * (double)WholesalePriceOf(resource));
            Ledger.Record(income, MoneyCategory.Wholesale);
            return income;
        }

        // ---- Alimento ----

        public long CostOf(ResourceDefinition feed, float amount) => Money.FromEuros(amount * (double)feed.purchasePrice);

        /// <summary>Compra lo que quepa en el almacén. Falso si no cabe nada o no hay dinero.</summary>
        public bool Buy(ResourceDefinition feed, float amount)
        {
            amount = Mathf.Min(amount, Inventory.SpaceFor(feed));
            long cost = CostOf(feed, amount);
            if (!feed.IsFeed || amount < 0.5f || !Ledger.CanPay(cost))
                return false;
            Inventory.Add(feed, amount);
            Ledger.Record(-cost, MoneyCategory.Feed);
            return true;
        }

        /// <returns>Cantidad servida en el comedero.</returns>
        public float RefillFeeder(int id)
        {
            if (!_animals.Facilities.TryGet(id, out Facility facility) || facility.Kind != FacilityKind.Feeder)
                return 0f;
            float amount = Inventory.Take(Find(facility.Content), facility.Capacity - _animals.Facilities.AmountIn(id));
            _animals.Facilities.Fill(id, amount);
            return amount;
        }

        // ---- Animales ----

        /// <summary>Céntimos que cuesta el próximo animal; los de la dotación inicial son gratis.</summary>
        public long PriceOf(SpeciesDefinition species) => GiftedAnimals < species.starterCount ? 0 : Money.FromEuros(species.price);

        public bool CanAcquire(SpeciesDefinition species) => Ledger.CanPay(PriceOf(species));

        /// <summary>Cobra un animal recién colocado.</summary>
        public void Acquire(SpeciesDefinition species)
        {
            long price = PriceOf(species);
            LastWasGift = price == 0;
            if (LastWasGift)
                GiftedAnimals++;
            Ledger.Record(-price, MoneyCategory.Animals);
        }

        /// <summary>Un animal descuidado vale menos.</summary>
        public long ResaleValue(Animal animal)
        {
            SpeciesDefinition species = _animals.DefinitionOf(animal);
            float value = species.pricePerKilo > 0f ? species.pricePerKilo * animal.weight : species.price * species.resaleShare * Mathf.Lerp(0.3f, 1f, animal.Growth);
            return Money.FromEuros(value * animal.vitals.health);
        }

        public long TreatPrice(SpeciesDefinition species) => Money.FromEuros(species.breedingCost);

        /// <summary>Compra y da el premio de cría. Falso si no procede o no hay dinero.</summary>
        public bool GiveBreedingTreat(int id)
        {
            if (!_animals.TryGet(id, out Animal animal))
                return false;
            long price = TreatPrice(_animals.DefinitionOf(animal));
            if (!Ledger.CanPay(price) || !_animals.GiveBreedingTreat(id))
                return false;
            Ledger.Record(-price, MoneyCategory.Breeding);
            return true;
        }

        public long SellAnimal(int id)
        {
            if (!_animals.TryGet(id, out Animal animal))
                return 0;
            long value = ResaleValue(animal);
            _animals.Remove(id);
            Ledger.Record(value, MoneyCategory.Animals);
            return value;
        }

        // ---- Gastos ----

        /// <summary>Céntimos que se cobrarán al acabar el día con lo que hay ahora, sin contar el agua.</summary>
        public long DailyCare => _animals.Animals.Sum(a => Money.FromEuros(_animals.DefinitionOf(a).dailyCare));
        public long DailyUpkeep => _construction.Records.Sum(r => Money.FromEuros(_construction.Catalog.Get(r.definition).dailyUpkeep));

        // ---- Paso del tiempo ----

        public void Advance(double from, double to)
        {
            _unpaidWater += _animals.Facilities.TakeTapReading();
            while (from < to)
            {
                double midnight = (Math.Floor(from / 24.0) + 1.0) * 24.0, until = Math.Min(to, midnight);
                SellInShop(from, until);
                if (until >= midnight)
                    CloseDay();
                from = until;
            }
        }

        void SellInShop(double from, double to)
        {
            if (ShopCount == 0)
                return;
            double day = Math.Floor(from / 24.0) * 24.0;
            double open = Math.Min(to, day + _settings.closesAt) - Math.Max(from, day + _settings.opensAt);
            if (open <= 0.0)
                return;
            float share = (float)(open / (_settings.closesAt - _settings.opensAt));
            foreach (ResourceDefinition resource in Resources)
            {
                if (resource.shopDemand <= 0f || Inventory.AmountOf(resource) <= 0f)
                    continue;
                float price = ShopPriceOf(resource);
                _shopCents += Inventory.Take(resource, DemandPerDay(resource, price) * share) * (double)price * 100.0;
            }
            long whole = (long)Math.Floor(_shopCents);
            // Se ingresa de euro en euro para no refrescar la interfaz en cada fotograma.
            if (whole < 100)
                return;
            _shopCents -= whole;
            Ledger.Record(whole, MoneyCategory.Shop);
        }

        void CloseDay()
        {
            Ledger.Record(-DailyCare, MoneyCategory.Care);
            Ledger.Record(-DailyUpkeep, MoneyCategory.Upkeep);
            Ledger.Record(-Money.FromEuros(_unpaidWater / 1000.0 * _settings.waterPerThousandLiters), MoneyCategory.Water);
            _unpaidWater = 0f;
            DayClosed?.Invoke(Ledger.CloseDay());
        }

        void MeasureBuildings()
        {
            ShopCount = 0;
            var capacities = Resources.ToDictionary(r => r.id, r => r.baseCapacity);
            foreach (PlacedRecord record in _construction.Records)
            {
                BuildableDefinition definition = _construction.Catalog.Get(record.definition);
                if (definition.isShop)
                    ShopCount++;
                if (string.IsNullOrEmpty(definition.storedResource))
                    continue;
                foreach (string id in definition.storedResource.Split(','))
                {
                    if (capacities.ContainsKey(id))
                        capacities[id] += definition.storageCapacity;
                }
            }
            foreach (ResourceDefinition resource in Resources)
                Inventory.SetCapacity(resource, capacities[resource.id]);
        }

        void ResetStock()
        {
            _shopPrices.Clear();
            foreach (ResourceDefinition resource in Resources)
                Inventory.Set(resource, resource.startAmount);
        }

        // ---- Partidas ----

        public BusinessSnapshot Capture() => new BusinessSnapshot
        {
            valid = true,
            balance = Ledger.Balance,
            today = Ledger.Today,
            history = Ledger.History.ToArray(),
            stock = Resources.Select(r => new StoredAmount { resource = r.id, amount = Inventory.AmountOf(r) }).ToArray(),
            shopPrices = Resources.Where(r => r.shopDemand > 0f).Select(r => new StoredAmount { resource = r.id, amount = ShopPriceOf(r) }).ToArray(),
            giftedAnimals = GiftedAnimals,
            unpaidWater = _unpaidWater,
        };

        /// <param name="day">Día del reloj, para partidas anteriores a la economía.</param>
        public void Restore(BusinessSnapshot snapshot, int day)
        {
            _shopCents = 0.0;
            _animals.Facilities.TakeTapReading();
            if (snapshot == null || !snapshot.valid)
            {
                // Partida de una versión anterior: conserva la granja y recibe el dinero inicial.
                Ledger.Restore(Money.FromEuros(_settings.startingMoney), new DaySummary { day = day }, Array.Empty<DaySummary>());
                ResetStock();
                GiftedAnimals = _animals.Animals.Count;
                _unpaidWater = 0f;
                return;
            }
            Ledger.Restore(snapshot.balance, snapshot.today, snapshot.history);
            foreach (ResourceDefinition resource in Resources)
            {
                // Un recurso que no existía al guardar empieza con su cantidad inicial.
                int index = Array.FindIndex(snapshot.stock, s => s.resource == resource.id);
                Inventory.Set(resource, index >= 0 ? snapshot.stock[index].amount : resource.startAmount);
            }
            _shopPrices.Clear();
            foreach (StoredAmount item in snapshot.shopPrices)
            {
                if (Array.Exists(_settings.resources, r => r.id == item.resource))
                    SetShopPrice(Find(item.resource), item.amount);
            }
            if (snapshot.shopPrices.Length == 0 && snapshot.shopPrice > 0f)
                SetShopPrice(Find("milk"), snapshot.shopPrice);
            GiftedAnimals = snapshot.giftedAnimals;
            _unpaidWater = snapshot.unpaidWater;
        }
    }

    /// <summary>Cartera con la que se pagan las obras.</summary>
    public sealed class ConstructionWallet : IWallet
    {
        readonly Ledger _ledger;

        public ConstructionWallet(Ledger ledger) => _ledger = ledger;

        public bool CanPay(long cents) => _ledger.CanPay(cents);

        public void Move(long cents) => _ledger.Record(cents, MoneyCategory.Construction);
    }
}
