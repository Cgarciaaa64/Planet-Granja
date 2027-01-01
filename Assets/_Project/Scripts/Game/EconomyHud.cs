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

        static readonly string[] CategoryNames = { "Mayorista", "Tienda", "Construcción", "Animales", "Forraje", "Agua", "Cuidados", "Mantenimiento" };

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
            panel.SellSomeClicked += OnSellSome;
            panel.SellAllClicked += OnSellAll;
            panel.BuySomeClicked += OnBuySome;
            panel.BuyMoreClicked += OnBuyMore;
            panel.PriceClicked += OnPriceClicked;
            business.DayClosed += OnDayClosed;
            Refresh();
        }

        public void Dispose()
        {
            _panel.OpenChanged -= RefreshNow;
            _panel.SellSomeClicked -= OnSellSome;
            _panel.SellAllClicked -= OnSellAll;
            _panel.BuySomeClicked -= OnBuySome;
            _panel.BuyMoreClicked -= OnBuyMore;
            _panel.PriceClicked -= OnPriceClicked;
            _business.DayClosed -= OnDayClosed;
        }

        public void Tick()
        {
            if (Time.unscaledTime >= _next)
                Refresh();
        }

        public void RefreshNow() => _next = 0f;

        void OnSellSome() => Sell(SellSome);
        void OnSellAll() => Sell(float.MaxValue);
        void OnBuySome() => Buy(BuySome);
        void OnBuyMore() => Buy(BuyMore);

        void Sell(float liters)
        {
            long income = _business.SellMilk(liters);
            if (income > 0)
                _build.ShowToast($"Leche vendida: {Money.Signed(income)}");
            RefreshNow();
        }

        void Buy(float kilos)
        {
            if (!_business.BuyHay(kilos))
                _build.ShowToast("No hay dinero o sitio para más forraje");
            RefreshNow();
        }

        void OnPriceClicked(int direction)
        {
            _business.SetShopPrice(_business.ShopPrice + direction * PriceStep);
            RefreshNow();
        }

        void OnDayClosed(DaySummary day) => _build.ShowToast($"Cierre del día {day.day}: {Money.Signed(day.Result)}");

        void Refresh()
        {
            _next = Time.unscaledTime + RefreshSeconds;
            Ledger ledger = _business.Ledger;
            _panel.SetBalance(Money.Text(ledger.Balance), ledger.Balance < 0, $"Hoy {Money.Signed(ledger.Today.Result)}  ·  Cuentas (C)");
            if (ledger.Balance < 0 && !_warnedDebt)
                _build.ShowToast("Estás en números rojos: vende leche para poder comprar");
            _warnedDebt = ledger.Balance < 0;
            if (_panel.IsOpen)
                _panel.SetAccounts(Describe());
        }

        AccountsView Describe()
        {
            Inventory stock = _business.Inventory;
            float milk = stock.AmountOf(_business.Milk), milkCapacity = stock.CapacityOf(_business.Milk), milkPrice = _business.WholesalePrice;
            float hay = stock.AmountOf(_business.Hay), hayCapacity = stock.CapacityOf(_business.Hay), space = stock.SpaceFor(_business.Hay);
            float yesterday = _business.WholesalePriceOn(_business.Ledger.Today.day - 1);
            string trend = milkPrice > yesterday + 0.005f ? "sube" : milkPrice < yesterday - 0.005f ? "baja" : "igual";
            bool hasShop = _business.ShopCount > 0;

            return new AccountsView
            {
                MilkStock = $"{milk:F0} de {milkCapacity:F0} L en el almacén",
                MilkLevel = milkCapacity > 0f ? milk / milkCapacity : 0f,
                MilkPrice = $"El mayorista paga hoy {Money.Text(Money.FromEuros(milkPrice))} por litro ({trend} respecto a ayer)",
                CanSell = milk >= 0.1f,
                HasShop = hasShop,
                ShopState = !hasShop ? "Construye una tienda para vender al público, a mejor precio"
                    : !_business.IsShopOpen(_clock.Hours) ? "Cerrada: abre de 9:00 a 20:00"
                    : milk < 0.1f ? "Abierta, pero sin leche que vender" : "Abierta",
                ShopPrice = $"{Money.Text(Money.FromEuros(_business.ShopPrice))} / L",
                ShopDemand = hasShop ? $"A este precio se venderían unos {_business.DemandPerDay(_business.ShopPrice):F0} L al día. Precio habitual: {Money.Text(Money.FromEuros(_business.Milk.retailPrice))}" : string.Empty,
                HayStock = $"{hay:F0} de {hayCapacity:F0} kg en el almacén",
                HayLevel = hayCapacity > 0f ? hay / hayCapacity : 0f,
                BuySome = HayLabel(BuySome, space),
                BuyMore = space > BuySome ? HayLabel(BuyMore, space) : $"{BuyMore:F0} kg: no caben",
                CanBuySome = CanBuy(BuySome, space),
                CanBuyMore = space > BuySome && CanBuy(BuyMore, space),
                Due = $"Al acabar el día: cuidados {Money.Text(_business.DailyCare)}, mantenimiento {Money.Text(_business.DailyUpkeep)} y el agua gastada",
                Today = TodayRows().ToArray(),
                Days = DayRows().ToArray(),
            };
        }

        string HayLabel(float kilos, float space)
        {
            float real = Mathf.Min(kilos, space);
            return real < 0.5f ? "Almacén lleno" : $"Comprar {real:F0} kg ({Money.Text(_business.HayCost(real))})";
        }

        bool CanBuy(float kilos, float space) => space >= 0.5f && _business.Ledger.CanPay(_business.HayCost(Mathf.Min(kilos, space)));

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
