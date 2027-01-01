using System;
using System.Collections.Generic;
using ImperioAnimal.Animals;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Huesos comunes a todos los animales. Las aves solo usan las patas traseras.</summary>
    enum Bone
    {
        Body, Chest, Hips, NeckBase, NeckMiddle, Head, LeftEar, RightEar,
        FrontLeftUpper, FrontLeftLower, FrontRightUpper, FrontRightLower,
        BackLeftUpper, BackLeftLower, BackRightUpper, BackRightLower,
        Tail1, Tail2, Tail3, Count,
    }

    /// <summary>Variante del modelo dentro de una especie.</summary>
    enum Stage
    {
        Female,
        Male,
        Young,
    }

    /// <summary>Plano de una especie: todo lo que la distingue de las demás al fabricarla.</summary>
    sealed class AnimalBlueprint
    {
        static readonly Bone[] Parents = new Bone[(int)Bone.Count];

        public readonly string Id, Model;
        /// <summary>El macho y la cría solo aportan modelo y colores a una especie ya creada.</summary>
        public Stage Stage;
        /// <summary>Tamaño respecto a una vaca.</summary>
        public readonly float Scale;
        public readonly SculptedBody Body;
        public readonly Vector3[] Joints = new Vector3[(int)Bone.Count];
        public readonly List<(Vector3, Vector3, int)> Beads = new List<(Vector3, Vector3, int)>();
        public readonly List<(Bone upper, Bone lower, Vector3 foot, Vector3 folded, float bend, float phase)> Legs = new List<(Bone, Bone, Vector3, Vector3, float, float)>();
        public AnimalRig.Motion Motion = new AnimalRig.Motion();
        /// <summary>Tamaño de la celda de cada nivel de detalle, de fino a grueso.</summary>
        public float[] Cells;
        public Bounds ClickBox;
        public Action<Material> Paint;
        /// <summary>Valores iniciales de la ficha. Solo se aplican al crearla.</summary>
        public Action<SpeciesDefinition> Describe;
        /// <summary>Datos de cría. Se aplican también a fichas anteriores a que existiera la reproducción.</summary>
        public Action<SpeciesDefinition> DescribeBreeding;

        static AnimalBlueprint()
        {
            void Child(Bone parent, params Bone[] bones)
            {
                foreach (Bone bone in bones)
                    Parents[(int)bone] = parent;
            }
            Child(Bone.Count, Bone.Body);
            Child(Bone.Body, Bone.Chest, Bone.Hips);
            Child(Bone.Chest, Bone.NeckBase, Bone.FrontLeftUpper, Bone.FrontRightUpper);
            Child(Bone.NeckBase, Bone.NeckMiddle);
            Child(Bone.NeckMiddle, Bone.Head);
            Child(Bone.Head, Bone.LeftEar, Bone.RightEar);
            Child(Bone.Hips, Bone.BackLeftUpper, Bone.BackRightUpper, Bone.Tail1);
            Child(Bone.Tail1, Bone.Tail2);
            Child(Bone.Tail2, Bone.Tail3);
            Child(Bone.FrontLeftUpper, Bone.FrontLeftLower);
            Child(Bone.FrontRightUpper, Bone.FrontRightLower);
            Child(Bone.BackLeftUpper, Bone.BackLeftLower);
            Child(Bone.BackRightUpper, Bone.BackRightLower);
        }

        public AnimalBlueprint(string id, string model, float scale)
        {
            Id = id;
            Model = model;
            Scale = scale;
            Body = new SculptedBody(scale);
        }

        public static Bone ParentOf(int bone) => Parents[bone];

        /// <summary>Hueso central, a lo largo del eje del cuerpo.</summary>
        public void Joint(Bone bone, float y, float z) => Joints[(int)bone] = new Vector3(0f, y, z);

        /// <summary>Huesos izquierdo y derecho.</summary>
        public void Joints2(Bone left, Bone right, float x, float y, float z)
        {
            Joints[(int)left] = new Vector3(x, y, z);
            Joints[(int)right] = new Vector3(-x, y, z);
        }

        public void Part(Bone bone, Vector3 a, Vector3 b, float radiusA, float radiusB, float blend, SculptedBody.Region region = SculptedBody.Region.Coat, Vector3? squash = null) =>
            Body.Add((int)bone, a, b, radiusA, radiusB, blend, region, squash);

        public void Pair(Bone left, Bone right, Vector3 a, Vector3 b, float radiusA, float radiusB, float blend, SculptedBody.Region region = SculptedBody.Region.Coat, Vector3? squash = null) =>
            Body.AddPair((int)left, (int)right, a, b, radiusA, radiusB, blend, region, squash);

        /// <summary>Ojos, ollares y otros detalles oscuros y brillantes, por parejas.</summary>
        public void Bead(float x, float y, float z, float rx, float ry, float rz)
        {
            Beads.Add((new Vector3(x, y, z), new Vector3(rx, ry, rz), (int)Bone.Head));
            Beads.Add((new Vector3(-x, y, z), new Vector3(rx, ry, rz), (int)Bone.Head));
        }

        /// <summary>Cuatro patas con el orden de paso natural: trasera, delantera del mismo lado y luego el otro lado.</summary>
        public void Quadruped(Vector3 front, Vector3 back, Vector3 frontFolded, Vector3 backFolded)
        {
            Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
            Legs.Add((Bone.BackLeftUpper, Bone.BackLeftLower, back, backFolded, -1f, 0f));
            Legs.Add((Bone.FrontLeftUpper, Bone.FrontLeftLower, front, frontFolded, 1f, 0.75f));
            Legs.Add((Bone.BackRightUpper, Bone.BackRightLower, Mirror(back), Mirror(backFolded), -1f, 0.5f));
            Legs.Add((Bone.FrontRightUpper, Bone.FrontRightLower, Mirror(front), Mirror(frontFolded), 1f, 0.25f));
        }

        public void Biped(Vector3 foot, Vector3 folded)
        {
            Legs.Add((Bone.BackLeftUpper, Bone.BackLeftLower, foot, folded, -1f, 0f));
            Legs.Add((Bone.BackRightUpper, Bone.BackRightLower, new Vector3(-foot.x, foot.y, foot.z), new Vector3(-folded.x, folded.y, folded.z), -1f, 0.5f));
        }
    }
}
