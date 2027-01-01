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
        public float shopPrice;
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
        float _unpaidWater;
        /// <summary>Fracciones de céntimo de las ventas continuas de la tienda.</summary>
        double _shopCents;

        public FarmBusiness(EconomySettings settings, ConstructionState construction, AnimalSimulation animals)
        {
            _settings = settings;
            _construction = construction;
            _animals = animals;
            Ledger = new Ledger(Money.FromEuros(settings.startingMoney));
            ShopPrice = settings.milk.retailPrice;
            MeasureBuildings();
            foreach (ResourceDefinition resource in Resources)
                Inventory.Set(resource, resource.startAmount);
            construction.Changed += _ => MeasureBuildings();
        }

        public Ledger Ledger { get; }
        public Inventory Inventory { get; } = new Inventory();
        public ResourceDefinition Milk => _settings.milk;
        public ResourceDefinition Hay => _settings.hay;
        IEnumerable<ResourceDefinition> Resources => new[] { Milk, Hay };

        public int ShopCount { get; private set; }
        /// <summary>€ por litro que pide la tienda.</summary>
        public float ShopPrice { get; private set; }
        /// <summary>Animales de la dotación inicial ya entregados.</summary>
        public int GiftedAnimals { get; private set; }

        /// <summary>Ha terminado un día y se han cobrado sus gastos.</summary>
        public event Action<DaySummary> DayClosed;

        // ---- Precios ----

        /// <summary>€ por litro del mayorista hoy. Sube y baja suavemente, igual en todas las partidas.</summary>
        public float WholesalePrice => WholesalePriceOn(Ledger.Today.day);

        public float WholesalePriceOn(int day) =>
            Milk.wholesalePrice * (1f + Milk.priceSwing * Mathf.Clamp(Noise.Gradient(day * 0.37f, 0.5f, PriceSeed) * 1.6f, -1f, 1f));

        public void SetShopPrice(float euros) =>
            ShopPrice = Mathf.Clamp(Mathf.Round(euros * 20f) / 20f, _settings.shopPriceRange.x, _settings.shopPriceRange.y);

        /// <summary>Litros por hora que comprarían los clientes: cuanto más cara, menos.</summary>
        public float DemandPerHour(float price)
        {
            if (ShopCount == 0)
                return 0f;
            float interest = Mathf.Clamp(1.8f - 0.8f * price / Milk.retailPrice, 0f, 1.5f);
            return _settings.litersPerDay / (_settings.closesAt - _settings.opensAt) * interest * (1f + _settings.extraShopShare * (ShopCount - 1));
        }

        public float DemandPerDay(float price) => DemandPerHour(price) * (_settings.closesAt - _settings.opensAt);

        public bool IsShopOpen(double hours)
        {
            double time = hours % 24.0;
            return ShopCount > 0 && time >= _settings.opensAt && time < _settings.closesAt;
        }

        // ---- Ordeño y venta ----

        /// <returns>Litros recogidos. Lo que no cabe en el almacén se queda en la ubre.</returns>
        public float MilkAnimal(int id)
        {
            if (!_animals.TryGet(id, out Animal animal))
                return 0f;
            float liters = Mathf.Min(animal.vitals.milk, Inventory.SpaceFor(Milk));
            animal.vitals.milk -= liters;
            Inventory.Add(Milk, liters);
            return liters;
        }

        public float MilkAll()
        {
            float total = 0f;
            foreach (Animal animal in _animals.Animals)
                total += MilkAnimal(animal.id);
            return total;
        }

        /// <returns>Céntimos ingresados.</returns>
        public long SellMilk(float liters)
        {
            long income = Money.FromEuros(Inventory.Take(Milk, liters) * (double)WholesalePrice);
            Ledger.Record(income, MoneyCategory.Wholesale);
            return income;
        }

        // ---- Forraje ----

        public long HayCost(float kilos) => Money.FromEuros(kilos * (double)Hay.purchasePrice);

        /// <summary>Compra lo que quepa en el almacén. Falso si no cabe nada o no hay dinero.</summary>
        public bool BuyHay(float kilos)
        {
            kilos = Mathf.Min(kilos, Inventory.SpaceFor(Hay));
            long cost = HayCost(kilos);
            if (kilos < 0.5f || !Ledger.CanPay(cost))
                return false;
            Inventory.Add(Hay, kilos);
            Ledger.Record(-cost, MoneyCategory.Feed);
            return true;
        }

        /// <returns>Kilos servidos en el comedero.</returns>
        public float RefillFeeder(int id)
        {
            if (!_animals.Facilities.TryGet(id, out Facility facility) || facility.Kind != FacilityKind.Feeder)
                return 0f;
            float kilos = Inventory.Take(Hay, facility.Capacity - _animals.Facilities.AmountIn(id));
            _animals.Facilities.Fill(id, kilos);
            return kilos;
        }

        // ---- Animales ----

        /// <summary>Céntimos que cuesta el próximo animal; los de la dotación inicial son gratis.</summary>
        public long PriceOf(SpeciesDefinition species) => GiftedAnimals < species.starterCount ? 0 : Money.FromEuros(species.price);

        public bool CanAcquire(SpeciesDefinition species) => Ledger.CanPay(PriceOf(species));

        /// <summary>Cobra un animal recién colocado.</summary>
        public void Acquire(SpeciesDefinition species)
        {
            long price = PriceOf(species);
            if (price == 0)
                GiftedAnimals++;
            Ledger.Record(-price, MoneyCategory.Animals);
        }

        /// <summary>Un animal descuidado vale menos.</summary>
        public long ResaleValue(Animal animal)
        {
            SpeciesDefinition species = _animals.DefinitionOf(animal);
            return Money.FromEuros(species.price * species.resaleShare * animal.vitals.health);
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
            if (open <= 0.0 || Inventory.AmountOf(Milk) <= 0f)
                return;
            _shopCents += Inventory.Take(Milk, (float)(DemandPerHour(ShopPrice) * open)) * (double)ShopPrice * 100.0;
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
                if (!string.IsNullOrEmpty(definition.storedResource) && capacities.ContainsKey(definition.storedResource))
                    capacities[definition.storedResource] += definition.storageCapacity;
            }
            foreach (ResourceDefinition resource in Resources)
                Inventory.SetCapacity(resource, capacities[resource.id]);
        }

        // ---- Partidas ----

        public BusinessSnapshot Capture() => new BusinessSnapshot
        {
            valid = true,
            balance = Ledger.Balance,
            today = Ledger.Today,
            history = Ledger.History.ToArray(),
            stock = Resources.Select(r => new StoredAmount { resource = r.id, amount = Inventory.AmountOf(r) }).ToArray(),
            shopPrice = ShopPrice,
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
                foreach (ResourceDefinition resource in Resources)
                    Inventory.Set(resource, resource.startAmount);
                ShopPrice = Milk.retailPrice;
                GiftedAnimals = _animals.Animals.Count;
                _unpaidWater = 0f;
                return;
            }
            Ledger.Restore(snapshot.balance, snapshot.today, snapshot.history);
            foreach (ResourceDefinition resource in Resources)
                Inventory.Set(resource, snapshot.stock.FirstOrDefault(s => s.resource == resource.id).amount);
            SetShopPrice(snapshot.shopPrice);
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
