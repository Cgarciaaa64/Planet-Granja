using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using ImperioAnimal.Economy;
using ImperioAnimal.Game;
using NUnit.Framework;
using UnityEngine;

namespace ImperioAnimal.Tests.EditMode
{
    public sealed class EconomyTests
    {
        static readonly Vector3 Away = new Vector3(0f, 30f, 2000f);

        readonly List<Object> _assets = new List<Object>();
        BuildableDefinition _barn, _fence, _gate, _tank, _shop, _feeder, _drinker;
        SpeciesDefinition _cow;
        EconomySettings _settings;
        ResourceDefinition _milk, _hay;
        ConstructionSession _construction;
        AnimalSimulation _animals;
        FarmBusiness _business;

        [SetUp]
        public void SetUp()
        {
            _barn = Piece("barn", 1000f, d => { d.footprint = new Vector2(10f, 8f); d.dailyUpkeep = 4f; d.storedResource = "hay"; d.storageCapacity = 1500f; });
            _tank = Piece("tank", 350f, d => { d.footprint = new Vector2(3f, 2f); d.dailyUpkeep = 1.5f; d.storedResource = "milk"; d.storageCapacity = 250f; });
            _shop = Piece("shop", 900f, d => { d.footprint = new Vector2(5f, 4f); d.dailyUpkeep = 6f; d.isShop = true; });
            _feeder = Piece("feeder", 45f, d => { d.footprint = new Vector2(2.6f, 1.1f); d.facility = FacilityKind.Feeder; d.capacity = 40f; d.content = "hay"; });
            _drinker = Piece("drinker", 70f, d => { d.footprint = new Vector2(2.2f, 0.9f); d.facility = FacilityKind.Drinker; d.capacity = 200f; });
            _fence = Piece("fence", 5f, d => d.kind = BuildableKind.Fence);
            _gate = Piece("gate", 25f, d => d.kind = BuildableKind.Gate);
            var catalog = Asset<BuildableCatalog>();
            catalog.items = new[] { _barn, _tank, _shop, _feeder, _drinker, _fence, _gate };
            _cow = Asset<SpeciesDefinition>();
            _cow.id = "cow";
            _settings = Asset<EconomySettings>();
            _milk = Asset<ResourceDefinition>();
            _milk.id = "milk";
            _milk.baseCapacity = 60f;
            _milk.wholesalePrice = 1.2f;
            _milk.priceSwing = 0.18f;
            _milk.retailPrice = 2.2f;
            _milk.shopDemand = 75f;
            _hay = Asset<ResourceDefinition>();
            _hay.id = "hay";
            _hay.baseCapacity = 250f;
            _hay.startAmount = 120f;
            _hay.purchasePrice = 0.35f;
            _settings.resources = new[] { _milk, _hay };
            NewGame();
        }

        void NewGame()
        {
            var ground = new FlatGround();
            var vegetation = new ConstructionTests.FakeVegetation();
            _construction = new ConstructionSession(_feederCatalog(), ground, vegetation);
            var navigation = new NavGrid(ground, new FarmObstacles(_construction.State, vegetation));
            _animals = new AnimalSimulation(new[] { _cow }, ground, navigation, new FacilityRegistry(_construction.State), Asset<SimulationSettings>(), _ => true);
            _business = new FarmBusiness(_settings, _construction.State, _animals);
            _construction.Wallet = new ConstructionWallet(_business.Ledger);
        }

        BuildableCatalog _feederCatalog() => _assets.OfType<BuildableCatalog>().First();

        [TearDown]
        public void TearDown()
        {
            _assets.ForEach(Object.DestroyImmediate);
            _assets.Clear();
        }

        T Asset<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _assets.Add(asset);
            return asset;
        }

        BuildableDefinition Piece(string id, float cost, System.Action<BuildableDefinition> setup)
        {
            var piece = Asset<BuildableDefinition>();
            piece.id = piece.displayName = id;
            piece.cost = cost;
            piece.maxHeightDifference = 1f;
            setup(piece);
            return piece;
        }

        long Balance => _business.Ledger.Balance;

        int Build(BuildableDefinition piece, float x, float z)
        {
            Assert.That(_construction.PlaceObject(piece, new Vector2(x, z), 0f, out int id), Is.EqualTo(PlacementIssue.None));
            return id;
        }

        Animal AddCow(float x, float z)
        {
            Assert.That(_animals.TryAdd(_cow, new Vector2(x, z), 0f, out Animal cow), Is.True);
            _business.Acquire(_cow);
            return cow;
        }

        [Test]
        public void Money_IsWrittenTheSpanishWay()
        {
            Assert.That(Money.Text(123456700), Is.EqualTo("1.234.567 €"));
            Assert.That(Money.Text(1250), Is.EqualTo("12,50 €"));
            Assert.That(Money.Text(-300), Is.EqualTo("-3 €"));
            Assert.That(Money.Signed(4200), Is.EqualTo("+42 €"));
        }

        [Test]
        public void Building_CostsMoney_UndoReturnsIt_AndDeletingReturnsHalf()
        {
            Assert.That(Balance, Is.EqualTo(150000));
            int barn = Build(_barn, 0f, 0f);
            Assert.That(Balance, Is.EqualTo(50000));
            _construction.Undo();
            Assert.That(Balance, Is.EqualTo(150000));
            _construction.Redo();
            Assert.That(Balance, Is.EqualTo(50000));
            Assert.That(_construction.MoveObject(barn, new Vector2(20f, 0f), 0f), Is.EqualTo(PlacementIssue.None));
            Assert.That(Balance, Is.EqualTo(50000), "Mover es gratis");
            _construction.Delete(barn);
            Assert.That(Balance, Is.EqualTo(100000));
            _construction.Undo();
            Assert.That(Balance, Is.EqualTo(50000));
            Assert.That(_business.Ledger.Today[MoneyCategory.Construction], Is.EqualTo(-100000));
        }

        [Test]
        public void WithoutMoney_NothingIsBuiltNorChanged()
        {
            Build(_barn, 0f, 0f);
            string before = JsonUtility.ToJson(_construction.State.Capture().records.Length);
            Assert.That(_construction.PlaceObject(_barn, new Vector2(30f, 0f), 0f, out _), Is.EqualTo(PlacementIssue.NoMoney));
            Assert.That(Balance, Is.EqualTo(50000));
            Assert.That(JsonUtility.ToJson(_construction.State.Capture().records.Length), Is.EqualTo(before));

            _construction.Delete(_construction.State.Records.First().id);
            Assert.That(_construction.PlaceObject(_shop, new Vector2(30f, 0f), 0f, out _), Is.EqualTo(PlacementIssue.None));
            _construction.Undo();
            _business.Ledger.Record(-Balance, MoneyCategory.Feed);
            Assert.That(_construction.Undo(), Is.False, "Deshacer una venta exige poder devolver el dinero");
            Assert.That(Balance, Is.Zero);
        }

        [Test]
        public void Fences_ArePaidBySection_AndGatesReplaceThem()
        {
            Assert.That(_construction.PlaceLine(_fence, Vector3.zero, new Vector3(12f, 0f, 0f)), Is.EqualTo(PlacementIssue.None));
            Assert.That(Balance, Is.EqualTo(150000 - 4 * 500));
            _construction.PlaceGate(_gate, _construction.State.Records.First().id, out int gate);
            Assert.That(Balance, Is.EqualTo(150000 - 2000 - 2500 + 250));
            _construction.ToggleGate(gate);
            Assert.That(Balance, Is.EqualTo(145750), "Abrir una puerta no cuesta");
        }

        [Test]
        public void Milking_StopsWhenTheStoreIsFull_AndNothingIsLost()
        {
            Animal a = AddCow(0f, 0f), b = AddCow(4f, 0f);
            a.vitals.product = 16f;
            b.vitals.product = 10f;
            _business.Inventory.Set(_milk, 50f);
            Assert.That(_business.HarvestAll()[_milk], Is.EqualTo(10f).Within(0.001f));
            Assert.That(a.vitals.product + b.vitals.product, Is.EqualTo(16f).Within(0.001f));
            Assert.That(_business.Inventory.AmountOf(_milk), Is.EqualTo(60f));

            int tank = Build(_tank, 20f, 0f);
            Assert.That(_business.Inventory.CapacityOf(_milk), Is.EqualTo(310f));
            _business.HarvestAll();
            Assert.That(_business.Inventory.AmountOf(_milk), Is.EqualTo(76f).Within(0.001f));
            _construction.Delete(tank);
            Assert.That(_business.Inventory.AmountOf(_milk), Is.EqualTo(76f).Within(0.001f), "Quitar el tanque no tira la leche");
            Assert.That(_business.Inventory.SpaceFor(_milk), Is.Zero);
        }

        [Test]
        public void Wholesale_PaysTodaysPrice_ThatVariesWithinItsRange()
        {
            _business.Inventory.Set(_milk, 30f);
            long expected = Money.FromEuros(10.0 * _business.WholesalePriceOf(_milk));
            Assert.That(_business.Sell(_milk, 10f), Is.EqualTo(expected));
            Assert.That(Balance, Is.EqualTo(150000 + expected));
            _business.Sell(_milk, float.MaxValue);
            Assert.That(_business.Sell(_milk, 10f), Is.Zero, "Sin leche no hay venta");

            float[] prices = Enumerable.Range(1, 120).Select(d => _business.WholesalePriceOn(_milk, d)).ToArray();
            Assert.That(prices.Min(), Is.GreaterThanOrEqualTo(1.2f * 0.82f - 0.001f).And.LessThan(1.12f));
            Assert.That(prices.Max(), Is.LessThanOrEqualTo(1.2f * 1.18f + 0.001f).And.GreaterThan(1.28f));
        }

        [Test]
        public void Shop_SellsOnlyWhenOpen_AndLessIfExpensive()
        {
            Build(_tank, 20f, 0f);
            Build(_shop, 0f, 20f);
            _business.Inventory.Set(_milk, 300f);
            _business.Advance(8.0, 9.0);
            Assert.That(_business.Inventory.AmountOf(_milk), Is.EqualTo(300f), "Cerrada antes de las 9");
            _business.Advance(9.0, 23.0);
            Assert.That(300f - _business.Inventory.AmountOf(_milk), Is.EqualTo(75f).Within(0.1f));
            Assert.That(_business.Ledger.Today[MoneyCategory.Shop], Is.EqualTo(16500).Within(100));

            Assert.That(_business.DemandPerDay(_milk, 3f), Is.LessThan(_business.DemandPerDay(_milk, 2.2f)));
            Assert.That(_business.DemandPerDay(_milk, 6f), Is.Zero);
            float one = _business.DemandPerDay(_milk, 2.2f);
            _business.Ledger.Record(100000, MoneyCategory.Shop);
            Build(_shop, 20f, 20f);
            Assert.That(_business.DemandPerDay(_milk, 2.2f), Is.EqualTo(one * 1.35f).Within(0.01f), "La segunda tienda reparte clientela");
        }

        [Test]
        public void Shop_EarnsTheSameInOneStepOrInThousands()
        {
            long Earn(double step)
            {
                NewGame();
                Build(_tank, 20f, 0f);
                Build(_shop, 0f, 20f);
                _business.Inventory.Set(_milk, 300f);
                for (double t = 8.0; t < 80.0 - 1e-9; t += step)
                    _business.Advance(t, t + step);
                return Balance;
            }
            Assert.That(Earn(0.01), Is.EqualTo(Earn(72.0)).Within(200));
        }

        [Test]
        public void EndOfDay_ChargesCareUpkeepAndWater()
        {
            Build(_barn, 0f, 20f);
            Build(_tank, 20f, 0f);
            AddCow(0f, 0f);
            AddCow(5f, 0f);
            int drinker = Build(_drinker, -15f, 0f);
            _animals.Facilities.Consume(drinker, 120f);
            _animals.Facilities.Advance(2f);
            long before = Balance;
            DaySummary closed = null;
            _business.DayClosed += d => closed = d;
            _business.Advance(23.5, 24.5);
            Assert.That(closed, Is.Not.Null);
            Assert.That(closed[MoneyCategory.Care], Is.EqualTo(-400));
            Assert.That(closed[MoneyCategory.Upkeep], Is.EqualTo(-550));
            Assert.That(closed[MoneyCategory.Water], Is.EqualTo(-30));
            Assert.That(Balance, Is.EqualTo(before - 980));
            Assert.That(_business.Ledger.Today.day, Is.EqualTo(2));
            Assert.That(_business.Ledger.Today.Result, Is.Zero);
        }

        [Test]
        public void Hay_IsBoughtStoredAndServed()
        {
            int feeder = Build(_feeder, 0f, 20f);
            _animals.Facilities.Consume(feeder, 40f);
            Assert.That(_business.RefillFeeder(feeder), Is.EqualTo(40f));
            Assert.That(_business.Inventory.AmountOf(_hay), Is.EqualTo(80f));
            long before = Balance;
            Assert.That(_business.Buy(_hay, 1000f), Is.True);
            Assert.That(_business.Inventory.AmountOf(_hay), Is.EqualTo(250f), "Solo lo que cabe");
            Assert.That(before - Balance, Is.EqualTo(Money.FromEuros(170 * 0.35)));
            Assert.That(_business.Buy(_hay, 10f), Is.False);
            _business.Inventory.Set(_hay, 0f);
            _animals.Facilities.Consume(feeder, 40f);
            Assert.That(_business.RefillFeeder(feeder), Is.Zero);
        }

        [Test]
        public void Cows_ThreeAreGifted_AndSellingThemGivesNoNewGifts()
        {
            for (int i = 0; i < 3; i++)
                AddCow(i * 5f, 0f);
            Assert.That(Balance, Is.EqualTo(150000));
            Assert.That(_business.PriceOf(_cow), Is.EqualTo(48000));
            Animal sick = _animals.Animals[0];
            long healthy = _business.ResaleValue(sick);
            sick.vitals.health = 0.5f;
            Assert.That(_business.ResaleValue(sick), Is.EqualTo(healthy / 2));
            _business.SellAnimal(sick.id);
            Assert.That(_animals.Animals.Count, Is.EqualTo(2));
            Assert.That(Balance, Is.EqualTo(150000 + healthy / 2));
            Assert.That(_business.PriceOf(_cow), Is.EqualTo(48000), "La siguiente se paga");
            Assert.That(healthy, Is.LessThan(48000), "Comprar y vender siempre pierde dinero");
        }

        [Test]
        public void SaveAndLoad_KeepsTheBusiness()
        {
            Build(_shop, 0f, 20f);
            AddCow(0f, 0f);
            _business.Inventory.Set(_milk, 33f);
            _business.SetShopPrice(_milk, 2.7f);
            _business.Sell(_milk, 5f);
            _business.Advance(20.0, 30.0);
            var save = new GameSave { construction = _construction.State.Capture(), herd = _animals.Capture(), business = _business.Capture() };
            string json = JsonUtility.ToJson(save);
            string expected = JsonUtility.ToJson(_business.Capture());

            NewGame();
            save = JsonUtility.FromJson<GameSave>(json);
            _construction.Restore(save.construction);
            _animals.Restore(save.herd);
            _business.Restore(save.business, 2);
            Assert.That(JsonUtility.ToJson(_business.Capture()), Is.EqualTo(expected));
            Assert.That(_business.ShopCount, Is.EqualTo(1));
        }

        [Test]
        public void SavesFromPhaseThree_GetTheStartingMoney()
        {
            var save = JsonUtility.FromJson<GameSave>("{\"version\":2,\"world\":\"w\",\"construction\":{\"nextId\":1,\"records\":[],\"removedVegetation\":[]},\"hours\":60}");
            _business.Ledger.Record(-Balance, MoneyCategory.Feed);
            _business.Restore(save.business, 3);
            Assert.That(Balance, Is.EqualTo(150000));
            Assert.That(_business.Ledger.Today.day, Is.EqualTo(3));
        }

        /// <summary>Un jugador sensato progresa, pero no se hace rico en una semana ni puede quedarse atascado.</summary>
        [Test]
        public void Balance_ThirtyDaysOfASensiblePlayer()
        {
            int feeder = Build(_feeder, 0f, 12f);
            Build(_drinker, 10f, 12f);
            Build(_tank, 30f, 0f);
            _business.Ledger.Record(-45000, MoneyCategory.Construction); // Corral, puerta y refugio.
            for (int i = 0; i < 3; i++)
                AddCow(i * 5f, 0f);

            int shopDay = 0;
            var balances = new List<long>();
            _business.DayClosed += _ => balances.Add(Balance);
            double hours = 8.0;
            for (int step = 0; step < 30 * 24 * 12; step++)
            {
                _animals.Tick(5f, Away);
                _business.Advance(hours, hours + 1.0 / 12.0);
                hours += 1.0 / 12.0;
                if (step % 72 != 0) // Atiende la granja cada seis horas.
                    continue;
                _business.HarvestAll();
                _business.RefillFeeder(feeder);
                if (_business.Inventory.AmountOf(_hay) < 60f)
                    _business.Buy(_hay, 100f);
                int day = _business.Ledger.Today.day;
                if (shopDay == 0 && _business.Ledger.CanPay(95000) && _construction.PlaceObject(_shop, new Vector2(30f, 20f), 0f, out int _) == PlacementIssue.None)
                    shopDay = day;
                float keep = shopDay > 0 ? 90f : 0f;
                _business.Sell(_milk, _business.Inventory.AmountOf(_milk) - keep);
            }
            Debug.Log($"[Equilibrio] Tienda el día {shopDay}. Saldo en € los días 1, 5, 10, 20 y 30: {string.Join(", ", new[] { 1, 5, 10, 20, 30 }.Select(d => balances[d - 1] / 100))}");
            Assert.That(balances.Min(), Is.GreaterThan(0), "Nunca entra en números rojos");
            Assert.That(shopDay, Is.InRange(4, 14), "La tienda es la primera meta");
            Assert.That(balances[6], Is.LessThan(300000), "Sin fortunas la primera semana");
            Assert.That(balances[29], Is.InRange(100000, 800000));
            Assert.That(_animals.Animals.All(a => a.vitals.health > 0.95f), Is.True);
        }
    }
}
