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

    /// <summary>Un producto a la venta, ya en texto.</summary>
    public struct ProductRow
    {
        public string Id, Name, Price, ShopPrice, ShopDemand;
        public float Level;
        public bool CanSell, InShop;
    }

    /// <summary>Un alimento que se compra, ya en texto.</summary>
    public struct FeedRow
    {
        public string Id, Name, BuySome, BuyMore;
        public float Level;
        public bool CanBuySome, CanBuyMore;
    }

    public struct AccountsView
    {
        public string ShopState, Due;
        public IReadOnlyList<ProductRow> Products;
        public IReadOnlyList<FeedRow> Feeds;
        public IReadOnlyList<AccountRow> Today, Days;
    }

    /// <summary>Saldo siempre visible y ventana de cuentas. Las filas se crean solas para cada recurso.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class EconomyPanel : MonoBehaviour
    {
        const string HiddenClass = "hidden";

        sealed class ProductView
        {
            public Label Name, Price, ShopPrice, ShopDemand;
            public VisualElement Fill, Stepper;
            public Button Some, All;
        }

        sealed class FeedView
        {
            public Label Name;
            public VisualElement Fill;
            public Button Some, More;
        }

        readonly Dictionary<string, ProductView> _products = new Dictionary<string, ProductView>();
        readonly Dictionary<string, FeedView> _feeds = new Dictionary<string, FeedView>();
        VisualElement _window, _productList, _feedList, _todayRows, _dayRows;
        Button _toggle;
        Label _balance, _today, _shopState, _due;

        public bool IsOpen { get; private set; }

        public event Action OpenChanged;
        /// <summary>Recurso y si es todo lo que hay.</summary>
        public event Action<string, bool> SellClicked;
        /// <summary>Recurso y si es la cantidad grande.</summary>
        public event Action<string, bool> BuyClicked;
        /// <summary>Recurso y sentido del cambio de precio: -1 o 1.</summary>
        public event Action<string, int> PriceClicked;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _window = root.Q("accounts");
            _balance = root.Q<Label>("balance");
            _today = root.Q<Label>("today");
            _shopState = root.Q<Label>("shop-state");
            _productList = root.Q("products");
            _feedList = root.Q("feeds");
            _todayRows = root.Q("today-rows");
            _dayRows = root.Q("day-rows");
            _due = root.Q<Label>("due");
            _toggle = root.Q<Button>("accounts-toggle");
            _toggle.clicked += () => SetOpen(!IsOpen);
            root.Q<Button>("accounts-close").clicked += () => SetOpen(false);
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
            _shopState.text = view.ShopState;
            _due.text = view.Due;
            foreach (ProductRow row in view.Products)
            {
                if (!_products.TryGetValue(row.Id, out ProductView item))
                    _products[row.Id] = item = CreateProduct(row.Id);
                item.Name.text = row.Name;
                item.Price.text = row.Price;
                item.Fill.style.width = Length.Percent(Mathf.Clamp01(row.Level) * 100f);
                item.Some.SetEnabled(row.CanSell);
                item.All.SetEnabled(row.CanSell);
                item.Stepper.EnableInClassList(HiddenClass, !row.InShop);
                item.ShopPrice.text = row.ShopPrice;
                item.ShopDemand.text = row.ShopDemand;
            }
            foreach (FeedRow row in view.Feeds)
            {
                if (!_feeds.TryGetValue(row.Id, out FeedView item))
                    _feeds[row.Id] = item = CreateFeed(row.Id);
                item.Name.text = row.Name;
                item.Fill.style.width = Length.Percent(Mathf.Clamp01(row.Level) * 100f);
                item.Some.text = row.BuySome;
                item.Some.SetEnabled(row.CanBuySome);
                item.More.text = row.BuyMore;
                item.More.SetEnabled(row.CanBuyMore);
            }
            Fill(_todayRows, view.Today);
            Fill(_dayRows, view.Days);
        }

        ProductView CreateProduct(string id)
        {
            var view = new ProductView();
            VisualElement row = CreateGood(_productList, $"stock-{id}", "fill", out view.Name, out view.Fill);
            view.Price = Text(row, null, "good-price");
            view.Some = Command(row, $"sell-some-{id}", "Vender 10", "small", () => SellClicked?.Invoke(id, false));
            view.All = Command(row, $"sell-all-{id}", "Todo", "small", () => SellClicked?.Invoke(id, true));
            view.All.AddToClassList("strong");
            view.Stepper = new VisualElement();
            view.Stepper.AddToClassList("stepper");
            Command(view.Stepper, $"price-down-{id}", "−", "small", () => PriceClicked?.Invoke(id, -1)).AddToClassList("square");
            var texts = new VisualElement();
            texts.AddToClassList("stepper-texts");
            view.ShopPrice = Text(texts, null, "stepper-price");
            view.ShopDemand = Text(texts, null, "stepper-demand");
            view.Stepper.Add(texts);
            Command(view.Stepper, $"price-up-{id}", "+", "small", () => PriceClicked?.Invoke(id, 1)).AddToClassList("square");
            row.Add(view.Stepper);
            return view;
        }

        FeedView CreateFeed(string id)
        {
            var view = new FeedView();
            VisualElement row = CreateGood(_feedList, $"stock-{id}", "fill", out view.Name, out view.Fill);
            view.Fill.AddToClassList("hay");
            view.Some = Command(row, $"buy-some-{id}", string.Empty, "small", () => BuyClicked?.Invoke(id, false));
            view.More = Command(row, $"buy-more-{id}", string.Empty, "small", () => BuyClicked?.Invoke(id, true));
            return view;
        }

        static VisualElement CreateGood(VisualElement list, string labelName, string fillClass, out Label label, out VisualElement fill)
        {
            var row = new VisualElement();
            row.AddToClassList("good");
            var main = new VisualElement();
            main.AddToClassList("good-main");
            label = Text(main, labelName, "good-name");
            var track = new VisualElement();
            track.AddToClassList("track");
            fill = new VisualElement();
            fill.AddToClassList(fillClass);
            track.Add(fill);
            main.Add(track);
            row.Add(main);
            list.Add(row);
            return row;
        }

        static Label Text(VisualElement parent, string name, string style)
        {
            var label = new Label { name = name };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        static Button Command(VisualElement parent, string name, string text, string style, Action action)
        {
            var button = new Button(action) { name = name, text = text, focusable = false };
            button.AddToClassList(style);
            parent.Add(button);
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
                Text(entry, null, "entry-name");
                Text(entry, null, "entry-value");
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
