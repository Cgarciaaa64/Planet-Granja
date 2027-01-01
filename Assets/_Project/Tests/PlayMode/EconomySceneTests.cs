using System.Collections;
using System.IO;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using ImperioAnimal.Economy;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace ImperioAnimal.Tests.PlayMode
{
    /// <summary>El ciclo completo de la Fase 4 con los botones reales: ordeñar, vender y comprar.</summary>
    public sealed class EconomySceneTests : GameSceneFixture
    {
        IEnumerator LoadFarm()
        {
            yield return LoadWorld();
            _game.SavePath = Path.Combine(Application.temporaryCachePath, "pruebas", "cuentas.json");
            SpeciesDefinition cow = _game.Animals.Species.First();
            for (int i = 0; i < 3; i++)
            {
                Assert.That(_game.Animals.TryAdd(cow, new Vector2(66f + i * 5f, -36f), 0f, out Animal animal), Is.True);
                _game.Business.Acquire(cow);
                animal.vitals.milk = 12f;
            }
            _game.Clock.SetSpeed(0f);
            yield return new WaitForSecondsRealtime(0.4f);
        }

        static VisualElement Root(Component panel) => panel.GetComponent<UIDocument>().rootVisualElement;

        static IEnumerator PressButton(Component panel, string name)
        {
            Button button = Root(panel).Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.enabledInHierarchy, Is.True, $"{name} está desactivado");
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return new WaitForSecondsRealtime(0.35f);
        }

        [UnityTest]
        public IEnumerator Player_MilksSellsAndBuysHay()
        {
            yield return LoadFarm();
            FarmBusiness business = _game.Business;
            yield return PressButton(_game.AnimalPanel, "milk-all");
            Assert.That(business.Inventory.AmountOf(business.Milk), Is.EqualTo(36f).Within(0.1f));
            Assert.That(_game.Animals.Animals.Sum(a => a.vitals.milk), Is.Zero.Within(0.01f));

            yield return Tap(_keyboard.cKey);
            Assert.That(_game.EconomyPanel.IsOpen, Is.True);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(Root(_game.EconomyPanel).Q<Label>("milk-stock").text, Does.StartWith("36 de 60 L"));
            long before = business.Ledger.Balance;
            yield return PressButton(_game.EconomyPanel, "sell-some");
            yield return PressButton(_game.EconomyPanel, "sell-all");
            Assert.That(business.Ledger.Balance - before, Is.EqualTo(Money.FromEuros(36 * business.WholesalePrice)).Within(20));
            Assert.That(Root(_game.EconomyPanel).Q<Label>("balance").text, Is.EqualTo(Money.Text(business.Ledger.Balance)));

            float hay = business.Inventory.AmountOf(business.Hay);
            yield return PressButton(_game.EconomyPanel, "buy-some");
            Assert.That(business.Inventory.AmountOf(business.Hay), Is.EqualTo(hay + 50f));
            yield return Tap(_keyboard.escapeKey);
            Assert.That(_game.EconomyPanel.IsOpen, Is.False);
            Assert.That(_game.Menu.IsMenuOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Player_BuildsAShopThatSellsByItself()
        {
            yield return LoadFarm();
            FarmBusiness business = _game.Business;
            Assert.That(_game.Construction.PlaceObject(_game.Construction.State.Catalog.Get("farm-shop"), new Vector2(50f, -30f), 90f, out _), Is.EqualTo(PlacementIssue.None));
            Assert.That(business.ShopCount, Is.EqualTo(1));
            business.Inventory.Set(business.Milk, 60f);
            _game.EconomyPanel.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.35f);
            float price = business.ShopPrice;
            yield return PressButton(_game.EconomyPanel, "price-up");
            Assert.That(business.ShopPrice, Is.EqualTo(price + 0.1f).Within(0.001f));

            _game.Clock.Restore(10.0);
            long before = business.Ledger.Balance;
            _game.Clock.SetSpeed(3f);
            yield return new WaitForSeconds(4f);
            Assert.That(business.Inventory.AmountOf(business.Milk), Is.LessThan(60f));
            Assert.That(business.Ledger.Balance, Is.GreaterThan(before));
        }

        [UnityTest]
        public IEnumerator FourthCow_IsPaid_AndSellingNeedsConfirmation()
        {
            yield return LoadFarm();
            FarmBusiness business = _game.Business;
            Assert.That(business.PriceOf(_game.Animals.Species.First()), Is.EqualTo(48000));
            Animal cow = _game.Animals.Animals[0];
            _game.AnimalTool.Select(cow.id);
            yield return new WaitForSecondsRealtime(0.35f);
            long before = business.Ledger.Balance, value = business.ResaleValue(cow);
            yield return PressButton(_game.AnimalPanel, "animal-sell");
            Assert.That(_game.Animals.Animals.Count, Is.EqualTo(3), "El primer clic solo pregunta");
            yield return PressButton(_game.AnimalPanel, "animal-sell");
            Assert.That(_game.Animals.Animals.Count, Is.EqualTo(2));
            Assert.That(business.Ledger.Balance, Is.EqualTo(before + value));
            yield return null;
            Assert.That(_game.HerdView.VisibleBodies, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Saving_KeepsMoneyAndStock()
        {
            yield return LoadFarm();
            FarmBusiness business = _game.Business;
            business.MilkAll();
            business.Ledger.Record(12345, MoneyCategory.Shop);
            long balance = business.Ledger.Balance;
            yield return Tap(_keyboard.f5Key);
            business.Ledger.Record(-50000, MoneyCategory.Feed);
            business.Inventory.Set(business.Milk, 0f);
            yield return Tap(_keyboard.f9Key);
            Assert.That(business.Ledger.Balance, Is.EqualTo(balance));
            Assert.That(business.Inventory.AmountOf(business.Milk), Is.EqualTo(36f).Within(0.1f));
            Assert.That(business.GiftedAnimals, Is.EqualTo(3));
        }
    }
}
