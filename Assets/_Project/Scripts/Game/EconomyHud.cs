using System;
using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Core;
using ImperioAnimal.Economy;
using ImperioAnimal.UI;
using UnityEngine;

namespace ImperioAnimal.Game
{
    /// <summary>Lleva el negocio a la interfaz y recoge las órdenes de compra y venta.</summary>
    sealed class EconomyHud : IDisposable
    {
        const float RefreshSeconds = 0.25f;
        const float SellSome = 10f;
        const float BuySome = 50f;
        const float BuyMore = 250f;
        const float PriceStep = 0.1f;
        const int ShownDays = 6;

        static readonly string[] CategoryNames = { "Mayorista", "Tienda", "Construcción", "Animales", "Alimento", "Agua", "Cuidados", "Mantenimiento", "Cría" };

        readonly FarmBusiness _business;
        readonly SimulationClock _clock;
        readonly EconomyPanel _panel;
        readonly BuildPanel _build;
        float _next;
        bool _warnedDebt;

        public EconomyHud(FarmBusiness business, SimulationClock clock, EconomyPanel panel, BuildPanel build)
        {
            _business = business;
            _clock = clock;
            _panel = panel;
            _build = build;
            panel.OpenChanged += RefreshNow;
            panel.SellClicked += OnSellClicked;
            panel.BuyClicked += OnBuyClicked;
            panel.PriceClicked += OnPriceClicked;
            business.DayClosed += OnDayClosed;
            Refresh();
        }

        public void Dispose()
        {
            _panel.OpenChanged -= RefreshNow;
            _panel.SellClicked -= OnSellClicked;
            _panel.BuyClicked -= OnBuyClicked;
            _panel.PriceClicked -= OnPriceClicked;
            _business.DayClosed -= OnDayClosed;
        }

        public void Tick()
        {
            if (Time.unscaledTime >= _next)
                Refresh();
        }

        public void RefreshNow() => _next = 0f;

        void OnSellClicked(string id, bool all)
        {
            ResourceDefinition resource = _business.Find(id);
            long income = _business.Sell(resource, all ? float.MaxValue : SellSome);
            if (income > 0)
                _build.ShowToast($"{resource.displayName}: {Money.Signed(income)}");
            RefreshNow();
        }

        void OnBuyClicked(string id, bool more)
        {
            ResourceDefinition resource = _business.Find(id);
            if (!_business.Buy(resource, more ? BuyMore : BuySome))
                _build.ShowToast($"No hay dinero o sitio para más {resource.displayName.ToLower()}");
            RefreshNow();
        }

        void OnPriceClicked(string id, int direction)
        {
            ResourceDefinition resource = _business.Find(id);
            _business.SetShopPrice(resource, _business.ShopPriceOf(resource) + direction * PriceStep);
            RefreshNow();
        }

        void OnDayClosed(DaySummary day) => _build.ShowToast($"Cierre del día {day.day}: {Money.Signed(day.Result)}");

        void Refresh()
        {
            _next = Time.unscaledTime + RefreshSeconds;
            Ledger ledger = _business.Ledger;
            _panel.SetBalance(Money.Text(ledger.Balance), ledger.Balance < 0, $"Hoy {Money.Signed(ledger.Today.Result)}  ·  Cuentas (C)");
            if (ledger.Balance < 0 && !_warnedDebt)
                _build.ShowToast("Estás en números rojos: vende algo para poder comprar");
            _warnedDebt = ledger.Balance < 0;
            if (_panel.IsOpen)
                _panel.SetAccounts(Describe());
        }

        AccountsView Describe() => new AccountsView
        {
            ShopState = _business.ShopCount == 0 ? "El mayorista compra al instante. Con una tienda venderás al público, a mejor precio."
                : _business.IsShopOpen(_clock.Hours) ? "La tienda está abierta. A la derecha, su precio y lo que vendería al día."
                : "La tienda está cerrada: abre de 9:00 a 20:00. A la derecha, su precio y lo que vendería al día.",
            Products = _business.Resources.Where(r => r.IsProduct).Select(DescribeProduct).ToArray(),
            Feeds = _business.Resources.Where(r => r.IsFeed).Select(DescribeFeed).ToArray(),
            Due = $"Al acabar el día: cuidados {Money.Text(_business.DailyCare)}, mantenimiento {Money.Text(_business.DailyUpkeep)} y el agua gastada",
            Today = TodayRows().ToArray(),
            Days = DayRows().ToArray(),
        };

        ProductRow DescribeProduct(ResourceDefinition resource)
        {
            float amount = _business.Inventory.AmountOf(resource), capacity = _business.Inventory.CapacityOf(resource), price = _business.WholesalePriceOf(resource);
            float yesterday = _business.WholesalePriceOn(resource, _business.Ledger.Today.day - 1), shop = _business.ShopPriceOf(resource);
            string trend = price > yesterday + 0.005f ? "sube" : price < yesterday - 0.005f ? "baja" : "igual";
            return new ProductRow
            {
                Id = resource.id,
                Name = $"{resource.displayName}: {amount:F0} de {capacity:F0} {resource.unit}",
                Level = capacity > 0f ? amount / capacity : 0f,
                Price = $"{Money.Text(Money.FromEuros(price))} ({trend})",
                CanSell = amount >= 0.1f,
                InShop = _business.ShopCount > 0 && resource.shopDemand > 0f,
                ShopPrice = Money.Text(Money.FromEuros(shop)),
                ShopDemand = $"{_business.DemandPerDay(resource, shop):F0} {resource.unit}/día",
            };
        }

        FeedRow DescribeFeed(ResourceDefinition feed)
        {
            float amount = _business.Inventory.AmountOf(feed), capacity = _business.Inventory.CapacityOf(feed), space = _business.Inventory.SpaceFor(feed);
            return new FeedRow
            {
                Id = feed.id,
                Name = $"{feed.displayName}: {amount:F0} de {capacity:F0} {feed.unit}",
                Level = capacity > 0f ? amount / capacity : 0f,
                BuySome = BuyLabel(feed, BuySome, space),
                BuyMore = space > BuySome ? BuyLabel(feed, BuyMore, space) : $"{BuyMore:F0} {feed.unit}: no caben",
                CanBuySome = CanBuy(feed, BuySome, space),
                CanBuyMore = space > BuySome && CanBuy(feed, BuyMore, space),
            };
        }

        string BuyLabel(ResourceDefinition feed, float amount, float space)
        {
            float real = Mathf.Min(amount, space);
            return real < 0.5f ? "Almacén lleno" : $"Comprar {real:F0} {feed.unit} ({Money.Text(_business.CostOf(feed, real))})";
        }

        bool CanBuy(ResourceDefinition feed, float amount, float space) => space >= 0.5f && _business.Ledger.CanPay(_business.CostOf(feed, Mathf.Min(amount, space)));

        IEnumerable<AccountRow> TodayRows()
        {
            DaySummary today = _business.Ledger.Today;
            for (int i = 0; i < today.amounts.Length && i < CategoryNames.Length; i++)
            {
                if (today.amounts[i] != 0)
                    yield return Row(CategoryNames[i], today.amounts[i], false);
            }
            yield return Row("Resultado", today.Result, true);
        }

        IEnumerable<AccountRow> DayRows()
        {
            IReadOnlyList<DaySummary> history = _business.Ledger.History;
            if (history.Count == 0)
                yield return new AccountRow { Name = "Aún no ha terminado ningún día", Value = string.Empty };
            for (int i = history.Count - 1; i >= 0 && i >= history.Count - ShownDays; i--)
                yield return Row($"Día {history[i].day}", history[i].Result, false);
        }

        static AccountRow Row(string name, long cents, bool total) => new AccountRow { Name = name, Value = Money.Signed(cents), Negative = cents < 0, Total = total };
    }
}
