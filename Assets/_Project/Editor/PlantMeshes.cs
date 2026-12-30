using System;
using System.Collections.Generic;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Acumula geometría con dos submallas: corteza (0) y hojas (1).</summary>
    sealed class PlantBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<int>[] _triangles = { new List<int>(), new List<int>() };

        public int Vertex(Vector3 position, Vector3 normal, Vector2 uv, Color color)
        {
            _vertices.Add(position);
            _normals.Add(normal.normalized);
            _uvs.Add(uv);
            _colors.Add(color);
            return _vertices.Count - 1;
        }

        public void Quad(int submesh, int a, int b, int c, int d) =>
            _triangles[submesh].AddRange(new[] { a, b, c, a, c, d });

        /// <summary>Tubo que sigue una línea quebrada; tronco o rama.</summary>
        public void Tube(Vector3[] path, float startRadius, float endRadius, int sides, Func<Vector3, Color> color)
        {
            int first = _vertices.Count;
            float length = 0f;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 forward = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 right = Vector3.Cross(forward, Mathf.Abs(forward.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 up = Vector3.Cross(right, forward);
                float radius = Mathf.Lerp(startRadius, endRadius, i / (path.Length - 1f));
                if (i > 0)
                    length += Vector3.Distance(path[i], path[i - 1]);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    Vector3 normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    Vertex(path[i] + normal * radius, normal, new Vector2(s / (float)sides * 2f, length / 2.5f), color(path[i]));
                }
            }
            for (int i = 0; i < path.Length - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = first + i * (sides + 1) + s, b = a + sides + 1;
                    Quad(0, a, a + 1, b + 1, b);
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
            bool bark = _triangles[0].Count > 0;
            mesh.subMeshCount = bark ? 2 : 1;
            if (bark)
                mesh.SetTriangles(_triangles[0], 0);
            mesh.SetTriangles(_triangles[1], bark ? 1 : 0);
            mesh.RecalculateBounds();
            // Margen para el viento, que mueve los vértices en la GPU.
            Bounds bounds = mesh.bounds;
            bounds.Expand(1f);
            mesh.bounds = bounds;
            return mesh;
        }
    }

    /// <summary>Plantas y rocas provisionales, con tres niveles de detalle que comparten el mismo esqueleto.</summary>
    static class PlantMeshes
    {
        public struct Broadleaf
        {
            public float Height, CrownRadius, CrownBase, TrunkRadius, CardSize;
            public int Branches, Cards;
        }

        public static Mesh CreateBroadleaf(string name, int seed, Broadleaf p, int lod)
        {
            var random = new System.Random(seed);
            var builder = new PlantBuilder();
            float Rnd(float min, float max) => min + (float)random.NextDouble() * (max - min);

            Color BarkColor(Vector3 at) => new Color(Sway(at.y, p.Height), 0f, Mathf.Lerp(0.55f, 0.9f, at.y / p.Height), 1f);

            var trunk = new Vector3[6];
            for (int i = 1; i < trunk.Length; i++)
                trunk[i] = trunk[i - 1] + new Vector3(Rnd(-0.22f, 0.22f), p.Height * 0.82f / (trunk.Length - 1), Rnd(-0.22f, 0.22f));
            trunk[0] = Vector3.down * 0.4f;
            int[] trunkSides = { 9, 6, 4 };
            builder.Tube(trunk, p.TrunkRadius, p.TrunkRadius * 0.22f, trunkSides[lod], BarkColor);

            var tips = new List<Vector3> { trunk[^1] };
            float azimuth = Rnd(0f, 6.28f);
            for (int b = 0; b < p.Branches; b++)
            {
                float t = (b + 0.5f) / p.Branches;
                azimuth += 2.4f + Rnd(-0.35f, 0.35f);
                float at = Mathf.Lerp(p.CrownBase, 0.98f, t) * (trunk.Length - 1);
                int segment = Mathf.Min((int)at, trunk.Length - 2);
                Vector3 start = Vector3.Lerp(trunk[segment], trunk[segment + 1], at - segment);
                float reach = p.CrownRadius * Mathf.Sin(Mathf.Lerp(0.95f, 2.75f, t)) * Rnd(0.8f, 1.1f);
                var direction = new Vector3(Mathf.Cos(azimuth), Mathf.Lerp(0.35f, 1.1f, t), Mathf.Sin(azimuth));
                Vector3 mid = start + direction * reach * 0.5f, end = start + direction * reach + Vector3.up * reach * 0.12f;
                float radius = p.TrunkRadius * Mathf.Lerp(0.42f, 0.18f, t);
                if (lod < 2)
                    builder.Tube(new[] { start, mid, end }, radius, radius * 0.25f, lod == 0 ? 5 : 3, BarkColor);
                tips.Add(end);
                tips.Add(Vector3.Lerp(mid, end, 0.45f));
                for (int k = 0; k < 2; k++)
                {
                    Vector3 twig = Vector3.Lerp(mid, end, Rnd(0f, 0.6f)) + new Vector3(Rnd(-1f, 1f), Rnd(0.1f, 0.8f), Rnd(-1f, 1f)) * (reach * 0.42f);
                    if (lod == 0)
                        builder.Tube(new[] { mid, twig }, radius * 0.45f, radius * 0.15f, 3, BarkColor);
                    tips.Add(twig);
                }
            }

            var center = Vector3.zero;
            foreach (Vector3 tip in tips)
                center += tip;
            center /= tips.Count;

            int[] stride = { 1, 3, 10 };
            float[] grow = { 1f, 1.55f, 2.5f };
            for (int i = 0; i < p.Cards; i++)
            {
                Vector3 scatter = new Vector3(Rnd(-1f, 1f), Rnd(-0.7f, 0.8f), Rnd(-1f, 1f)) * (p.CrownRadius * 0.3f);
                Vector3 position = tips[i % tips.Count] + scatter;
                Quaternion rotation = Quaternion.LookRotation((position - center).normalized + new Vector3(Rnd(-0.9f, 0.9f), Rnd(-0.6f, 0.9f), Rnd(-0.9f, 0.9f)), Vector3.up) * Quaternion.Euler(0f, 0f, Rnd(0f, 360f));
                float size = p.CardSize * Rnd(0.8f, 1.2f), phase = Rnd(0f, 1f);
                if (i % stride[lod] == 0)
                    LeafCard(builder, position, rotation, size * grow[lod], center, p.CrownRadius, p.Height, phase);
            }
            return builder.Build(name);
        }

        public static Mesh CreateShrub(string name, int seed, float radius, int cards, int lod)
        {
            var random = new System.Random(seed);
            var builder = new PlantBuilder();
            float Rnd(float min, float max) => min + (float)random.NextDouble() * (max - min);
            var center = new Vector3(0f, radius * 0.35f, 0f);
            int stride = lod == 0 ? 1 : 4;
            for (int i = 0; i < cards; i++)
            {
                Vector3 direction = new Vector3(Rnd(-1f, 1f), Rnd(0.05f, 1f), Rnd(-1f, 1f)).normalized;
                Vector3 position = Vector3.Scale(direction, new Vector3(1f, 0.85f, 1f)) * (radius * Rnd(0.45f, 0.85f)) + Vector3.up * 0.1f;
                Quaternion rotation = Quaternion.LookRotation(direction + new Vector3(Rnd(-0.6f, 0.6f), Rnd(-0.4f, 0.6f), Rnd(-0.6f, 0.6f)), Vector3.up) * Quaternion.Euler(0f, 0f, Rnd(0f, 360f));
                float size = radius * Rnd(0.75f, 1.05f), phase = Rnd(0f, 1f);
                if (i % stride == 0)
                    LeafCard(builder, position, rotation, size * (lod == 0 ? 1f : 1.7f), center, radius, radius * 3f, phase);
            }
            return builder.Build(name);
        }

        public static Mesh CreatePine(string name, int seed, float height, float radius, int lod)
        {
            var random = new System.Random(seed);
            var builder = new PlantBuilder();
            float Rnd(float min, float max) => min + (float)random.NextDouble() * (max - min);

            Color BarkColor(Vector3 at) => new Color(Sway(at.y, height), 0f, 0.6f, 1f);
            var top = new Vector3(Rnd(-0.25f, 0.25f), height * 0.97f, Rnd(-0.25f, 0.25f));
            int[] sides = { 8, 5, 3 };
            builder.Tube(new[] { Vector3.down * 0.4f, top * 0.5f, top }, height * 0.017f + 0.06f, 0.02f, sides[lod], BarkColor);

            int whorls = Mathf.RoundToInt(height / 0.55f);
            int[] stride = { 1, 2, 4 };
            int[] arms = { 6, 5, 4 };
            float[] widen = { 0.8f, 1.15f, 1.7f };
            for (int w = 0; w < whorls; w++)
            {
                float t = w / (whorls - 1f);
                float spin = Rnd(0f, 6.28f), jitter = Rnd(0.85f, 1.12f);
                if (w % stride[lod] != 0 && w != whorls - 1)
                    continue;
                float y = Mathf.Lerp(height * 0.13f, height * 0.985f, t);
                float reach = (radius * Mathf.Pow(1f - t, 0.82f) + 0.28f) * jitter * (lod == 2 ? 1.12f : 1f);
                float droop = Mathf.Lerp(0.42f, -0.55f, t * t);
                for (int a = 0; a < arms[lod]; a++)
                {
                    float angle = spin + a * Mathf.PI * 2f / arms[lod] + (lod == 0 ? Mathf.Sin(w * 7f + a * 3f) * 0.2f : 0f);
                    var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var tangent = new Vector3(-outward.z, 0f, outward.x);
                    if (lod == 0)
                    {
                        PineArm(builder, y, outward, tangent, reach, droop, widen[lod], 0.55f, t, height);
                        PineArm(builder, y, outward, tangent, reach, droop, widen[lod], -0.55f, t, height);
                    }
                    else
                    {
                        PineArm(builder, y, outward, tangent, reach, droop, widen[lod], a % 2 == 0 ? 0.4f : -0.4f, t, height);
                    }
                }
            }
            return builder.Build(name);
        }

        /// <summary>Mata de hierba: tarjetas cruzadas con normales hacia arriba para iluminarse como el suelo.</summary>
        public static Mesh CreateTuft(string name, float width, float height)
        {
            var builder = new PlantBuilder();
            for (int i = 0; i < 3; i++)
            {
                float angle = i * Mathf.PI / 3f;
                var side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (width * 0.5f);
                Vector3 lean = new Vector3(-side.z, 0f, side.x) * 0.25f;
                var low = new Color(0f, i * 0.2f, 0.5f, 1f);
                var high = new Color(1f, i * 0.2f, 1f, 1f);
                int a = builder.Vertex(-side, Vector3.up, new Vector2(0f, 0f), low);
                int b = builder.Vertex(side, Vector3.up, new Vector2(1f, 0f), low);
                int c = builder.Vertex(side + lean + Vector3.up * height, Vector3.up, new Vector2(1f, 1f), high);
                int d = builder.Vertex(-side + lean + Vector3.up * height, Vector3.up, new Vector2(0f, 1f), high);
                builder.Quad(1, a, b, c, d);
            }
            return builder.Build(name);
        }

        public static Mesh CreateRock(string name, int seed, int subdivisions)
        {
            Icosphere(subdivisions, out List<Vector3> points, out List<int> triangles);
            var vertices = new Vector3[triangles.Count];
            var uvs = new Vector2[triangles.Count];
            var smooth = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                float bump = Noise.Fbm(p.x * 1.3f + p.y * 0.9f + 10f, p.z * 1.3f - p.y * 0.7f + 10f, 4, seed) * 0.55f;
                // Planos de corte: dan aristas en lugar de una patata.
                float radius = 1f + bump;
                for (int k = 0; k < 7; k++)
                {
                    Vector3 cut = new Vector3(Noise.Hash01(k, 0, seed) - 0.5f, Noise.Hash01(k, 1, seed) - 0.35f, Noise.Hash01(k, 2, seed) - 0.5f).normalized;
                    float facing = Vector3.Dot(p, cut);
                    if (facing > 0.2f)
                        radius = Mathf.Min(radius, (0.72f + 0.2f * Noise.Hash01(k, 3, seed)) / facing);
                }
                smooth[i] = Vector3.Scale(p * radius, new Vector3(1f, 0.68f, 0.85f));
            }
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = smooth[triangles[i]], b = smooth[triangles[i + 1]], c = smooth[triangles[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                n = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                for (int k = 0; k < 3; k++)
                {
                    Vector3 v = smooth[triangles[i + k]];
                    vertices[i + k] = v;
                    uvs[i + k] = (n.y > n.x && n.y > n.z ? new Vector2(v.x, v.z) : n.x > n.z ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y)) * 0.45f;
                }
            }
            var indices = new int[triangles.Count];
            var colors = new Color[triangles.Count];
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = i;
                // Sin viento (r = 0) y más oscura junto al suelo.
                colors[i] = new Color(0f, 0f, Mathf.InverseLerp(-0.6f, 0.3f, vertices[i].y), 1f);
            }
            var mesh = new Mesh { name = name, vertices = vertices, uv = uvs, colors = colors, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        static float Sway(float y, float height)
        {
            float t = Mathf.Clamp01(y / height);
            return t * t * 0.45f;
        }

        static void LeafCard(PlantBuilder builder, Vector3 position, Quaternion rotation, float size, Vector3 center, float crownRadius, float height, float phase)
        {
            Vector3 right = rotation * Vector3.right * (size * 0.5f), up = rotation * Vector3.up * (size * 0.5f);
            Vector3 bulge = rotation * Vector3.forward * (size * 0.12f);
            var corners = new[] { position - right - up, position + right - up, position + right + up, position - right + up };
            var uvs = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            var ids = new int[4];
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = corners[i] - bulge;
                Vector3 offset = corner - center;
                // Normal de la copa entera, no de la tarjeta: el árbol se ilumina como un volumen.
                Vector3 normal = offset.normalized + Vector3.up * 0.35f;
                float ao = Mathf.Clamp01(0.30f + 0.62f * offset.magnitude / crownRadius + 0.22f * offset.y / crownRadius);
                ids[i] = builder.Vertex(corner, normal, uvs[i], new Color(Sway(corner.y, height) + 0.1f, phase, ao, 1f));
            }
            builder.Quad(1, ids[0], ids[1], ids[2], ids[3]);
        }

        static void PineArm(PlantBuilder builder, float y, Vector3 outward, Vector3 tangent, float reach, float droop, float widen, float roll, float t, float height)
        {
            float half = reach * 0.5f * widen;
            Vector3 side = (tangent + Vector3.up * roll).normalized * half;
            int previousA = -1, previousB = -1;
            for (int i = 0; i < 3; i++)
            {
                float s = i * 0.5f;
                Vector3 center = Vector3.up * (y - droop * reach * s * (0.4f + 0.6f * s)) + outward * (reach * s);
                float ao = Mathf.Lerp(0.32f, 1f, s) * Mathf.Lerp(0.75f, 1f, t);
                var color = new Color(Sway(y, height) + 0.12f * s, t, ao, 1f);
                Vector3 normal = outward * (0.35f + 0.5f * s) + Vector3.up * 0.75f;
                int a = builder.Vertex(center - side, normal, new Vector2(0f, s), color);
                int b = builder.Vertex(center + side, normal, new Vector2(1f, s), color);
                if (i > 0)
                    builder.Quad(1, previousA, previousB, b, a);
                previousA = a;
                previousB = b;
            }
        }

        static void Icosphere(int subdivisions, out List<Vector3> points, out List<int> triangles)
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            points = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            for (int i = 0; i < points.Count; i++)
                points[i] = points[i].normalized;
            triangles = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdivisions; s++)
            {
                var middles = new Dictionary<(int, int), int>();
                var next = new List<int>(triangles.Count * 4);
                List<Vector3> list = points;
                int Middle(int a, int b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    if (!middles.TryGetValue(key, out int index))
                    {
                        index = list.Count;
                        list.Add(((list[a] + list[b]) * 0.5f).normalized);
                        middles[key] = index;
                    }
                    return index;
                }
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                triangles = next;
            }
        }
    }
}
