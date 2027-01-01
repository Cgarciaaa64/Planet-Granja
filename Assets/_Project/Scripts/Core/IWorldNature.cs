using System;
using System.Collections.Generic;
using UnityEngine;

namespace ImperioAnimal.Core
{
    /// <summary>Árboles, arbustos y rocas que se pueden retirar para construir.</summary>
    public interface IVegetation
    {
        /// <summary>Añade los identificadores de las plantas presentes en la zona.</summary>
        void FindInArea(in OrientedRect area, float margin, List<int> results);

        void SetRemoved(int id, bool removed);

        /// <summary>Añade los troncos y rocas de la zona como círculos: x, z y radio.</summary>
        void CollectTrunks(Rect area, List<Vector3> circles);
    }

    /// <summary>Hierba del suelo, que desaparece bajo lo construido.</summary>
    public interface IGroundCover
    {
        /// <summary>Vuelve a calcular la hierba de una zona preguntando qué puntos están cubiertos.</summary>
        void Refresh(Rect area, Func<Vector2, bool> isCovered);
    }
}
