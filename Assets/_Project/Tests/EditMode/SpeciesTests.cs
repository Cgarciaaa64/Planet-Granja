using System.Collections.Generic;
using System.Linq;
using ImperioAnimal.Animals;
using ImperioAnimal.Construction;
using ImperioAnimal.Economy;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ImperioAnimal.Tests.EditMode
{
    /// <summary>Pruebas con las fichas reales del juego: si se cambia un número que desequilibra una especie, fallan.</summary>
    public sealed class SpeciesTests
    {
        const int Count = 4;
        static readonly string[] Ids = { "cow", "sheep", "goat", "pig", "hen" };
        static readonly Rect Pen = new Rect(-12f, -12f, 24f, 24f);

        BuildableCatalog _catalog;
        EconomySettings _economy;
        SimulationSettings _settings;
        ConstructionSession _construction;
        FacilityRegistry _facilities;
        AnimalSimulation _animals;
        FarmBusiness _business;

        static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Settings/" + path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        static SpeciesDefinition Species(string id) => Load<SpeciesDefinition>($"Species/{id}.asset");

        [SetUp]
        public void SetUp()
        {
            _catalog = Load<BuildableCatalog>("Construction/BuildableCatalog.asset");
            _economy = Load<EconomySettings>("Economy/EconomySettings.asset");
            _settings = Load<SimulationSettings>("SimulationSettings.asset");
            var ground = new FlatGround();
            var vegetation = new ConstructionTests.FakeVegetation();
            _construction = new ConstructionSession(_catalog, ground, vegetation);
            _facilities = new FacilityRegistry(_construction.State);
            _animals = new AnimalSimulation(Ids.Select(Species), ground, new NavGrid(ground, new FarmObstacles(_construction.State, vegetation)), _facilities, _settings, p => !_construction.State.IsGroundCovered(p));
            _business = new FarmBusiness(_economy, _construction.State, _animals);
            Vector3[] corners = { new Vector3(Pen.xMin, 0f, Pen.yMin), new Vector3(Pen.xMax, 0f, Pen.yMin), new Vector3(Pen.xMax, 0f, Pen.yMax), new Vector3(Pen.xMin, 0f, Pen.yMax) };
            for (int i = 0; i < 4; i++)
                Assert.That(_construction.PlaceLine(_catalog.Get("fence-wood"), corners[i], corners[(i + 1) % 4]), Is.EqualTo(PlacementIssue.None));
        }

        int Place(string id, float x, float z)
        {
            Assert.That(_construction.PlaceObject(_catalog.Get(id), new Vector2(x, z), 0f, out int piece), Is.EqualTo(PlacementIssue.None), id);
            return piece;
        }

        /// <summary>Equipa el corral con lo que esta especie puede usar.</summary>
        int Equip(SpeciesDefinition species)
        {
            bool low = species.muzzleHeight < 0.85f;
            Place(low ? "low-drinker" : "drinker", -5f, 6f);
            Place(species.bodyRadius <= 0.3f ? "coop" : "shelter", 0f, -7f);
            return Place(species.feed == "grain" ? "low-feeder" : "feeder", 5f, 6f);
        }

        void AddAnimals(SpeciesDefinition species)
        {
            for (int i = 0; i < Count; i++)
                Assert.That(_animals.TryAdd(species, new Vector2(-4.5f + i * 3f, 0f), i * 80f, out _), Is.True);
        }

        void Run(float hours, float step, Vector3 viewer, int feeder, System.Action check = null)
        {
            double clock = 8.0;
            for (float t = 0f; t < hours * 60f; t += step)
            {
                _animals.Tick(step, viewer);
                if (_facilities.AmountIn(feeder) < 6f)
                    _facilities.Fill(feeder, 100f);
                check?.Invoke();
                clock += step / 60f;
            }
        }

        [Test]
        public void EverySpecies_IsComplete([ValueSource(nameof(Ids))] string id)
        {
            SpeciesDefinition s = Species(id);
            Assert.That(s.prefab, Is.Not.Null);
            Assert.That(s.icon, Is.Not.Null);
            Assert.That(s.farStanding != null && s.farGrazing != null && s.farLying != null, Is.True);
            Assert.That(s.farStanding.triangles.Length, Is.GreaterThan(1000));
            Assert.That(s.names.Distinct().Count(), Is.EqualTo(s.names.Length));
            Assert.That(s.names.Length, Is.GreaterThanOrEqualTo(12));
            Assert.That(_business.Find(s.feed).IsFeed, Is.True);
            if (s.product.Length > 0)
                Assert.That(_business.Find(s.product).IsProduct, Is.True);
            else
                Assert.That(s.pricePerKilo, Is.GreaterThan(0f), "Si no produce nada, se cría para vender");
            SkinnedMeshRenderer[] levels = s.prefab.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.That(levels.Length, Is.EqualTo(3));
            Assert.That(levels[2].sharedMesh.vertexCount, Is.LessThan(3500), "El nivel lejano debe ser ligero");
        }

        [Test]
        public void EverySpecies_ThrivesForThreeDays([ValueSource(nameof(Ids))] string id, [Values(0.1f, 5f)] float step)
        {
            SpeciesDefinition species = Species(id);
            int feeder = Equip(species);
            AddAnimals(species);
            float[] weights = _animals.Animals.Select(a => a.weight).ToArray();
            var seen = new HashSet<Activity>();
            Run(72f, step, step < 1f ? new Vector3(0f, 30f, 0f) : new Vector3(0f, 30f, 2000f), feeder, () =>
            {
                foreach (Animal animal in _animals.Animals)
                {
                    seen.Add(animal.Activity);
                    if (!Pen.Contains(animal.position))
                        Assert.Fail($"{animal.name} se ha escapado a {animal.position}");
                }
            });
            foreach (Animal animal in _animals.Animals)
            {
                Assert.That(animal.vitals.health, Is.EqualTo(1f).Within(0.01f), $"{animal.name}: alimento {animal.vitals.food:F2}, agua {animal.vitals.water:F2}");
                Assert.That(Mathf.Min(animal.vitals.food, animal.vitals.water), Is.GreaterThan(0.2f));
                if (species.product.Length > 0)
                    Assert.That(animal.vitals.product, Is.GreaterThan(species.productPerHour * 72f * 0.85f).Or.EqualTo(species.productCapacity).Within(0.01f));
            }
            Assert.That(seen, Is.EquivalentTo(new[] { Activity.Standing, Activity.Walking, Activity.Grazing, Activity.Eating, Activity.Drinking, Activity.Lying }), "Come, bebe, pasta, camina, descansa y espera");
            if (species.growthPerDay > 0f)
                Assert.That(_animals.Animals[0].weight - weights[0], Is.EqualTo(species.growthPerDay * 3f).Within(species.growthPerDay * 0.5f));
        }

        /// <summary>Cada especie debe recuperar su precio en un plazo razonable y costar algo mantenerla.</summary>
        [Test]
        public void EverySpecies_PaysForItself([ValueSource(nameof(Ids))] string id)
        {
            const float days = 12f;
            SpeciesDefinition species = Species(id);
            int feeder = Equip(species);
            AddAnimals(species);
            long startValue = _animals.Animals.Sum(_business.ResaleValue);
            float eaten = 0f, before = _facilities.AmountIn(feeder), income = 0f;
            int tick = 0;
            for (float t = 0f; t < days * 24f * 60f; t += 5f)
            {
                _animals.Tick(5f, new Vector3(0f, 30f, 2000f));
                eaten += Mathf.Max(0f, before - _facilities.AmountIn(feeder));
                if (_facilities.AmountIn(feeder) < 6f)
                    _facilities.Fill(feeder, 100f);
                before = _facilities.AmountIn(feeder);
                if (++tick % 72 != 0)
                    continue;
                foreach (KeyValuePair<ResourceDefinition, float> item in _business.HarvestAll())
                {
                    income += item.Value * item.Key.wholesalePrice;
                    _business.Inventory.Set(item.Key, 0f);
                }
            }
            if (species.growthPerDay > 0f)
                income += (_animals.Animals.Sum(_business.ResaleValue) - startValue) / 100f;
            float costs = eaten * _business.Find(species.feed).purchasePrice + species.dailyCare * Count * days;
            float profit = (income - costs) / (Count * days), payback = species.price / profit;
            Debug.Log($"[Equilibrio] {species.displayName}: ingresa {income / (Count * days):F2} €, cuesta {costs / (Count * days):F2} €, gana {profit:F2} € al día; recupera {species.price:F0} € en {payback:F0} días");
            Assert.That(profit, Is.GreaterThan(0f));
            Assert.That(payback, Is.InRange(8f, 40f));
        }

        // ---- Cría ----

        (Animal female, Animal male) AddPair(SpeciesDefinition species)
        {
            Assert.That(_animals.TryAdd(species, new Vector2(-4f, 0f), 0f, out Animal female), Is.True);
            Assert.That(_animals.TryAdd(species, new Vector2(3f, 1f), 90f, out Animal male, false), Is.True);
            return (female, male);
        }

        static readonly Vector3 NearView = new Vector3(0f, 30f, 0f), FarView = new Vector3(0f, 30f, 2000f);

        [Test]
        public void WithoutTheTreat_NobodyBreeds([ValueSource(nameof(Ids))] string id)
        {
            SpeciesDefinition species = Species(id);
            int feeder = Equip(species);
            AddPair(species);
            Run(10 * 24f, 5f, FarView, feeder);
            Assert.That(_animals.Animals.Count, Is.EqualTo(2));
            Assert.That(_animals.Animals.Any(a => a.IsPregnant || a.inSeason), Is.False);
        }

        [Test]
        public void OneTreat_GivesExactlyOneLitter_ThatGrowsUp([ValueSource(nameof(Ids))] string id, [Values(0.1f, 2f)] float step)
        {
            SpeciesDefinition species = Species(id);
            int feeder = Equip(species);
            (Animal female, Animal male) = AddPair(species);
            Vector3 view = step < 1f ? NearView : FarView;
            var births = new List<(Animal mother, Animal[] litter)>();
            bool courted = false, nursed = false;
            _animals.Born += (mother, litter) => births.Add((mother, litter.ToArray()));
            Assert.That(_animals.GiveBreedingTreat(female.id), Is.True);

            System.Action check = () =>
            {
                courted |= female.Activity == Activity.Courting && male.Activity == Activity.Courting;
                nursed |= _animals.Animals.Any(a => a.Activity == Activity.Nursing);
                foreach (Animal animal in _animals.Animals)
                {
                    if (!Pen.Contains(animal.position))
                        Assert.Fail($"{animal.name} fuera del corral");
                }
            };
            Run(12f, step, view, feeder, check);
            Assert.That(courted, Is.True, "Se han cortejado a la vez");
            Assert.That(female.IsPregnant, Is.True, "Preñada en menos de medio día");
            Assert.That(female.inSeason, Is.False);

            Run(species.gestationDays * 24f, step, view, feeder, check);
            Assert.That(births.Count, Is.EqualTo(1));
            Animal[] young = births[0].litter;
            Assert.That(young.Length, Is.InRange(species.litter.x, species.litter.y));
            Assert.That(young.All(a => a.mother == female.id && a.father == male.id), Is.True);
            Assert.That(young.All(a => a.Scale < 0.6f && !a.IsAdult && a.Productivity == 0f), Is.True);
            Assert.That(_animals.CheckBreeding(young[0]), Is.EqualTo(young[0].female ? BreedingIssue.TooYoung : BreedingIssue.NotPossible));

            Run((species.maturityDays + 0.6f) * 24f, step, view, feeder, check);
            Assert.That(births.Count, Is.EqualTo(1), "Un premio, un parto");
            Assert.That(nursed, Is.EqualTo(species.nurses));
            foreach (Animal animal in young)
            {
                Assert.That(animal.IsAdult, Is.True);
                Assert.That(animal.vitals.health, Is.GreaterThan(0.97f), $"{animal.name}: alimento {animal.vitals.food:F2}, agua {animal.vitals.water:F2}");
                Assert.That(animal.Scale, Is.GreaterThan(species.modelWeight > 0f ? 0.6f : 0.95f));
            }
        }

        [Test]
        public void Treat_IsRefusedWhenItMakesNoSense()
        {
            SpeciesDefinition cow = Species("cow");
            Assert.That(_animals.TryAdd(cow, new Vector2(-4f, 0f), 0f, out Animal female), Is.True);
            Assert.That(_animals.CheckBreeding(female), Is.EqualTo(BreedingIssue.NoMale));
            Assert.That(_animals.TryAdd(Species("sheep"), new Vector2(0f, 5f), 0f, out _, false), Is.True);
            Assert.That(_animals.CheckBreeding(female), Is.EqualTo(BreedingIssue.NoMale), "Tiene que ser de su especie");
            Assert.That(_animals.TryAdd(cow, new Vector2(4f, 0f), 0f, out Animal male, false), Is.True);
            Assert.That(_animals.CheckBreeding(male), Is.EqualTo(BreedingIssue.NotPossible));

            _business.Ledger.Record(-_business.Ledger.Balance, MoneyCategory.Feed);
            Assert.That(_business.GiveBreedingTreat(female.id), Is.False, "Sin dinero no hay premio");
            _business.Ledger.Record(100000, MoneyCategory.Shop);
            Assert.That(_business.GiveBreedingTreat(female.id), Is.True);
            Assert.That(_business.Ledger.Balance, Is.EqualTo(100000 - Money.FromEuros(cow.breedingCost)));
            Assert.That(_business.GiveBreedingTreat(female.id), Is.False, "No se paga dos veces");
            Assert.That(_animals.CheckBreeding(female), Is.EqualTo(BreedingIssue.AlreadyLooking));

            female.inSeason = false;
            female.vitals.health = 0.3f;
            Assert.That(_animals.CheckBreeding(female), Is.EqualTo(BreedingIssue.Weak));
        }

        [Test]
        public void LosingThePartner_DoesNotWasteTheTreat()
        {
            SpeciesDefinition goat = Species("goat");
            int feeder = Equip(goat);
            (Animal female, Animal male) = AddPair(goat);
            _animals.GiveBreedingTreat(female.id);
            for (int i = 0; i < 20000 && female.Activity != Activity.Courting; i++)
                _animals.Tick(0.1f, NearView);
            Assert.That(female.Activity, Is.EqualTo(Activity.Courting));
            _animals.Remove(male.id);
            Run(1f, 0.1f, NearView, feeder);
            Assert.That(female.IsPregnant, Is.False);
            Assert.That(female.inSeason, Is.True, "Sigue buscando");
            Assert.That(_animals.TryAdd(goat, new Vector2(3f, 1f), 0f, out _, false), Is.True);
            Run(12f, 0.1f, NearView, feeder);
            Assert.That(female.IsPregnant, Is.True);
        }

        [Test]
        public void SeparatedByAFence_SheKeepsWaiting()
        {
            SpeciesDefinition sheep = Species("sheep");
            int feeder = Equip(sheep);
            Assert.That(_animals.TryAdd(sheep, new Vector2(0f, 0f), 0f, out Animal female), Is.True);
            Assert.That(_animals.TryAdd(sheep, new Vector2(20f, 0f), 0f, out _, false), Is.True);
            _animals.GiveBreedingTreat(female.id);
            Run(8f, 0.5f, NearView, feeder);
            Assert.That(female.inSeason, Is.True);
            Assert.That(female.CannotReachMate, Is.True, "El jugador debe saber por qué no cría");
        }

        [Test]
        public void Pregnancy_SurvivesSavingAndLoading()
        {
            SpeciesDefinition cow = Species("cow");
            int feeder = Equip(cow);
            (Animal female, _) = AddPair(cow);
            _animals.GiveBreedingTreat(female.id);
            Run(24f, 1f, FarView, feeder);
            Assert.That(female.IsPregnant, Is.True);
            float left = female.gestationLeft;
            string json = JsonUtility.ToJson(_animals.Capture());
            _animals.Restore(JsonUtility.FromJson<HerdSnapshot>(json));
            Animal loaded = _animals.Animals.First(a => a.female);
            Assert.That(loaded.gestationLeft, Is.EqualTo(left).Within(0.0001f));
            int births = 0;
            _animals.Born += (_, litter) => births += litter.Count;
            Run(cow.gestationDays * 24f, 1f, FarView, feeder);
            Assert.That(births, Is.EqualTo(1));
        }

        /// <summary>Criar debe compensar, pero sin dejar en nada a la producción.</summary>
        [Test]
        public void Breeding_IsWorthIt_ButNotAFortune([ValueSource(nameof(Ids))] string id)
        {
            SpeciesDefinition s = Species(id);
            float young = (s.litter.x + s.litter.y) * 0.5f, cycle = 0.3f + s.gestationDays + s.recoveryDays;
            // Las crías se venden ya adultas; las que engordan, al peso con el que se compran.
            float value = s.pricePerKilo > 0f ? s.pricePerKilo * (s.birthWeight + s.growthPerDay * s.maturityDays) : s.price * s.resaleShare;
            float upkeep = s.maturityDays * (s.dailyCare + s.foodLoss * 24f * s.foodCapacity * 0.6f * _business.Find(s.feed).purchasePrice);
            float perDay = (young * (value - upkeep) - s.breedingCost) / cycle;
            Debug.Log($"[Equilibrio] Cría de {s.displayName.ToLower()}: premio {s.breedingCost:F0} €, {young:F1} crías, gana {perDay:F2} € al día por hembra");
            Assert.That(perDay, Is.GreaterThan(0f));
            Assert.That(perDay, Is.LessThan(s.price * 0.14f), "Se pagaría demasiado deprisa");
        }

        [Test]
        public void SmallAnimals_CannotUseTallTroughs()
        {
            Place("drinker", -5f, 6f);
            Place("low-drinker", 5f, 6f);
            Facility tall = _facilities.All.First(f => f.RimHeight > 0.5f), low = _facilities.All.First(f => f.RimHeight < 0.5f);
            Assert.That(tall.Serves(Species("cow")), Is.True);
            Assert.That(tall.Serves(Species("hen")), Is.False);
            Assert.That(tall.Serves(Species("pig")), Is.False);
            Assert.That(Ids.All(id => low.Serves(Species(id))), Is.True);
        }

        [Test]
        public void Coop_IsOnlyForHens_AndHasRoomForMany()
        {
            Place("coop", 0f, 0f);
            Facility coop = _facilities.All.Single();
            Assert.That(coop.Serves(Species("hen")), Is.True);
            Assert.That(coop.Serves(Species("sheep")), Is.False);
            Assert.That(coop.Slots.Length, Is.GreaterThanOrEqualTo(4));
        }

        [Test]
        public void Eggs_AreCollectedWhole_AndWoolNeedsToGrow()
        {
            Assert.That(_animals.TryAdd(Species("hen"), new Vector2(0f, 0f), 0f, out Animal hen), Is.True);
            hen.vitals.product = 2.7f;
            Assert.That(_business.Harvest(hen.id), Is.EqualTo(2f));
            Assert.That(hen.vitals.product, Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(_business.Harvest(hen.id), Is.Zero);

            Assert.That(_animals.TryAdd(Species("sheep"), new Vector2(4f, 0f), 0f, out Animal sheep), Is.True);
            sheep.vitals.product = 1f;
            Assert.That(_business.Harvest(sheep.id), Is.Zero, "Poca lana todavía");
            sheep.vitals.product = 4f;
            Assert.That(_business.Harvest(sheep.id), Is.EqualTo(4f));
            Assert.That(sheep.ProductLevel, Is.Zero, "Esquilada");
        }

        [Test]
        public void MixedHerd_SharesThePenWithoutTrouble()
        {
            Place("feeder", 7f, 7f);
            int grain = Place("low-feeder", -7f, 7f);
            Place("drinker", 7f, -7f);
            Place("low-drinker", -7f, -7f);
            int placed = 0;
            for (int i = 0; i < 15; i++)
            {
                if (_animals.TryAdd(Species(Ids[i % 5]), new Vector2(-6f + i % 5 * 3f, -3f + i / 5 * 3f), i * 50f, out _))
                    placed++;
            }
            Assert.That(placed, Is.EqualTo(15));
            Run(48f, 0.1f, new Vector3(0f, 30f, 0f), grain, () =>
            {
                foreach (Facility facility in _facilities.All)
                    _facilities.Fill(facility.Id, 1f);
                Assert.That(_animals.Animals.All(a => Pen.Contains(a.position)), Is.True);
            });
            foreach (Animal animal in _animals.Animals)
                Assert.That(animal.vitals.health, Is.GreaterThan(0.98f), $"{animal.name} ({animal.species}): alimento {animal.vitals.food:F2}, agua {animal.vitals.water:F2}");
        }

        [Test]
        public void MilkFromOlderSaves_BecomesTheNewProduct()
        {
            var old = JsonUtility.FromJson<HerdSnapshot>("{\"nextId\":2,\"animals\":[{\"id\":1,\"species\":\"cow\",\"name\":\"Lola\",\"female\":true,\"ageDays\":900,\"weight\":600,\"coatSeed\":5,\"position\":{\"x\":0,\"y\":0},\"heading\":0,\"vitals\":{\"food\":0.5,\"water\":0.5,\"energy\":0.5,\"health\":1,\"milk\":7.5},\"random\":123}],\"facilities\":[]}");
            Assert.That(_animals.Restore(old), Is.Zero);
            Assert.That(_animals.Animals[0].vitals.product, Is.EqualTo(7.5f));
            Assert.That(JsonUtility.ToJson(_animals.Capture()), Does.Contain("\"milk\":0"));
        }
    }
}
