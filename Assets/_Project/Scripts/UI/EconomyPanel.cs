using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ImperioAnimal.UI
{
    public struct AccountRow
    {
        public string Name;
        public string Value;
        public bool Negative;
        public bool Total;
    }

    /// <summary>Todo lo que muestra el panel de cuentas, ya en texto.</summary>
    public struct AccountsView
    {
        public string MilkStock, MilkPrice, ShopState, ShopPrice, ShopDemand, HayStock, BuySome, BuyMore, Due;
        public float MilkLevel, HayLevel;
        public bool CanSell, HasShop, CanBuySome, CanBuyMore;
        public IReadOnlyList<AccountRow> Today, Days;
    }

    /// <summary>Saldo siempre visible y ventana de cuentas.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class EconomyPanel : MonoBehaviour
    {
        const string HiddenClass = "hidden";

        VisualElement _window, _milkFill, _hayFill, _todayRows, _dayRows, _shopControls;
        Button _toggle, _sellSome, _sellAll, _buySome, _buyMore;
        Label _balance, _today, _milkStock, _milkPrice, _shopState, _shopPrice, _shopDemand, _hayStock, _due;

        public bool IsOpen { get; private set; }

        public event Action OpenChanged;
        public event Action SellSomeClicked, SellAllClicked, BuySomeClicked, BuyMoreClicked;
        /// <summary>Sentido del cambio de precio: -1 o 1.</summary>
        public event Action<int> PriceClicked;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _window = root.Q("accounts");
            _balance = root.Q<Label>("balance");
            _today = root.Q<Label>("today");
            _milkStock = root.Q<Label>("milk-stock");
            _milkPrice = root.Q<Label>("milk-price");
            _milkFill = root.Q("milk-fill");
            _shopState = root.Q<Label>("shop-state");
            _shopPrice = root.Q<Label>("shop-price");
            _shopDemand = root.Q<Label>("shop-demand");
            _shopControls = root.Q("shop-controls");
            _hayStock = root.Q<Label>("hay-stock");
            _hayFill = root.Q("hay-fill");
            _todayRows = root.Q("today-rows");
            _dayRows = root.Q("day-rows");
            _due = root.Q<Label>("due");

            _toggle = Bind(root, "accounts-toggle", () => SetOpen(!IsOpen));
            Bind(root, "accounts-close", () => SetOpen(false));
            _sellSome = Bind(root, "sell-some", () => SellSomeClicked?.Invoke());
            _sellAll = Bind(root, "sell-all", () => SellAllClicked?.Invoke());
            _buySome = Bind(root, "buy-some", () => BuySomeClicked?.Invoke());
            _buyMore = Bind(root, "buy-more", () => BuyMoreClicked?.Invoke());
            Bind(root, "price-down", () => PriceClicked?.Invoke(-1));
            Bind(root, "price-up", () => PriceClicked?.Invoke(1));
        }

        public void SetOpen(bool open)
        {
            if (IsOpen == open)
                return;
            IsOpen = open;
            _window.EnableInClassList(HiddenClass, !open);
            _toggle.EnableInClassList("active", open);
            OpenChanged?.Invoke();
        }

        public void SetBalance(string balance, bool debt, string today)
        {
            _balance.text = balance;
            _balance.EnableInClassList("debt", debt);
            _today.text = today;
        }

        public void SetAccounts(in AccountsView view)
        {
            _milkStock.text = view.MilkStock;
            _milkPrice.text = view.MilkPrice;
            _milkFill.style.width = Length.Percent(Mathf.Clamp01(view.MilkLevel) * 100f);
            _sellSome.SetEnabled(view.CanSell);
            _sellAll.SetEnabled(view.CanSell);
            _shopState.text = view.ShopState;
            _shopPrice.text = view.ShopPrice;
            _shopDemand.text = view.ShopDemand;
            _shopControls.EnableInClassList(HiddenClass, !view.HasShop);
            _hayStock.text = view.HayStock;
            _hayFill.style.width = Length.Percent(Mathf.Clamp01(view.HayLevel) * 100f);
            _buySome.text = view.BuySome;
            _buySome.SetEnabled(view.CanBuySome);
            _buyMore.text = view.BuyMore;
            _buyMore.SetEnabled(view.CanBuyMore);
            _due.text = view.Due;
            Fill(_todayRows, view.Today);
            Fill(_dayRows, view.Days);
        }

        static Button Bind(VisualElement root, string name, Action action)
        {
            Button button = root.Q<Button>(name);
            button.clicked += action;
            return button;
        }

        static void Fill(VisualElement container, IReadOnlyList<AccountRow> rows)
        {
            while (container.childCount > rows.Count)
                container.RemoveAt(container.childCount - 1);
            while (container.childCount < rows.Count)
            {
                var entry = new VisualElement();
                entry.AddToClassList("entry");
                var title = new Label();
                title.AddToClassList("entry-name");
                var amount = new Label();
                amount.AddToClassList("entry-value");
                entry.Add(title);
                entry.Add(amount);
                container.Add(entry);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                VisualElement entry = container[i];
                entry.EnableInClassList("total", rows[i].Total);
                ((Label)entry[0]).text = rows[i].Name;
                ((Label)entry[1]).text = rows[i].Value;
                entry[1].EnableInClassList("negative", rows[i].Negative);
            }
        }
    }
}
