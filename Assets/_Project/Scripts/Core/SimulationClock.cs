using System;

namespace ImperioAnimal.Core
{
    /// <summary>Tiempo del juego. A velocidad normal, un segundo real es un minuto en la granja.</summary>
    public sealed class SimulationClock
    {
        public const float SecondsPerHour = 60f;
        const double StartHour = 8.0;

        /// <summary>Horas transcurridas desde el principio del primer día.</summary>
        public double Hours { get; private set; } = StartHour;

        /// <summary>0 = pausa, 1 = normal.</summary>
        public float Speed { get; private set; } = 1f;

        public int Day => (int)(Hours / 24.0) + 1;
        public int HourOfDay => (int)(Hours % 24.0);
        public int Minute => (int)(Hours * 60.0 % 60.0);

        public event Action SpeedChanged;

        public void SetSpeed(float speed)
        {
            if (Speed == speed)
                return;
            Speed = speed;
            SpeedChanged?.Invoke();
        }

        /// <returns>Segundos de simulación que hay que avanzar.</returns>
        public float Advance(float realSeconds)
        {
            float seconds = realSeconds * Speed;
            Hours += seconds / SecondsPerHour;
            return seconds;
        }

        public void Restore(double hours) => Hours = hours > 0.0 ? hours : StartHour;
    }
}
