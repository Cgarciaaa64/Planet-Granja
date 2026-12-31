using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Tests.EditMode
{
    sealed class FlatGround : IWorldGround
    {
        public float Height = 20f;
        public System.Func<float, float, float> Shape;
        public Rect PlayableArea => new Rect(-500f, -500f, 1000f, 1000f);
        public float WaterLevel => 12f;
        public float GetHeight(float x, float z) => Shape?.Invoke(x, z) ?? Height;

        public bool TryRaycast(Ray ray, float maxDistance, out Vector3 point)
        {
            bool hit = new Plane(Vector3.up, new Vector3(0f, Height, 0f)).Raycast(ray, out float enter);
            point = ray.GetPoint(enter);
            return hit;
        }
    }
}
