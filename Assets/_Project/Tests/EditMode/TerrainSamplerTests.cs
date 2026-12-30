using ImperioAnimal.Core;
using ImperioAnimal.World;
using NUnit.Framework;
using UnityEngine;

namespace ImperioAnimal.Tests.EditMode
{
    public sealed class TerrainSamplerTests
    {
        WorldDefinition _world;
        TerrainSampler _sampler;

        [SetUp]
        public void SetUp()
        {
            _world = ScriptableObject.CreateInstance<WorldDefinition>();
            _sampler = new TerrainSampler(_world);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_world);

        [Test]
        public void SameSeed_GivesSameWorld()
        {
            var again = new TerrainSampler(_world);
            for (int i = 0; i < 200; i++)
            {
                float x = Noise.Hash01(i, 0, 1) * 1400f - 700f, z = Noise.Hash01(i, 1, 1) * 1400f - 700f;
                Assert.That(again.Height(x, z), Is.EqualTo(_sampler.Height(x, z)));
            }
        }

        [Test]
        public void DifferentSeed_GivesDifferentWorld()
        {
            float before = _sampler.Height(300f, 300f);
            _world.seed++;
            Assert.That(new TerrainSampler(_world).Height(300f, 300f), Is.Not.EqualTo(before).Within(0.01f));
        }

        [Test]
        public void RiverIsUnderWater_AlongTheWholeMap()
        {
            for (float z = -760f; z <= 760f; z += 10f)
                Assert.That(_sampler.Height(_sampler.RiverCenterX(z), z), Is.LessThan(_world.waterLevel), $"z = {z}");
        }

        [Test]
        public void StartingMeadow_IsDryAndBuildable()
        {
            for (int i = 0; i < 300; i++)
            {
                float angle = i * 2.4f, radius = Mathf.Sqrt(i / 300f) * _world.meadowRadius * 0.7f;
                float x = _world.meadowCenter.x + Mathf.Cos(angle) * radius, z = _world.meadowCenter.y + Mathf.Sin(angle) * radius;
                Assert.That(_sampler.Height(x, z), Is.GreaterThan(_world.waterLevel + 2f));
                Assert.That(_sampler.SlopeDegrees(x, z), Is.LessThan(8f));
            }
        }

        [Test]
        public void Terrain_IsContinuousAndInRange()
        {
            for (int i = 0; i < 4000; i++)
            {
                float x = Noise.Hash01(i, 0, 2) * 1530f - 765f, z = Noise.Hash01(i, 1, 2) * 1530f - 765f;
                float height = _sampler.Height(x, z);
                Assert.That(height, Is.InRange(0f, _world.maxHeight));
                Assert.That(Mathf.Abs(_sampler.Height(x + 0.05f, z) - height), Is.LessThan(0.5f), $"Salto en ({x}, {z})");
            }
        }

        [Test]
        public void GroundWeights_AlwaysAddUpToOne()
        {
            for (int i = 0; i < 1000; i++)
            {
                float x = Noise.Hash01(i, 0, 3) * 1500f - 750f, z = Noise.Hash01(i, 1, 3) * 1500f - 750f;
                GroundWeights w = _sampler.Ground(x, z, _sampler.Height(x, z), _sampler.SlopeDegrees(x, z));
                Assert.That(w.Grass + w.Meadow + w.Forest + w.Rock + w.Sand, Is.EqualTo(1f).Within(0.0001f));
                Assert.That(Mathf.Min(w.Grass, w.Meadow, w.Forest, w.Rock, w.Sand), Is.GreaterThanOrEqualTo(-0.0001f));
            }
        }

        [Test]
        public void PeriodicNoise_Tiles()
        {
            for (int i = 0; i < 50; i++)
            {
                float v = i * 0.37f;
                Assert.That(Noise.Fbm(v + 8f, v * 2f, 4, 5, 8), Is.EqualTo(Noise.Fbm(v, v * 2f, 4, 5, 8)).Within(0.001f));
            }
        }
    }
}
