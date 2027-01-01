using System.Collections.Generic;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Construye mallas sólidas por piezas. Cada material es una submalla y la textura se mide en metros.</summary>
    sealed class SolidBuilder
    {
        const float TextureMeters = 2f;

        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<Material> _materials = new List<Material>();
        readonly List<List<int>> _triangles = new List<List<int>>();

        public Material[] Materials => _materials.ToArray();

        /// <summary>Caja por sus límites, sin girar.</summary>
        public void Box(Material material, float x0, float x1, float y0, float y1, float z0, float z1) =>
            Box(material, new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0), Quaternion.identity);

        /// <param name="turnTexture">Gira la textura 90°, para tablas tumbadas.</param>
        public void Box(Material material, Vector3 center, Vector3 size, Quaternion rotation, bool turnTexture = false)
        {
            Vector3 h = size * 0.5f;
            Vector3 x = rotation * Vector3.right, y = rotation * Vector3.up, z = rotation * Vector3.forward;
            Face(material, center + z * h.z, -x * h.x, y * h.y, turnTexture);
            Face(material, center - z * h.z, x * h.x, y * h.y, turnTexture);
            Face(material, center + x * h.x, z * h.z, y * h.y, turnTexture);
            Face(material, center - x * h.x, -z * h.z, y * h.y, turnTexture);
            Face(material, center + y * h.y, x * h.x, z * h.z, turnTexture);
            Face(material, center - y * h.y, x * h.x, -z * h.z, turnTexture);
        }

        /// <summary>Viga entre dos puntos.</summary>
        public void Beam(Material material, Vector3 from, Vector3 to, float width, float height)
        {
            Vector3 along = to - from;
            Vector3 up = Mathf.Abs(along.normalized.y) > 0.95f ? Vector3.forward : Vector3.up;
            Box(material, (from + to) * 0.5f, new Vector3(width, height, along.magnitude), Quaternion.LookRotation(along, up), true);
        }

        /// <summary>Muro con cualquier perfil convexo en XY (hastiales), entre dos valores de Z.</summary>
        public void Gable(Material material, Vector2[] profile, float z0, float z1)
        {
            Polygon(material, profile, z1, Vector3.forward);
            Polygon(material, profile, z0, Vector3.back);
        }

        /// <summary>Hastial perpendicular a X, visible por ambos lados. Puntos en (z, y).</summary>
        public void GableX(Material material, Vector2[] profile, float x)
        {
            foreach (Vector3 normal in new[] { Vector3.right, Vector3.left })
            {
                int v = _vertices.Count;
                foreach (Vector2 p in profile)
                    Vertex(new Vector3(x, p.y, p.x), normal, p / TextureMeters);
                for (int i = 1; i < profile.Length - 1; i++)
                    AddFacing(Triangles(material), v, v + i, v + i + 1, normal);
            }
        }

        public void Cylinder(Material material, Vector3 bottom, float height, float radius, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var n0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var n1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = bottom + n0 * radius, b1 = bottom + n1 * radius, up = Vector3.up * height;
                int v = _vertices.Count;
                float u0 = a0 * radius / TextureMeters, u1 = a1 * radius / TextureMeters;
                Vertex(b0, n0, new Vector2(u0, 0f));
                Vertex(b0 + up, n0, new Vector2(u0, height / TextureMeters));
                Vertex(b1 + up, n1, new Vector2(u1, height / TextureMeters));
                Vertex(b1, n1, new Vector2(u1, 0f));
                Triangles(material).AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });

                int c = _vertices.Count;
                Vertex(bottom + up, Vector3.up, Vector2.zero);
                Vertex(b1 + up, Vector3.up, new Vector2(n1.x, n1.z) * radius / TextureMeters);
                Vertex(b0 + up, Vector3.up, new Vector2(n0.x, n0.z) * radius / TextureMeters);
                Triangles(material).AddRange(new[] { c, c + 1, c + 2 });
            }
        }

        /// <summary>Cilindro en cualquier dirección, con las dos tapas ligeramente abombadas.</summary>
        public void Barrel(Material material, Vector3 from, Vector3 to, float radius, int sides, float dome = 0f)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 x = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, y = Vector3.Cross(x, axis);
            float length = Vector3.Distance(from, to);
            for (int i = 0; i < sides; i++)
            {
                Vector3 N(int k) => x * Mathf.Cos(k * Mathf.PI * 2f / sides) + y * Mathf.Sin(k * Mathf.PI * 2f / sides);
                Vector3 n0 = N(i), n1 = N(i + 1);
                int v = _vertices.Count;
                float u0 = i * 6.283f * radius / sides / TextureMeters, u1 = (i + 1) * 6.283f * radius / sides / TextureMeters;
                Vertex(from + n0 * radius, n0, new Vector2(u0, 0f));
                Vertex(to + n0 * radius, n0, new Vector2(u0, length / TextureMeters));
                Vertex(to + n1 * radius, n1, new Vector2(u1, length / TextureMeters));
                Vertex(from + n1 * radius, n1, new Vector2(u1, 0f));
                AddFacing(Triangles(material), v, v + 1, v + 2, n0);
                AddFacing(Triangles(material), v, v + 2, v + 3, n0);
                foreach ((Vector3 end, Vector3 outward) in new[] { (to, axis), (from, -axis) })
                {
                    int c = _vertices.Count;
                    Vertex(end + outward * dome, outward, Vector2.zero);
                    Vertex(end + n0 * radius, (outward + n0 * (dome > 0f ? 0.6f : 0f)).normalized, new Vector2(0.2f, 0f));
                    Vertex(end + n1 * radius, (outward + n1 * (dome > 0f ? 0.6f : 0f)).normalized, new Vector2(0f, 0.2f));
                    AddFacing(Triangles(material), c, c + 1, c + 2, outward);
                }
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.subMeshCount = _triangles.Count;
            for (int i = 0; i < _triangles.Count; i++)
                mesh.SetTriangles(_triangles[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Cara rectangular. La normal es «arriba × lado» visto desde fuera.</summary>
        void Face(Material material, Vector3 center, Vector3 side, Vector3 up, bool turnTexture)
        {
            Vector3 normal = Vector3.Cross(side, up).normalized * -1f;
            float w = side.magnitude / TextureMeters, h = up.magnitude / TextureMeters;
            // Desfase por posición: evita que piezas iguales muestren la misma veta.
            var offset = new Vector2(center.x * 0.37f + center.z * 0.53f, center.y * 0.29f + center.z * 0.17f);
            int v = _vertices.Count;
            foreach ((float s, float t) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
            {
                Vector2 uv = turnTexture ? new Vector2(t * h, s * w) : new Vector2(s * w, t * h);
                Vertex(center + side * s + up * t, normal, uv + offset);
            }
            Triangles(material).AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
        }

        void Polygon(Material material, Vector2[] profile, float z, Vector3 normal)
        {
            int v = _vertices.Count;
            foreach (Vector2 p in profile)
                Vertex(new Vector3(p.x, p.y, z), normal, p / TextureMeters);
            for (int i = 1; i < profile.Length - 1; i++)
                AddFacing(Triangles(material), v, v + i, v + i + 1, normal);
        }

        void AddFacing(List<int> list, int a, int b, int c, Vector3 normal)
        {
            bool facing = Vector3.Dot(Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]), normal) > 0f;
            list.AddRange(facing ? new[] { a, b, c } : new[] { a, c, b });
        }

        void Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            // r = 0: sin viento. b: más oscuro cerca del suelo.
            _colors.Add(new Color(0f, 0f, Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(position.y / 0.9f)), 1f));
        }

        List<int> Triangles(Material material)
        {
            int index = _materials.IndexOf(material);
            if (index < 0)
            {
                index = _materials.Count;
                _materials.Add(material);
                _triangles.Add(new List<int>());
            }
            return _triangles[index];
        }
    }
}
