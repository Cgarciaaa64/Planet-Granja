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
                animal.vitals.product = 12f;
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
            Assert.That(business.Inventory.AmountOf(business.Find("milk")), Is.EqualTo(36f).Within(0.1f));
            Assert.That(_game.Animals.Animals.Sum(a => a.vitals.product), Is.Zero.Within(0.01f));

            yield return Tap(_keyboard.cKey);
            Assert.That(_game.EconomyPanel.IsOpen, Is.True);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(Root(_game.EconomyPanel).Q<Label>("stock-milk").text, Does.Contain("36 de 60 L"));
            long before = business.Ledger.Balance;
            yield return PressButton(_game.EconomyPanel, "sell-some-milk");
            yield return PressButton(_game.EconomyPanel, "sell-all-milk");
            Assert.That(business.Ledger.Balance - before, Is.EqualTo(Money.FromEuros(36 * business.WholesalePriceOf(business.Find("milk")))).Within(20));
            Assert.That(Root(_game.EconomyPanel).Q<Label>("balance").text, Is.EqualTo(Money.Text(business.Ledger.Balance)));

            float hay = business.Inventory.AmountOf(business.Find("hay"));
            yield return PressButton(_game.EconomyPanel, "buy-some-hay");
            Assert.That(business.Inventory.AmountOf(business.Find("hay")), Is.EqualTo(hay + 50f));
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
            business.Inventory.Set(business.Find("milk"), 60f);
            _game.EconomyPanel.SetOpen(true);
            yield return new WaitForSecondsRealtime(0.35f);
            float price = business.ShopPriceOf(business.Find("milk"));
            yield return PressButton(_game.EconomyPanel, "price-up-milk");
            Assert.That(business.ShopPriceOf(business.Find("milk")), Is.EqualTo(price + 0.1f).Within(0.001f));

            _game.Clock.Restore(10.0);
            long before = business.Ledger.Balance;
            _game.Clock.SetSpeed(3f);
            yield return new WaitForSeconds(4f);
            Assert.That(business.Inventory.AmountOf(business.Find("milk")), Is.LessThan(60f));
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
        public IEnumerator Player_BuysAMaleAndBreedsACow()
        {
            yield return LoadFarm();
            FarmBusiness business = _game.Business;
            business.Ledger.Record(200000, MoneyCategory.Shop);
            Rig.SetTarget(new CameraSystem.CameraRigState { Focus = new Vector3(70f, 0f, -44f), Yaw = 0f, Pitch = 80f, Distance = 60f });
            Rig.Snap();
            _game.BuildPanel.SetOpen(true);
            yield return PressButton(_game.BuildPanel, "tab-4");
            yield return PressButton(_game.BuildPanel, "sex-male");
            yield return PressButton(_game.BuildPanel, "item-cow");
            Vector3 screen = _game.CameraRig.GetComponent<Camera>().WorldToScreenPoint(new Vector3(72f, _game.World.GetHeight(72f, -43f), -43f));
            Set(_mouse.position, (Vector2)screen, queueEventOnly: true);
            yield return Frames(2);
            yield return Tap(_mouse.leftButton);
            Animal bull = _game.Animals.Animals.Last();
            Assert.That(bull.female, Is.False);
            _game.AnimalTool.CancelStep();

            Animal cow = _game.Animals.Animals[1];
            _game.AnimalTool.Select(cow.id);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return PressButton(_game.AnimalPanel, "animal-breed");
            Assert.That(cow.inSeason, Is.True);
            Assert.That(Root(_game.AnimalPanel).Q<Button>("animal-breed").enabledSelf, Is.False);

            _game.Clock.SetSpeed(3f);
            float limit = Time.realtimeSinceStartup + 60f;
            while (!cow.IsPregnant && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.That(cow.IsPregnant, Is.True);

            int before = _game.Animals.Animals.Count;
            cow.gestationLeft = 0.0001f;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(_game.Animals.Animals.Count, Is.EqualTo(before + 1));
            Animal calf = _game.Animals.Animals.Last();
            Assert.That(_game.HerdView.TryGetView(calf.id, out AnimalView view), Is.True);
            Assert.That(view.transform.localScale.x, Is.LessThan(0.6f));
            GameObject youngPrefab = view.Prefab;
            calf.ageDays = _game.Animals.DefinitionOf(calf).maturityDays * 0.9f;
            yield return new WaitForSecondsRealtime(0.7f);
            Assert.That(_game.HerdView.TryGetView(calf.id, out view), Is.True);
            Assert.That(view.Prefab, Is.Not.EqualTo(youngPrefab), "Al crecer cambia de modelo");
        }

        [UnityTest]
        public IEnumerator Names_AppearOnlyOnTheCardOfTheClickedAnimal()
        {
            yield return LoadFarm();
            Animal cow = _game.Animals.Animals[0];
            cow.vitals.water = 0.05f;
            yield return new WaitForSecondsRealtime(0.5f);
            string VisibleText() => string.Join("|", Object.FindObjectsByType<UIDocument>().SelectMany(d => d.rootVisualElement.Query<TextElement>().ToList()).Select(t => t.text));
            foreach (Animal animal in _game.Animals.Animals)
                Assert.That(VisibleText(), Does.Not.Contain(animal.name));
            Assert.That(Root(_game.AnimalPanel).Q<Button>("alert").text, Is.EqualTo("1 animal necesita atención"));

            yield return PressButton(_game.AnimalPanel, "alert");
            Assert.That(_game.AnimalTool.SelectedId, Is.EqualTo(cow.id), "El aviso lleva hasta el animal");
            Assert.That(Root(_game.AnimalPanel).Q<Label>("animal-name").text, Is.EqualTo(cow.name));
        }

        [UnityTest]
        public IEnumerator EverySpecies_CanBeBoughtFromThePanel()
        {
            yield return LoadFarm();
            FarmBusiness business = _game.Business;
            business.Ledger.Record(200000, MoneyCategory.Shop);
            Rig.SetTarget(new CameraSystem.CameraRigState { Focus = new Vector3(70f, 0f, -44f), Yaw = 0f, Pitch = 80f, Distance = 60f });
            Rig.Snap();
            _game.BuildPanel.SetOpen(true);
            yield return PressButton(_game.BuildPanel, "tab-4");
            float x = 60f;
            foreach (SpeciesDefinition species in _game.Animals.Species)
            {
                long before = business.Ledger.Balance, price = business.PriceOf(species);
                int count = _game.Animals.Animals.Count;
                yield return PressButton(_game.BuildPanel, $"item-{species.id}");
                Vector3 screen = _game.CameraRig.GetComponent<Camera>().WorldToScreenPoint(new Vector3(x, _game.World.GetHeight(x, -43f), -43f));
                Set(_mouse.position, (Vector2)screen, queueEventOnly: true);
                yield return Frames(2);
                yield return Tap(_mouse.leftButton);
                Assert.That(_game.Animals.Animals.Count, Is.EqualTo(count + 1), species.displayName);
                Assert.That(before - business.Ledger.Balance, Is.EqualTo(price), species.displayName);
                x += 4f;
            }
            _game.AnimalTool.CancelStep();
            yield return Frames(3);
            Assert.That(_game.HerdView.VisibleBodies, Is.EqualTo(_game.Animals.Animals.Count));
        }

        [UnityTest]
        public IEnumerator Saving_KeepsMoneyAndStock()
        {
            yield return LoadFarm();
            FarmBusiness business = _game.Business;
            business.HarvestAll();
            business.Ledger.Record(12345, MoneyCategory.Shop);
            long balance = business.Ledger.Balance;
            yield return Tap(_keyboard.f5Key);
            business.Ledger.Record(-50000, MoneyCategory.Feed);
            business.Inventory.Set(business.Find("milk"), 0f);
            yield return Tap(_keyboard.f9Key);
            Assert.That(business.Ledger.Balance, Is.EqualTo(balance));
            Assert.That(business.Inventory.AmountOf(business.Find("milk")), Is.EqualTo(36f).Within(0.1f));
            Assert.That(business.GiftedAnimals, Is.EqualTo(3));
        }
    }
}
