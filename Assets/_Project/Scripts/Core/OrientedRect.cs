using UnityEngine;

namespace ImperioAnimal.Core
{
    /// <summary>Rectángulo girado en el plano XZ: huella de edificios, vallas y caminos.</summary>
    public readonly struct OrientedRect
    {
        public readonly Vector2 Center, HalfSize, AxisX, AxisY;

        /// <param name="yawDegrees">Giro alrededor del eje Y de Unity.</param>
        public OrientedRect(Vector2 center, Vector2 size, float yawDegrees)
        {
            float radians = yawDegrees * Mathf.Deg2Rad, cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            Center = center;
            HalfSize = size * 0.5f;
            AxisX = new Vector2(cos, -sin);
            AxisY = new Vector2(sin, cos);
        }

        public static OrientedRect FromSegment(Vector3 start, Vector3 end, float width)
        {
            var a = new Vector2(start.x, start.z);
            var b = new Vector2(end.x, end.z);
            Vector2 along = b - a;
            return new OrientedRect((a + b) * 0.5f, new Vector2(width, along.magnitude), Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg);
        }

        /// <summary>Punto del rectángulo; (-1, -1) y (1, 1) son esquinas opuestas.</summary>
        public Vector2 Point(float u, float v) => Center + AxisX * (HalfSize.x * u) + AxisY * (HalfSize.y * v);

        public bool Contains(Vector2 point, float margin = 0f)
        {
            Vector2 offset = point - Center;
            return Mathf.Abs(Vector2.Dot(offset, AxisX)) <= HalfSize.x + margin && Mathf.Abs(Vector2.Dot(offset, AxisY)) <= HalfSize.y + margin;
        }

        /// <param name="tolerance">Metros de solape que se perdonan, para poder adosar piezas.</param>
        public bool Overlaps(in OrientedRect other, float tolerance = 0f) =>
            !Separated(this, other, AxisX, tolerance) && !Separated(this, other, AxisY, tolerance)
            && !Separated(this, other, other.AxisX, tolerance) && !Separated(this, other, other.AxisY, tolerance);

        /// <summary>Rectángulo recto que lo contiene.</summary>
        public Rect Bounds(float margin = 0f)
        {
            var extent = new Vector2(
                Mathf.Abs(AxisX.x) * HalfSize.x + Mathf.Abs(AxisY.x) * HalfSize.y + margin,
                Mathf.Abs(AxisX.y) * HalfSize.x + Mathf.Abs(AxisY.y) * HalfSize.y + margin);
            return new Rect(Center - extent, extent * 2f);
        }

        static bool Separated(in OrientedRect a, in OrientedRect b, Vector2 axis, float tolerance) =>
            Mathf.Abs(Vector2.Dot(b.Center - a.Center, axis)) >= a.Reach(axis) + b.Reach(axis) - tolerance;

        float Reach(Vector2 axis) => Mathf.Abs(Vector2.Dot(AxisX, axis)) * HalfSize.x + Mathf.Abs(Vector2.Dot(AxisY, axis)) * HalfSize.y;
    }
}
