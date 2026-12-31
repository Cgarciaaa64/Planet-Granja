using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Construction
{
    /// <summary>Malla de un tramo de camino pegada al terreno. El shader redondea los extremos y difumina el borde.</summary>
    public static class PathMesh
    {
        const float Spacing = 0.7f;
        const float Lift = 0.05f;

        public static Mesh Build(Vector3 start, Vector3 end, float width, IWorldGround ground)
        {
            var from = new Vector2(start.x, start.z);
            Vector2 along = new Vector2(end.x, end.z) - from;
            float length = Mathf.Max(0.01f, along.magnitude), half = width * 0.5f;
            along /= length;
            var across = new Vector2(along.y, -along.x);

            int columns = Mathf.CeilToInt(width / Spacing) + 1, rows = Mathf.CeilToInt((length + width) / Spacing) + 1;
            var vertices = new Vector3[columns * rows];
            var normals = new Vector3[vertices.Length];
            var local = new Vector2[vertices.Length];
            var size = new Vector2[vertices.Length];
            for (int r = 0; r < rows; r++)
            {
                float v = Mathf.Lerp(-half, length + half, r / (rows - 1f));
                for (int c = 0; c < columns; c++)
                {
                    float u = Mathf.Lerp(-half, half, c / (columns - 1f));
                    Vector2 p = from + along * v + across * u;
                    int i = r * columns + c;
                    vertices[i] = new Vector3(p.x - start.x, ground.GetHeight(p.x, p.y) + Lift - start.y, p.y - start.z);
                    float dx = ground.GetHeight(p.x + 0.5f, p.y) - ground.GetHeight(p.x - 0.5f, p.y);
                    float dz = ground.GetHeight(p.x, p.y + 0.5f) - ground.GetHeight(p.x, p.y - 0.5f);
                    normals[i] = new Vector3(-dx, 1f, -dz).normalized;
                    local[i] = new Vector2(u, v);
                    size[i] = new Vector2(half, length);
                }
            }

            var triangles = new int[(columns - 1) * (rows - 1) * 6];
            int t = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < columns - 1; c++)
                {
                    int a = r * columns + c, b = a + columns;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                }
            }
            var mesh = new Mesh { name = "Camino", vertices = vertices, normals = normals, uv = local, uv2 = size, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
