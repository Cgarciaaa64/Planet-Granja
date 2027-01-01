using System;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>Estado biológico de un animal. 1 es lo mejor en todos los valores salvo la leche, que son litros.</summary>
    [Serializable]
    public struct Vitals
    {
        public float food;
        public float water;
        public float energy;
        public float health;
        public float milk;
    }

    /// <summary>Cambio por hora de cada necesidad según lo que hace el animal.</summary>
    public readonly struct VitalRates
    {
        public readonly float Food, Water, Energy;

        public VitalRates(float food, float water, float energy)
        {
            Food = food;
            Water = water;
            Energy = energy;
        }
    }

    /// <summary>
    /// Avanza las necesidades un tiempo cualquiera de forma exacta: un paso de una hora da el mismo resultado
    /// que sesenta de un minuto. Es lo que permite calcular de tarde en tarde a los animales lejanos.
    /// </summary>
    public static class VitalsModel
    {
        public const float MinHealth = 0.05f;
        const float WellFed = 0.4f;
        const float Hungry = 0.15f;
        const float Recovering = 0.3f;
        const float Epsilon = 0.00001f;

        static readonly float[] Levels = { 0f, Hungry, Recovering, WellFed, 1f };

        /// <summary>Fracción de la producción normal de leche: 1, la mitad o nada.</summary>
        public static float MilkQuality(in Vitals v)
        {
            float worst = Mathf.Min(v.food, v.water);
            return v.health < 0.5f || worst <= Hungry ? 0f : worst <= WellFed ? 0.5f : 1f;
        }

        public static void Advance(ref Vitals v, SpeciesDefinition species, in VitalRates rates, float hours)
        {
            // Dentro de cada tramo todo cambia en línea recta; se corta en cada umbral que altera los ritmos.
            for (int guard = 0; hours > 0f && guard < 64; guard++)
            {
                float food = Held(v.food, rates.Food, 0f), water = Held(v.water, rates.Water, 0f), energy = Held(v.energy, rates.Energy, 0f);
                Vitals next = v;
                next.food += Math.Sign(food) * Epsilon;
                next.water += Math.Sign(water) * Epsilon;

                bool starving = next.food <= Epsilon || next.water <= Epsilon;
                bool recovering = next.food > Recovering && next.water > Recovering;
                float health = Held(v.health, starving ? -species.healthLoss : recovering ? species.healthGain : 0f, MinHealth);
                next.health += Math.Sign(health) * Epsilon;
                float milk = v.milk >= species.milkCapacity ? 0f : species.milkPerHour * MilkQuality(next);

                float step = hours;
                foreach (float level in Levels)
                {
                    step = Mathf.Min(step, TimeTo(v.food, food, level));
                    step = Mathf.Min(step, TimeTo(v.water, water, level));
                    step = Mathf.Min(step, TimeTo(v.energy, energy, level));
                }
                step = Mathf.Min(step, TimeTo(v.health, health, 0.5f), TimeTo(v.health, health, MinHealth), TimeTo(v.health, health, 1f));
                step = Mathf.Min(step, TimeTo(v.milk, milk, species.milkCapacity));

                v.food = Mathf.Clamp01(v.food + food * step);
                v.water = Mathf.Clamp01(v.water + water * step);
                v.energy = Mathf.Clamp01(v.energy + energy * step);
                v.health = Mathf.Clamp(v.health + health * step, MinHealth, 1f);
                v.milk = Mathf.Min(v.milk + milk * step, species.milkCapacity);
                hours -= step;
            }
        }

        static float Held(float value, float rate, float minimum) =>
            (rate < 0f && value <= minimum) || (rate > 0f && value >= 1f) ? 0f : rate;

        static float TimeTo(float value, float rate, float level)
        {
            float distance = level - value;
            return rate == 0f || Math.Abs(distance) <= Epsilon || Math.Sign(distance) != Math.Sign(rate) ? float.PositiveInfinity : distance / rate;
        }
    }
}
