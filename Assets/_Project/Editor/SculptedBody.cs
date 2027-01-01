using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>
    /// Modela un cuerpo fundiendo volúmenes redondeados y lo convierte en una malla continua con pesos de
    /// esqueleto. Cada volumen pertenece a un hueso, y cada vértice sigue a los huesos de los volúmenes más próximos.
    /// </summary>
    sealed class SculptedBody
    {
        public enum Region
        {
            Coat,
            Skin,
            Hoof,
            Horn,
        }

        struct Part
        {
            public Vector3 A, B, Squash;
            public float RadiusA, RadiusB, Blend;
            public int Bone;
            public bool Bumpy;
            public Region Region;
        }

        const float WeightSoftness = 0.045f;
        /// <summary>Tamaño respecto a una vaca: ajusta transiciones, oclusión y precisión.</summary>
        readonly float _scale;

        /// <summary>Los volúmenes que se añadan mientras sea verdadero tendrán bultos, como la lana.</summary>
        public bool Bumpy { get; set; }

        public SculptedBody(float scale = 1f) => _scale = scale;

        readonly List<Part> _parts = new List<Part>();

        /// <param name="squash">Escala de cada eje: 0,5 en X hace el volumen la mitad de ancho.</param>
        public void Add(int bone, Vector3 a, Vector3 b, float radiusA, float radiusB, float blend = 0.07f, Region region = Region.Coat, Vector3? squash = null) =>
            _parts.Add(new Part { A = a, B = b, RadiusA = radiusA, RadiusB = radiusB, Blend = blend, Bone = bone, Region = region, Squash = squash ?? Vector3.one, Bumpy = Bumpy });

        /// <summary>Añade el volumen y su simétrico; los huesos izquierdo y derecho pueden ser distintos.</summary>
        public void AddPair(int leftBone, int rightBone, Vector3 a, Vector3 b, float radiusA, float radiusB, float blend = 0.07f, Region region = Region.Coat, Vector3? squash = null)
        {
            Add(leftBone, a, b, radiusA, radiusB, blend, region, squash);
            Add(rightBone, new Vector3(-a.x, a.y, a.z), new Vector3(-b.x, b.y, b.z), radiusA, radiusB, blend, region, squash);
        }

        public Mesh Build(string name, float cell, Matrix4x4[] bindPoses, IReadOnlyList<(Vector3 center, Vector3 radius, int bone)> beads)
        {
            Bounds bounds = MeasureBounds(cell * 2f);
            Vector3Int size = Vector3Int.CeilToInt(bounds.size / cell) + Vector3Int.one;
            var field = new float[size.x * size.y * size.z];
            Parallel.For(0, size.z, z =>
            {
                for (int y = 0; y < size.y; y++)
                {
                    for (int x = 0; x < size.x; x++)
                        field[(z * size.y + y) * size.x + x] = Distance(bounds.min + new Vector3(x, y, z) * cell);
                }
            });

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Polygonize(field, size, bounds.min, cell, vertices, triangles);

            int count = vertices.Count;
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var regions = new Vector4[count];
            var weights = new BoneWeight[count];
            Parallel.For(0, count, i =>
            {
                Vector3 p = vertices[i];
                // Dos correcciones hacia la superficie exacta: la cuadrícula deja de notarse.
                for (int k = 0; k < 2; k++)
                    p -= Gradient(p) * Distance(p);
                positions[i] = p;
                normals[i] = Gradient(p);
                Describe(p, normals[i], out regions[i], out weights[i]);
            });

            var allPositions = new List<Vector3>(positions);
            var allNormals = new List<Vector3>(normals);
            var allRegions = new List<Vector4>(regions);
            var allWeights = new List<BoneWeight>(weights);
            foreach ((Vector3 center, Vector3 radius, int bone) in beads)
                AddBead(center, radius, bone, allPositions, allNormals, allRegions, allWeights, triangles);

            // El formato se decide antes de asignar triángulos: cambiarlo después los borra.
            var format = allPositions.Count < 65000 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32;
            var mesh = new Mesh { name = name, indexFormat = format };
            mesh.SetVertices(allPositions);
            mesh.SetNormals(allNormals);
            mesh.SetUVs(0, allRegions);
            mesh.SetUVs(1, allPositions);
            mesh.boneWeights = allWeights.ToArray();
            mesh.bindposes = bindPoses;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static float PartDistance(in Part part, Vector3 p)
        {
            Vector3 s = part.Squash;
            Vector3 a = part.A, b = part.B;
            Vector3 middle = (a + b) * 0.5f;
            Vector3 q = Divide(p - middle, s), qa = Divide(a - middle, s), qb = Divide(b - middle, s);
            Vector3 along = qb - qa;
            float length = along.sqrMagnitude, t = length < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(q - qa, along) / length);
            return ((q - qa - along * t).magnitude - Mathf.Lerp(part.RadiusA, part.RadiusB, t)) * Mathf.Min(s.x, Mathf.Min(s.y, s.z));
        }

        static Vector3 Divide(Vector3 v, Vector3 s) => new Vector3(v.x / s.x, v.y / s.y, v.z / s.z);

        float Distance(Vector3 p)
        {
            float relief = float.NaN, distance = float.PositiveInfinity;
            foreach (Part part in _parts)
            {
                float d = PartDistance(part, p);
                if (part.Bumpy)
                {
                    if (float.IsNaN(relief))
                        relief = Relief(p);
                    d -= relief;
                }
                if (float.IsPositiveInfinity(distance))
                {
                    distance = d;
                    continue;
                }
                float h = Mathf.Max(part.Blend - Mathf.Abs(distance - d), 0f) / part.Blend;
                distance = Mathf.Min(distance, d) - h * h * part.Blend * 0.25f;
            }
            return distance;
        }

        float Relief(Vector3 p)
        {
            Vector3 q = p * (6.5f / _scale);
            return 0.022f * _scale * (Core.Noise.Gradient(q.x + q.y * 0.6f, q.z + q.y * 0.5f, 41) + 0.6f * Core.Noise.Gradient(q.z * 2f - q.x, q.y * 2f + q.x * 0.5f, 42));
        }

        Vector3 Gradient(Vector3 p)
        {
            float e = 0.004f * _scale;
            var g = new Vector3(
                Distance(p + Vector3.right * e) - Distance(p - Vector3.right * e),
                Distance(p + Vector3.up * e) - Distance(p - Vector3.up * e),
                Distance(p + Vector3.forward * e) - Distance(p - Vector3.forward * e));
            return g.normalized;
        }

        void Describe(Vector3 p, Vector3 normal, out Vector4 region, out BoneWeight weight)
        {
            float nearest = float.PositiveInfinity;
            var distances = new float[_parts.Count];
            for (int i = 0; i < distances.Length; i++)
            {
                distances[i] = PartDistance(_parts[i], p);
                nearest = Mathf.Min(nearest, distances[i]);
            }

            var perBone = new Dictionary<int, float>();
            var perRegion = new float[4];
            for (int i = 0; i < distances.Length; i++)
            {
                float w = Mathf.Exp(-(distances[i] - nearest) / (WeightSoftness * _scale));
                perBone.TryGetValue(_parts[i].Bone, out float current);
                perBone[_parts[i].Bone] = Mathf.Max(current, w);
                float r = Mathf.Exp(-(distances[i] - nearest) / (0.012f * _scale));
                perRegion[(int)_parts[i].Region] = Mathf.Max(perRegion[(int)_parts[i].Region], r);
            }
            float regions = perRegion[0] + perRegion[1] + perRegion[2] + perRegion[3];
            // Oclusión: cuánto se cierra el cuerpo alrededor de este punto.
            float open = Mathf.Clamp01(Distance(p + normal * (0.16f * _scale)) / (0.16f * _scale));
            region = new Vector4(perRegion[1] / regions, perRegion[2] / regions, perRegion[3] / regions, Mathf.Lerp(0.45f, 1f, open));

            var best = new List<KeyValuePair<int, float>>(perBone);
            best.Sort((a, b) => b.Value.CompareTo(a.Value));
            float total = 0f;
            for (int i = 0; i < 4 && i < best.Count; i++)
                total += best[i].Value;
            int Bone(int i) => i < best.Count ? best[i].Key : 0;
            float Weight(int i) => i < best.Count ? best[i].Value / total : 0f;
            weight = new BoneWeight
            {
                boneIndex0 = Bone(0), weight0 = Weight(0), boneIndex1 = Bone(1), weight1 = Weight(1),
                boneIndex2 = Bone(2), weight2 = Weight(2), boneIndex3 = Bone(3), weight3 = Weight(3),
            };
        }

        Bounds MeasureBounds(float margin)
        {
            var bounds = new Bounds(_parts[0].A, Vector3.zero);
            foreach (Part part in _parts)
            {
                float reach = Mathf.Max(part.RadiusA, part.RadiusB) * Mathf.Max(part.Squash.x, Mathf.Max(part.Squash.y, part.Squash.z));
                bounds.Encapsulate(new Bounds(part.A, Vector3.one * reach * 2f));
                bounds.Encapsulate(new Bounds(part.B, Vector3.one * reach * 2f));
            }
            bounds.Expand(margin * 2f);
            return bounds;
        }

        /// <summary>«Surface nets»: un vértice por celda atravesada y un cuadrado por arista atravesada.</summary>
        static void Polygonize(float[] field, Vector3Int size, Vector3 origin, float cell, List<Vector3> vertices, List<int> triangles)
        {
            int Index(int x, int y, int z) => (z * size.y + y) * size.x + x;
            var ids = new int[field.Length];
            for (int z = 0; z < size.z - 1; z++)
            {
                for (int y = 0; y < size.y - 1; y++)
                {
                    for (int x = 0; x < size.x - 1; x++)
                    {
                        ids[Index(x, y, z)] = -1;
                        Vector3 sum = Vector3.zero;
                        int crossings = 0;
                        for (int e = 0; e < 12; e++)
                        {
                            (Vector3Int from, Vector3Int to) = Edge(e);
                            float a = field[Index(x + from.x, y + from.y, z + from.z)], b = field[Index(x + to.x, y + to.y, z + to.z)];
                            if (a < 0f == b < 0f)
                                continue;
                            sum += Vector3.Lerp(from, to, a / (a - b));
                            crossings++;
                        }
                        if (crossings == 0)
                            continue;
                        ids[Index(x, y, z)] = vertices.Count;
                        vertices.Add(origin + (new Vector3(x, y, z) + sum / crossings) * cell);
                    }
                }
            }
            for (int z = 1; z < size.z - 1; z++)
            {
                for (int y = 1; y < size.y - 1; y++)
                {
                    for (int x = 1; x < size.x - 1; x++)
                    {
                        bool inside = field[Index(x, y, z)] < 0f;
                        if (inside != field[Index(x + 1, y, z)] < 0f)
                            Quad(ids[Index(x, y - 1, z - 1)], ids[Index(x, y, z - 1)], ids[Index(x, y, z)], ids[Index(x, y - 1, z)], inside);
                        if (inside != field[Index(x, y + 1, z)] < 0f)
                            Quad(ids[Index(x - 1, y, z - 1)], ids[Index(x - 1, y, z)], ids[Index(x, y, z)], ids[Index(x, y, z - 1)], inside);
                        if (inside != field[Index(x, y, z + 1)] < 0f)
                            Quad(ids[Index(x - 1, y - 1, z)], ids[Index(x, y - 1, z)], ids[Index(x, y, z)], ids[Index(x - 1, y, z)], inside);
                    }
                }
            }

            void Quad(int a, int b, int c, int d, bool forward)
            {
                if (forward)
                    triangles.AddRange(new[] { a, b, c, a, c, d });
                else
                    triangles.AddRange(new[] { a, c, b, a, d, c });
            }
        }

        static (Vector3Int, Vector3Int) Edge(int index)
        {
            int axis = index / 4, corner = index % 4;
            var from = new Vector3Int();
            from[(axis + 1) % 3] = corner & 1;
            from[(axis + 2) % 3] = corner >> 1;
            Vector3Int to = from;
            to[axis] = 1;
            return (from, to);
        }

        /// <summary>Esfera oscura y brillante para ojos y ollares.</summary>
        static void AddBead(Vector3 center, Vector3 radius, int bone, List<Vector3> positions, List<Vector3> normals, List<Vector4> regions, List<BoneWeight> weights, List<int> triangles)
        {
            const int rings = 7, segments = 10;
            int first = positions.Count;
            for (int r = 0; r <= rings; r++)
            {
                float polar = r * Mathf.PI / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float angle = s * Mathf.PI * 2f / segments;
                    var direction = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle));
                    positions.Add(center + Vector3.Scale(direction, radius));
                    normals.Add(Divide(direction, radius).normalized);
                    regions.Add(new Vector4(0f, 1f, 0f, 1f));
                    weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = first + r * (segments + 1) + s, b = a + segments + 1;
                    triangles.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
                }
            }
        }
    }
}
