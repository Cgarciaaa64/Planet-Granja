using UnityEngine;

namespace ImperioAnimal.Core
{
    /// <summary>Lo que cualquier sistema necesita saber del suelo, sin depender de cómo está hecho el terreno.</summary>
    public interface IWorldGround
    {
        /// <summary>Zona en la que se mueve el jugador, en el plano XZ.</summary>
        Rect PlayableArea { get; }

        float WaterLevel { get; }

        /// <summary>Altura del terreno, en metros. Fuera del mapa devuelve el nivel del agua.</summary>
        float GetHeight(float x, float z);

        /// <summary>Primer punto de terreno o de agua que toca el rayo.</summary>
        bool TryRaycast(Ray ray, float maxDistance, out Vector3 point);
    }
}
