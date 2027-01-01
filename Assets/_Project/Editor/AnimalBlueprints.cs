using System.Collections.Generic;
using ImperioAnimal.Animals;
using UnityEngine;
using Region = ImperioAnimal.Editor.SculptedBody.Region;

namespace ImperioAnimal.Editor
{
    /// <summary>Los planos de cada especie. Medidas en metros, con el animal mirando a +Z y los pies en y = 0.</summary>
    static class AnimalBlueprints
    {
        public static IEnumerable<AnimalBlueprint> All()
        {
            yield return Cow(Stage.Female);
            yield return Cow(Stage.Male);
            yield return Cow(Stage.Young);
            yield return Sheep();
            yield return Goat(Stage.Female);
            yield return Goat(Stage.Male);
            yield return Goat(Stage.Young);
            yield return Pig();
            yield return Hen(Stage.Female);
            yield return Hen(Stage.Male);
            yield return Hen(Stage.Young);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static AnimalBlueprint Cow(Stage stage)
        {
            bool male = stage == Stage.Male, young = stage == Stage.Young;
            var b = new AnimalBlueprint("cow", male ? "Bull" : young ? "Calf" : "Cow", 1f) { Stage = stage };
            b.Joint(Bone.Body, 1.05f, 0f);
            b.Joint(Bone.Chest, 1.10f, 0.42f);
            b.Joint(Bone.Hips, 1.12f, -0.52f);
            b.Joint(Bone.NeckBase, 1.20f, 0.70f);
            b.Joint(Bone.NeckMiddle, 1.34f, 0.98f);
            b.Joint(Bone.Head, 1.45f, 1.24f);
            b.Joints2(Bone.LeftEar, Bone.RightEar, 0.11f, 1.51f, 1.22f);
            b.Joints2(Bone.FrontLeftUpper, Bone.FrontRightUpper, 0.19f, 1.0f, 0.46f);
            b.Joints2(Bone.FrontLeftLower, Bone.FrontRightLower, 0.185f, 0.5f, 0.53f);
            b.Joints2(Bone.BackLeftUpper, Bone.BackRightUpper, 0.19f, 1.06f, -0.60f);
            b.Joints2(Bone.BackLeftLower, Bone.BackRightLower, 0.19f, 0.52f, -0.78f);
            b.Joint(Bone.Tail1, 1.33f, -0.96f);
            b.Joint(Bone.Tail2, 1.02f, -1.06f);
            b.Joint(Bone.Tail3, 0.76f, -1.06f);

            // Tronco: más alto que ancho, vientre redondo y lomo recto. El ternero es todo patas.
            float girth = young ? 0.84f : 1f;
            var trunk = V(0.86f, 1f, 1f);
            b.Part(Bone.Chest, V(0f, 1.04f, 0.50f), V(0f, 1.05f, 0.25f), 0.355f * girth, 0.385f * girth, 0.1f, squash: trunk);
            b.Part(Bone.Body, V(0f, 1.02f, 0.18f), V(0f, 1.01f, -0.28f), 0.395f * girth, 0.405f * girth, 0.16f, squash: V(0.92f, 1f, 1f));
            b.Part(Bone.Hips, V(0f, 1.08f, -0.42f), V(0f, 1.12f, -0.74f), 0.355f * girth, 0.27f * girth, 0.16f, squash: V(0.94f, 1f, 1f));
            b.Part(Bone.Chest, V(0f, 1.36f, 0.42f), V(0f, 1.33f, 0.62f), 0.07f, 0.08f, 0.14f);
            b.Pair(Bone.Hips, Bone.Hips, V(0.19f, 1.33f, -0.52f), V(0.13f, 1.31f, -0.86f), 0.055f, 0.05f, 0.14f);
            b.Part(Bone.Chest, V(0f, 0.82f, 0.74f), V(0f, 0.70f, 0.50f), 0.10f, 0.09f, 0.14f, squash: V(0.7f, 1f, 1f));

            // Cuello y cabeza.
            b.Part(Bone.NeckBase, V(0f, 1.14f, 0.66f), V(0f, 1.30f, 0.94f), 0.245f * girth, 0.175f * girth, 0.14f, squash: V(0.72f, 1f, 1f));
            b.Part(Bone.NeckMiddle, V(0f, 1.30f, 0.94f), V(0f, 1.42f, 1.20f), 0.175f, 0.135f, 0.1f, squash: V(0.78f, 1f, 1f));
            b.Part(Bone.Head, V(0f, 1.455f, 1.27f), V(0f, 1.375f, 1.44f), 0.125f, 0.098f, 0.08f, squash: V(0.95f, 1f, 1f));
            b.Part(Bone.Head, V(0f, 1.375f, 1.44f), V(0f, 1.27f, 1.635f), 0.104f, 0.09f, 0.06f);
            b.Part(Bone.Head, V(0f, 1.345f, 1.30f), V(0f, 1.215f, 1.58f), 0.085f, 0.068f, 0.07f, squash: V(1.05f, 1f, 1f));
            b.Part(Bone.Head, V(-0.034f, 1.245f, 1.67f), V(0.034f, 1.245f, 1.67f), 0.084f, 0.084f, 0.05f, Region.Skin, V(1.1f, 0.9f, 0.85f));
            b.Pair(Bone.Head, Bone.Head, V(0.085f, 1.475f, 1.335f), V(0.085f, 1.475f, 1.335f), 0.035f, 0.035f, 0.05f);
            b.Pair(Bone.LeftEar, Bone.RightEar, V(0.12f, 1.51f, 1.22f), V(0.27f, 1.485f, 1.17f), 0.036f, 0.05f, 0.04f, squash: V(1f, 0.95f, 0.5f));
            if (!young)
                b.Pair(Bone.Head, Bone.Head, V(0.075f, 1.575f, 1.235f), V(0.125f, 1.655f, 1.25f), 0.029f, 0.018f, 0.02f, Region.Horn);

            // Patas delanteras.
            b.Pair(Bone.FrontLeftUpper, Bone.FrontRightUpper, V(0.175f, 1.06f, 0.46f), V(0.185f, 0.74f, 0.50f), 0.165f, 0.10f, 0.12f, squash: V(0.8f, 1f, 1f));
            b.Pair(Bone.FrontLeftUpper, Bone.FrontRightUpper, V(0.185f, 0.74f, 0.50f), V(0.185f, 0.52f, 0.53f), 0.09f, 0.062f, 0.06f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.185f, 0.50f, 0.532f), V(0.185f, 0.45f, 0.525f), 0.063f, 0.052f, 0.04f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.185f, 0.45f, 0.525f), V(0.185f, 0.15f, 0.505f), 0.049f, 0.043f, 0.04f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.185f, 0.15f, 0.505f), V(0.185f, 0.095f, 0.515f), 0.052f, 0.048f, 0.03f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.185f, 0.062f, 0.525f), V(0.185f, 0.052f, 0.55f), 0.056f, 0.052f, 0.02f, Region.Hoof);

            // Patas traseras: muslo ancho y corvejón hacia atrás.
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.165f, 1.08f, -0.62f), V(0.20f, 0.80f, -0.58f), 0.215f, 0.145f, 0.14f, squash: V(0.72f, 1f, 1f));
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.20f, 0.80f, -0.58f), V(0.19f, 0.55f, -0.765f), 0.125f, 0.064f, 0.08f, squash: V(0.8f, 1f, 1f));
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.19f, 0.52f, -0.785f), V(0.19f, 0.46f, -0.775f), 0.062f, 0.052f, 0.04f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.19f, 0.46f, -0.775f), V(0.19f, 0.15f, -0.71f), 0.05f, 0.044f, 0.04f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.19f, 0.15f, -0.71f), V(0.19f, 0.095f, -0.70f), 0.053f, 0.049f, 0.03f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.19f, 0.062f, -0.69f), V(0.19f, 0.052f, -0.665f), 0.056f, 0.052f, 0.02f, Region.Hoof);

            if (male)
            {
                // Toro: morrillo, pecho ancho y cuernos más fuertes.
                b.Part(Bone.NeckBase, V(0f, 1.36f, 0.66f), V(0f, 1.42f, 0.90f), 0.15f, 0.12f, 0.14f);
                b.Part(Bone.Chest, V(0f, 0.95f, 0.62f), V(0f, 0.98f, 0.40f), 0.30f, 0.33f, 0.14f);
                b.Pair(Bone.Head, Bone.Head, V(0.10f, 1.60f, 1.24f), V(0.20f, 1.68f, 1.30f), 0.04f, 0.022f, 0.03f, Region.Horn);
            }
            else if (!young)
            {
                // Ubre.
                b.Part(Bone.Hips, V(0f, 0.71f, -0.36f), V(0f, 0.72f, -0.54f), 0.135f, 0.15f, 0.08f, Region.Skin);
                foreach (float z in new[] { -0.36f, -0.52f })
                    b.Pair(Bone.Hips, Bone.Hips, V(0.065f, 0.60f, z), V(0.07f, 0.535f, z), 0.028f, 0.02f, 0.03f, Region.Skin);
            }

            // Rabo con borla.
            b.Part(Bone.Tail1, V(0f, 1.32f, -0.95f), V(0f, 1.24f, -1.04f), 0.05f, 0.032f, 0.06f);
            b.Part(Bone.Tail1, V(0f, 1.24f, -1.04f), V(0f, 1.02f, -1.065f), 0.032f, 0.026f, 0.03f);
            b.Part(Bone.Tail2, V(0f, 1.02f, -1.065f), V(0f, 0.76f, -1.065f), 0.026f, 0.024f, 0.03f);
            b.Part(Bone.Tail3, V(0f, 0.74f, -1.065f), V(0f, 0.56f, -1.065f), 0.034f, 0.045f, 0.03f, Region.Hoof);

            b.Bead(0.106f, 1.475f, 1.345f, 0.022f, 0.027f, 0.030f);
            b.Bead(0.042f, 1.262f, 1.736f, 0.015f, 0.011f, 0.012f);
            b.Quadruped(V(0.185f, 0f, 0.52f), V(0.19f, 0f, -0.69f), V(0.17f, 0.06f, 0.38f), V(0.33f, 0.05f, -0.32f));
            b.Cells = new[] { 0.025f, 0.038f, 0.062f };
            b.ClickBox = new Bounds(V(0f, 0.85f, 0.25f), V(0.8f, 1.6f, 2.7f));
            b.Describe = s =>
            {
                s.displayName = "Vaca";
                s.breed = "Frisona";
                s.names = new[] { "Margarita", "Lola", "Estrella", "Paca", "Luna", "Manchas", "Canela", "Rosita", "Perla", "Linda", "Morena", "Paloma" };
            };
            b.DescribeBreeding = s => Breeding(s, "Toro", "Ternero", 150f, 5f, 3f, 2f, 1, 1, 0.42f, 1.72f, 1.1f,
                "Romero", "Trueno", "Bravo", "Tizón", "Moro", "Sultán", "Pinto", "Jabato", "Lucero", "Capitán", "Roble", "Zar");
            return b;
        }

        static AnimalBlueprint Sheep()
        {
            var b = new AnimalBlueprint("sheep", "Sheep", 0.52f);
            b.Joint(Bone.Body, 0.57f, 0f);
            b.Joint(Bone.Chest, 0.60f, 0.24f);
            b.Joint(Bone.Hips, 0.60f, -0.27f);
            b.Joint(Bone.NeckBase, 0.64f, 0.38f);
            b.Joint(Bone.NeckMiddle, 0.77f, 0.52f);
            b.Joint(Bone.Head, 0.88f, 0.64f);
            b.Joints2(Bone.LeftEar, Bone.RightEar, 0.065f, 0.90f, 0.64f);
            b.Joints2(Bone.FrontLeftUpper, Bone.FrontRightUpper, 0.11f, 0.51f, 0.26f);
            b.Joints2(Bone.FrontLeftLower, Bone.FrontRightLower, 0.11f, 0.26f, 0.30f);
            b.Joints2(Bone.BackLeftUpper, Bone.BackRightUpper, 0.11f, 0.53f, -0.32f);
            b.Joints2(Bone.BackLeftLower, Bone.BackRightLower, 0.11f, 0.27f, -0.41f);
            b.Joint(Bone.Tail1, 0.68f, -0.50f);
            b.Joint(Bone.Tail2, 0.60f, -0.56f);
            b.Joint(Bone.Tail3, 0.53f, -0.57f);

            // Vellón.
            b.Body.Bumpy = true;
            b.Part(Bone.Chest, V(0f, 0.57f, 0.27f), V(0f, 0.58f, 0.12f), 0.225f, 0.245f, 0.05f, squash: V(0.9f, 1f, 1f));
            b.Part(Bone.Body, V(0f, 0.57f, 0.08f), V(0f, 0.57f, -0.16f), 0.25f, 0.255f, 0.08f, squash: V(0.95f, 1f, 1f));
            b.Part(Bone.Hips, V(0f, 0.585f, -0.24f), V(0f, 0.60f, -0.37f), 0.24f, 0.20f, 0.08f, squash: V(0.95f, 1f, 1f));
            b.Part(Bone.NeckBase, V(0f, 0.64f, 0.34f), V(0f, 0.75f, 0.49f), 0.165f, 0.135f, 0.07f);
            b.Part(Bone.NeckMiddle, V(0f, 0.76f, 0.50f), V(0f, 0.86f, 0.60f), 0.13f, 0.095f, 0.05f);
            b.Part(Bone.Head, V(0f, 0.935f, 0.625f), V(0f, 0.945f, 0.655f), 0.062f, 0.052f, 0.04f);
            b.Pair(Bone.FrontLeftUpper, Bone.FrontRightUpper, V(0.105f, 0.50f, 0.26f), V(0.11f, 0.34f, 0.285f), 0.105f, 0.062f, 0.05f);
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.10f, 0.52f, -0.33f), V(0.11f, 0.36f, -0.36f), 0.13f, 0.078f, 0.06f);
            b.Part(Bone.Tail1, V(0f, 0.68f, -0.49f), V(0f, 0.60f, -0.555f), 0.045f, 0.045f, 0.04f);
            b.Part(Bone.Tail2, V(0f, 0.60f, -0.555f), V(0f, 0.52f, -0.57f), 0.045f, 0.035f, 0.02f);
            b.Body.Bumpy = false;

            // Cara y patas oscuras, sin lana.
            b.Part(Bone.Head, V(0f, 0.885f, 0.665f), V(0f, 0.80f, 0.82f), 0.074f, 0.05f, 0.02f, Region.Skin, V(0.88f, 1f, 1f));
            b.Part(Bone.Head, V(-0.012f, 0.782f, 0.845f), V(0.012f, 0.782f, 0.845f), 0.043f, 0.043f, 0.03f, Region.Skin);
            b.Pair(Bone.LeftEar, Bone.RightEar, V(0.07f, 0.895f, 0.645f), V(0.165f, 0.865f, 0.625f), 0.021f, 0.025f, 0.015f, Region.Skin, V(1f, 0.95f, 0.55f));
            b.Pair(Bone.FrontLeftUpper, Bone.FrontRightUpper, V(0.11f, 0.34f, 0.285f), V(0.11f, 0.27f, 0.30f), 0.038f, 0.034f, 0.015f, Region.Skin);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.11f, 0.26f, 0.30f), V(0.11f, 0.07f, 0.285f), 0.033f, 0.026f, 0.015f, Region.Skin);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.11f, 0.033f, 0.29f), V(0.11f, 0.03f, 0.305f), 0.033f, 0.03f, 0.01f, Region.Hoof);
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.11f, 0.36f, -0.365f), V(0.11f, 0.28f, -0.405f), 0.046f, 0.036f, 0.015f, Region.Skin);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.11f, 0.27f, -0.41f), V(0.11f, 0.07f, -0.375f), 0.034f, 0.026f, 0.015f, Region.Skin);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.11f, 0.033f, -0.37f), V(0.11f, 0.03f, -0.355f), 0.033f, 0.03f, 0.01f, Region.Hoof);

            b.Bead(0.062f, 0.90f, 0.705f, 0.012f, 0.014f, 0.016f);
            b.Bead(0.018f, 0.79f, 0.884f, 0.007f, 0.005f, 0.006f);
            b.Quadruped(V(0.11f, 0f, 0.29f), V(0.11f, 0f, -0.37f), V(0.10f, 0.035f, 0.20f), V(0.19f, 0.03f, -0.17f));
            b.Motion = new AnimalRig.Motion
            {
                halfStride = 0.16f, lift = 0.07f, walkDrop = 0.025f, lieDrop = 0.33f, lieSeconds = 1.9f, footing = new Vector2(0.3f, 0.35f),
                headDown = new Vector3(88f, 26f, -52f), bodyTilt = 5f, muzzle = new Vector2(0.78f, 0.07f), chewSpeed = 1.35f, fullStrideSpeed = 0.5f,
            };
            b.Cells = new[] { 0.0135f, 0.021f, 0.034f };
            b.ClickBox = new Bounds(V(0f, 0.5f, 0.12f), V(0.55f, 1f, 1.5f));
            b.Paint = m =>
            {
                m.SetColor("_CoatLight", new Color(0.88f, 0.84f, 0.74f));
                m.SetColor("_CoatDark", new Color(0.80f, 0.75f, 0.64f));
                m.SetColor("_Skin", new Color(0.11f, 0.095f, 0.085f));
                m.SetFloat("_PatchCover", 0.45f);
                m.SetFloat("_Fluff", 0.8f);
                m.SetFloat("_ProductDepth", 0.06f);
            };
            b.Describe = s =>
            {
                s.displayName = "Oveja";
                s.breed = "Suffolk";
                s.names = new[] { "Nube", "Copito", "Algodón", "Lanita", "Nieve", "Dulce", "Blanquita", "Bruma", "Rizos", "Mota", "Trufa", "Hada" };
                Economy(s, 140f, 0.9f, 60, "wool", "Esquilar", "Lana", 0.045f, 5f, 2f);
                s.productIsVisible = true;
                Body(s, new Vector2(65f, 85f), 0.66f, 0.62f, 0.95f, 0.8f, 85f);
                Needs(s, "hay", 2.6f, 9f);
            };
            b.DescribeBreeding = s =>
            {
                Breeding(s, "Carnero", "Cordero", 80f, 3.5f, 2f, 2f, 1, 2, 0.42f, 0.87f, 1.1f,
                    "Merlín", "Bruno", "Tomás", "Vellón", "Curro", "Norte", "Rulo", "Ciro", "Ulises", "Lino", "Gaspar", "Teo");
                s.maleProduces = true;
            };
            return b;
        }

        static AnimalBlueprint Goat(Stage stage)
        {
            bool male = stage == Stage.Male, young = stage == Stage.Young;
            var b = new AnimalBlueprint("goat", male ? "Buck" : young ? "Kid" : "Goat", 0.5f) { Stage = stage };
            b.Joint(Bone.Body, 0.64f, 0f);
            b.Joint(Bone.Chest, 0.68f, 0.24f);
            b.Joint(Bone.Hips, 0.68f, -0.27f);
            b.Joint(Bone.NeckBase, 0.72f, 0.36f);
            b.Joint(Bone.NeckMiddle, 0.89f, 0.50f);
            b.Joint(Bone.Head, 1.03f, 0.61f);
            b.Joints2(Bone.LeftEar, Bone.RightEar, 0.055f, 1.05f, 0.60f);
            b.Joints2(Bone.FrontLeftUpper, Bone.FrontRightUpper, 0.095f, 0.60f, 0.26f);
            b.Joints2(Bone.FrontLeftLower, Bone.FrontRightLower, 0.095f, 0.31f, 0.30f);
            b.Joints2(Bone.BackLeftUpper, Bone.BackRightUpper, 0.095f, 0.62f, -0.31f);
            b.Joints2(Bone.BackLeftLower, Bone.BackRightLower, 0.095f, 0.33f, -0.43f);
            b.Joint(Bone.Tail1, 0.82f, -0.46f);
            b.Joint(Bone.Tail2, 0.89f, -0.52f);
            b.Joint(Bone.Tail3, 0.93f, -0.56f);

            var slim = V(0.82f, 1f, 1f);
            b.Part(Bone.Chest, V(0f, 0.64f, 0.27f), V(0f, 0.645f, 0.13f), 0.175f, 0.19f, 0.05f, squash: slim);
            b.Part(Bone.Body, V(0f, 0.635f, 0.09f), V(0f, 0.63f, -0.15f), 0.197f, 0.205f, 0.07f, squash: V(0.9f, 1f, 1f));
            b.Part(Bone.Hips, V(0f, 0.665f, -0.22f), V(0f, 0.69f, -0.38f), 0.18f, 0.135f, 0.07f, squash: V(0.86f, 1f, 1f));
            b.Part(Bone.NeckBase, V(0f, 0.70f, 0.33f), V(0f, 0.87f, 0.48f), 0.125f, 0.082f, 0.06f, squash: V(0.75f, 1f, 1f));
            b.Part(Bone.NeckMiddle, V(0f, 0.87f, 0.48f), V(0f, 1.0f, 0.59f), 0.082f, 0.066f, 0.04f, squash: V(0.8f, 1f, 1f));
            b.Part(Bone.Head, V(0f, 1.035f, 0.625f), V(0f, 0.945f, 0.78f), 0.064f, 0.045f, 0.035f);
            b.Part(Bone.Head, V(-0.012f, 0.925f, 0.805f), V(0.012f, 0.925f, 0.805f), 0.04f, 0.04f, 0.03f, Region.Skin);
            if (!young)
                b.Part(Bone.Head, V(0f, 0.885f, 0.765f), V(0f, 0.78f, 0.765f), 0.021f, 0.009f, 0.02f);
            b.Pair(Bone.LeftEar, Bone.RightEar, V(0.058f, 1.04f, 0.605f), V(0.155f, 1.01f, 0.585f), 0.018f, 0.021f, 0.015f, squash: V(1f, 0.95f, 0.55f));
            if (!young)
                b.Pair(Bone.Head, Bone.Head, V(0.03f, 1.09f, 0.605f), V(0.052f, 1.20f, 0.545f), 0.02f, 0.015f, 0.012f, Region.Horn);
            if (!young)
                b.Pair(Bone.Head, Bone.Head, V(0.052f, 1.20f, 0.545f), V(0.075f, 1.24f, 0.44f), 0.015f, 0.008f, 0.01f, Region.Horn);
            b.Pair(Bone.FrontLeftUpper, Bone.FrontRightUpper, V(0.088f, 0.62f, 0.26f), V(0.095f, 0.42f, 0.28f), 0.088f, 0.045f, 0.05f, squash: V(0.8f, 1f, 1f));
            b.Pair(Bone.FrontLeftUpper, Bone.FrontRightUpper, V(0.095f, 0.42f, 0.28f), V(0.095f, 0.32f, 0.30f), 0.042f, 0.032f, 0.02f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.095f, 0.31f, 0.30f), V(0.095f, 0.07f, 0.285f), 0.032f, 0.023f, 0.015f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.095f, 0.031f, 0.29f), V(0.095f, 0.028f, 0.303f), 0.031f, 0.028f, 0.01f, Region.Hoof);
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.083f, 0.62f, -0.32f), V(0.10f, 0.47f, -0.33f), 0.115f, 0.072f, 0.06f, squash: V(0.75f, 1f, 1f));
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.10f, 0.47f, -0.33f), V(0.095f, 0.34f, -0.42f), 0.062f, 0.034f, 0.03f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.095f, 0.33f, -0.43f), V(0.095f, 0.07f, -0.385f), 0.032f, 0.023f, 0.015f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.095f, 0.031f, -0.38f), V(0.095f, 0.028f, -0.367f), 0.031f, 0.028f, 0.01f, Region.Hoof);
            if (male)
            {
                // Cuernos largos hacia atrás, barba poblada y cuello fuerte.
                b.Pair(Bone.Head, Bone.Head, V(0.035f, 1.09f, 0.60f), V(0.075f, 1.27f, 0.50f), 0.028f, 0.022f, 0.015f, Region.Horn);
                b.Pair(Bone.Head, Bone.Head, V(0.075f, 1.27f, 0.50f), V(0.13f, 1.27f, 0.32f), 0.022f, 0.011f, 0.012f, Region.Horn);
                b.Part(Bone.Head, V(0f, 0.89f, 0.755f), V(0f, 0.72f, 0.75f), 0.032f, 0.014f, 0.025f);
                b.Part(Bone.NeckBase, V(0f, 0.72f, 0.36f), V(0f, 0.86f, 0.47f), 0.145f, 0.10f, 0.06f, squash: V(0.8f, 1f, 1f));
            }
            else if (!young)
            {
                b.Part(Bone.Hips, V(0f, 0.46f, -0.20f), V(0f, 0.465f, -0.27f), 0.066f, 0.07f, 0.03f, Region.Skin);
            }
            b.Part(Bone.Tail1, V(0f, 0.81f, -0.45f), V(0f, 0.88f, -0.51f), 0.028f, 0.026f, 0.03f);
            b.Part(Bone.Tail2, V(0f, 0.88f, -0.51f), V(0f, 0.95f, -0.56f), 0.026f, 0.012f, 0.02f);

            b.Bead(0.053f, 1.05f, 0.665f, 0.011f, 0.013f, 0.015f);
            b.Bead(0.017f, 0.932f, 0.842f, 0.007f, 0.005f, 0.006f);
            b.Quadruped(V(0.095f, 0f, 0.29f), V(0.095f, 0f, -0.38f), V(0.09f, 0.035f, 0.20f), V(0.17f, 0.03f, -0.17f));
            b.Motion = new AnimalRig.Motion
            {
                halfStride = 0.19f, lift = 0.085f, walkDrop = 0.03f, lieDrop = 0.40f, lieSeconds = 1.8f, footing = new Vector2(0.3f, 0.35f),
                headDown = new Vector3(92f, 24f, -48f), bodyTilt = 6f, muzzle = new Vector2(0.925f, 0.08f), chewSpeed = 1.4f, fullStrideSpeed = 0.55f,
            };
            b.Cells = new[] { 0.0115f, 0.0185f, 0.031f };
            b.ClickBox = new Bounds(V(0f, 0.55f, 0.12f), V(0.5f, 1.1f, 1.45f));
            b.Paint = m =>
            {
                m.SetColor("_CoatLight", new Color(0.86f, 0.80f, 0.70f));
                m.SetColor("_CoatDark", new Color(0.30f, 0.17f, 0.095f));
                m.SetColor("_Skin", new Color(0.52f, 0.36f, 0.31f));
                m.SetColor("_Horn", new Color(0.30f, 0.26f, 0.21f));
                m.SetFloat("_PatchCover", 0.78f);
                m.SetFloat("_PatchScale", 1.5f);
            };
            b.Describe = s =>
            {
                s.displayName = "Cabra";
                s.breed = "Alpina";
                s.names = new[] { "Chispa", "Brisa", "Pimienta", "Cabriola", "Lince", "Salta", "Romera", "Avellana", "Tomillo", "Chiva", "Risco", "Ardilla" };
                Economy(s, 170f, 1f, 60, "goat-milk", "Ordeñar", "Leche en la ubre", 0.21f, 4f, 0.3f);
                Body(s, new Vector2(50f, 70f), 0.64f, 0.66f, 1.1f, 0.95f, 110f);
                Needs(s, "hay", 2.4f, 8f);
            };
            b.DescribeBreeding = s => Breeding(s, "Macho cabrío", "Cabrito", 90f, 3.5f, 2f, 2f, 1, 2, 0.42f, 0.84f, 1.1f,
                "Pan", "Riscal", "Cuerno", "Greco", "Monte", "Fauno", "Picos", "Duque", "Barbas", "Atlas", "Bosque", "Lobo");
            return b;
        }

        static AnimalBlueprint Pig()
        {
            var b = new AnimalBlueprint("pig", "Pig", 0.5f);
            b.Joint(Bone.Body, 0.41f, 0f);
            b.Joint(Bone.Chest, 0.42f, 0.22f);
            b.Joint(Bone.Hips, 0.42f, -0.26f);
            b.Joint(Bone.NeckBase, 0.45f, 0.34f);
            b.Joint(Bone.NeckMiddle, 0.47f, 0.43f);
            b.Joint(Bone.Head, 0.49f, 0.50f);
            b.Joints2(Bone.LeftEar, Bone.RightEar, 0.09f, 0.60f, 0.55f);
            b.Joints2(Bone.FrontLeftUpper, Bone.FrontRightUpper, 0.13f, 0.34f, 0.25f);
            b.Joints2(Bone.FrontLeftLower, Bone.FrontRightLower, 0.13f, 0.17f, 0.285f);
            b.Joints2(Bone.BackLeftUpper, Bone.BackRightUpper, 0.13f, 0.36f, -0.30f);
            b.Joints2(Bone.BackLeftLower, Bone.BackRightLower, 0.13f, 0.185f, -0.37f);
            b.Joint(Bone.Tail1, 0.52f, -0.515f);
            b.Joint(Bone.Tail2, 0.55f, -0.56f);
            b.Joint(Bone.Tail3, 0.52f, -0.58f);

            b.Part(Bone.Chest, V(0f, 0.415f, 0.27f), V(0f, 0.41f, 0.12f), 0.215f, 0.235f, 0.05f);
            b.Part(Bone.Body, V(0f, 0.40f, 0.08f), V(0f, 0.395f, -0.17f), 0.245f, 0.25f, 0.08f);
            b.Part(Bone.Hips, V(0f, 0.415f, -0.24f), V(0f, 0.435f, -0.38f), 0.235f, 0.18f, 0.08f);
            b.Part(Bone.NeckBase, V(0f, 0.445f, 0.32f), V(0f, 0.465f, 0.44f), 0.195f, 0.175f, 0.08f);
            b.Part(Bone.Head, V(0f, 0.485f, 0.50f), V(0f, 0.435f, 0.66f), 0.155f, 0.09f, 0.06f);
            b.Pair(Bone.Head, Bone.Head, V(0.06f, 0.41f, 0.57f), V(0.05f, 0.395f, 0.62f), 0.075f, 0.06f, 0.05f);
            b.Part(Bone.Head, V(0f, 0.42f, 0.67f), V(0f, 0.405f, 0.735f), 0.07f, 0.062f, 0.04f);
            b.Part(Bone.Head, V(0f, 0.405f, 0.755f), V(0f, 0.403f, 0.77f), 0.06f, 0.058f, 0.012f, Region.Skin, V(1.05f, 0.95f, 0.4f));
            b.Pair(Bone.LeftEar, Bone.RightEar, V(0.085f, 0.615f, 0.53f), V(0.125f, 0.625f, 0.62f), 0.045f, 0.036f, 0.025f, squash: V(1f, 0.4f, 1f));
            b.Pair(Bone.LeftEar, Bone.RightEar, V(0.125f, 0.625f, 0.62f), V(0.135f, 0.585f, 0.68f), 0.034f, 0.014f, 0.02f, squash: V(1f, 0.5f, 1f));
            b.Pair(Bone.FrontLeftUpper, Bone.FrontRightUpper, V(0.12f, 0.35f, 0.25f), V(0.13f, 0.19f, 0.28f), 0.10f, 0.055f, 0.05f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.13f, 0.175f, 0.285f), V(0.13f, 0.07f, 0.27f), 0.052f, 0.039f, 0.02f);
            b.Pair(Bone.FrontLeftLower, Bone.FrontRightLower, V(0.13f, 0.034f, 0.275f), V(0.13f, 0.03f, 0.292f), 0.036f, 0.031f, 0.012f, Region.Hoof);
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.12f, 0.37f, -0.31f), V(0.13f, 0.22f, -0.35f), 0.135f, 0.067f, 0.06f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.13f, 0.185f, -0.37f), V(0.13f, 0.07f, -0.345f), 0.052f, 0.039f, 0.02f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.13f, 0.034f, -0.34f), V(0.13f, 0.03f, -0.322f), 0.036f, 0.031f, 0.012f, Region.Hoof);
            // Rabo en tirabuzón.
            b.Part(Bone.Tail1, V(0f, 0.505f, -0.50f), V(0.02f, 0.55f, -0.555f), 0.019f, 0.014f, 0.02f);
            b.Part(Bone.Tail2, V(0.02f, 0.55f, -0.555f), V(-0.022f, 0.565f, -0.585f), 0.014f, 0.012f, 0.01f);
            b.Part(Bone.Tail2, V(-0.022f, 0.565f, -0.585f), V(-0.01f, 0.52f, -0.60f), 0.012f, 0.011f, 0.01f);
            b.Part(Bone.Tail3, V(-0.01f, 0.52f, -0.60f), V(0.025f, 0.525f, -0.625f), 0.011f, 0.008f, 0.01f);

            b.Bead(0.098f, 0.535f, 0.605f, 0.010f, 0.012f, 0.013f);
            b.Bead(0.02f, 0.405f, 0.789f, 0.010f, 0.014f, 0.007f);
            b.Quadruped(V(0.13f, 0f, 0.275f), V(0.13f, 0f, -0.34f), V(0.14f, 0.035f, 0.33f), V(0.20f, 0.03f, -0.20f));
            b.Motion = new AnimalRig.Motion
            {
                halfStride = 0.115f, lift = 0.05f, walkDrop = 0.02f, lieDrop = 0.17f, lieSeconds = 1.8f, footing = new Vector2(0.28f, 0.33f),
                headDown = new Vector3(34f, 18f, 6f), bodyTilt = 5f, muzzle = new Vector2(0.40f, 0.06f), chewSpeed = 1.6f, fullStrideSpeed = 0.42f,
            };
            b.Cells = new[] { 0.0125f, 0.02f, 0.033f };
            b.ClickBox = new Bounds(V(0f, 0.36f, 0.1f), V(0.55f, 0.75f, 1.45f));
            b.Paint = m =>
            {
                m.SetColor("_CoatLight", new Color(0.86f, 0.60f, 0.54f));
                m.SetColor("_CoatDark", new Color(0.80f, 0.53f, 0.48f));
                m.SetColor("_Skin", new Color(0.78f, 0.43f, 0.40f));
                m.SetColor("_Hoof", new Color(0.16f, 0.11f, 0.10f));
                m.SetFloat("_PatchCover", 0.4f);
            };
            b.Describe = s =>
            {
                s.displayName = "Cerdo";
                s.breed = "Landrace";
                s.names = new[] { "Tocino", "Bellota", "Rosco", "Pipo", "Hucha", "Barro", "Trufo", "Gordi", "Morros", "Bizcocho", "Pancho", "Nabo" };
                Economy(s, 90f, 1f, 60, string.Empty, string.Empty, string.Empty, 0f, 1f, 0f);
                s.pricePerKilo = 2.1f;
                s.growthPerDay = 6f;
                s.startWeight = new Vector2(30f, 38f);
                s.modelWeight = 110f;
                Body(s, new Vector2(110f, 130f), 0.66f, 0.62f, 0.45f, 0.75f, 80f);
                Needs(s, "grain", 3.0f, 12f);
                s.grazeGain = 0.09f;
            };
            b.DescribeBreeding = s =>
            {
                Breeding(s, "Verraco", "Lechón", 200f, 5f, 2f, 2f, 3, 5, 0.3f, 0.79f, 1.05f);
                s.birthWeight = 4f;
            };
            return b;
        }

        static AnimalBlueprint Hen(Stage stage)
        {
            bool male = stage == Stage.Male, young = stage == Stage.Young;
            var b = new AnimalBlueprint("hen", male ? "Rooster" : young ? "Chick" : "Hen", 0.17f) { Stage = stage };
            b.Joint(Bone.Body, 0.235f, 0f);
            b.Joint(Bone.Chest, 0.24f, 0.05f);
            b.Joint(Bone.Hips, 0.24f, -0.04f);
            b.Joint(Bone.NeckBase, 0.285f, 0.085f);
            b.Joint(Bone.NeckMiddle, 0.345f, 0.11f);
            b.Joint(Bone.Head, 0.40f, 0.12f);
            b.Joints2(Bone.LeftEar, Bone.RightEar, 0.01f, 0.375f, 0.15f);
            b.Joints2(Bone.FrontLeftUpper, Bone.FrontRightUpper, 0.085f, 0.27f, 0.03f);
            b.Joints2(Bone.FrontLeftLower, Bone.FrontRightLower, 0.085f, 0.25f, -0.05f);
            b.Joints2(Bone.BackLeftUpper, Bone.BackRightUpper, 0.045f, 0.17f, 0.005f);
            b.Joints2(Bone.BackLeftLower, Bone.BackRightLower, 0.045f, 0.10f, -0.03f);
            b.Joint(Bone.Tail1, 0.285f, -0.12f);
            b.Joint(Bone.Tail2, 0.33f, -0.165f);
            b.Joint(Bone.Tail3, 0.37f, -0.20f);

            b.Part(Bone.Body, V(0f, 0.232f, 0.05f), V(0f, 0.25f, -0.06f), 0.092f, 0.08f, 0.03f, squash: V(0.92f, 1f, 1f));
            b.Part(Bone.Chest, V(0f, 0.235f, 0.075f), V(0f, 0.27f, 0.09f), 0.075f, 0.058f, 0.03f, squash: V(0.95f, 1f, 1f));
            b.Part(Bone.NeckBase, V(0f, 0.285f, 0.085f), V(0f, 0.345f, 0.11f), 0.052f, 0.036f, 0.025f);
            b.Part(Bone.NeckMiddle, V(0f, 0.345f, 0.11f), V(0f, 0.395f, 0.12f), 0.036f, 0.029f, 0.015f);
            b.Part(Bone.Head, V(0f, 0.405f, 0.122f), V(0f, 0.402f, 0.135f), 0.031f, 0.027f, 0.012f);
            if (young)
            {
                // Pollito: cabeza redonda, pico corto y ni rastro de cresta.
                b.Part(Bone.Head, V(0f, 0.408f, 0.118f), V(0f, 0.405f, 0.124f), 0.040f, 0.038f, 0.02f);
                b.Part(Bone.Head, V(0f, 0.399f, 0.158f), V(0f, 0.394f, 0.174f), 0.010f, 0.004f, 0.004f, Region.Horn);
            }
            else
            {
                b.Part(Bone.Head, V(0f, 0.399f, 0.158f), V(0f, 0.39f, 0.188f), 0.012f, 0.004f, 0.004f, Region.Horn);
                foreach ((float y, float z, float radius) in new[] { (0.440f, 0.142f, 0.012f), (0.449f, 0.126f, 0.015f), (0.445f, 0.108f, 0.014f), (0.434f, 0.094f, 0.011f) })
                    b.Part(Bone.Head, V(0f, y - 0.008f, z), V(0f, y, z), radius, radius, 0.006f, Region.Skin, V(0.5f, 1f, 1f));
            }
            if (male)
            {
                // Gallo: cresta grande, cola en arco y collar de plumas.
                foreach ((float y, float z, float radius) in new[] { (0.452f, 0.152f, 0.014f), (0.470f, 0.132f, 0.018f), (0.466f, 0.108f, 0.017f), (0.448f, 0.088f, 0.013f) })
                    b.Part(Bone.Head, V(0f, y - 0.016f, z), V(0f, y, z), radius, radius * 0.8f, 0.007f, Region.Skin, V(0.45f, 1f, 1f));
                b.Part(Bone.NeckBase, V(0f, 0.275f, 0.075f), V(0f, 0.37f, 0.112f), 0.064f, 0.038f, 0.02f);
                foreach ((float lift, float back) in new[] { (0f, 0f), (0.035f, 0.015f), (-0.035f, 0.01f) })
                {
                    b.Part(Bone.Tail2, V(0f, 0.34f, -0.16f), V(0f, 0.445f + lift, -0.235f), 0.03f, 0.02f, 0.012f, Region.Hoof, V(0.4f, 1f, 1f));
                    b.Part(Bone.Tail3, V(0f, 0.445f + lift, -0.235f), V(0f, 0.37f + lift * 1.4f, -0.325f - back), 0.02f, 0.007f, 0.01f, Region.Hoof, V(0.4f, 1f, 1f));
                }
            }
            if (!young)
                b.Pair(Bone.LeftEar, Bone.RightEar, V(0.007f, 0.380f, 0.148f), V(0.008f, 0.362f, 0.15f), 0.008f, 0.011f, 0.004f, Region.Skin, V(0.7f, 1f, 1f));
            b.Pair(Bone.Body, Bone.Body, V(0.078f, 0.262f, 0.045f), V(0.07f, 0.25f, -0.085f), 0.052f, 0.03f, 0.014f, squash: V(0.38f, 1f, 1f));
            if (young)
            {
                b.Part(Bone.Tail1, V(0f, 0.27f, -0.095f), V(0f, 0.295f, -0.125f), 0.045f, 0.022f, 0.025f);
            }
            else
            {
                b.Part(Bone.Tail1, V(0f, 0.275f, -0.10f), V(0f, 0.325f, -0.155f), 0.05f, 0.04f, 0.025f, squash: V(0.6f, 1f, 1f));
                b.Part(Bone.Tail2, V(0f, 0.325f, -0.155f), V(0f, 0.375f, -0.19f), 0.04f, 0.022f, 0.015f, squash: V(0.5f, 1f, 1f));
            }
            b.Pair(Bone.BackLeftUpper, Bone.BackRightUpper, V(0.044f, 0.185f, 0.005f), V(0.045f, 0.125f, -0.018f), 0.038f, 0.017f, 0.02f);
            b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.045f, 0.108f, -0.027f), V(0.045f, 0.014f, 0f), 0.0095f, 0.0085f, 0.005f, Region.Horn);
            foreach ((float x, float z) in new[] { (0f, 0.052f), (0.027f, 0.042f), (-0.027f, 0.042f), (0f, -0.03f) })
                b.Pair(Bone.BackLeftLower, Bone.BackRightLower, V(0.045f, 0.0085f, 0f), V(0.045f + x, 0.006f, z), 0.0085f, 0.006f, 0.004f, Region.Horn);

            if (young)
                b.Bead(0.034f, 0.416f, 0.139f, 0.0062f, 0.0075f, 0.0072f);
            else
                b.Bead(0.026f, 0.409f, 0.136f, 0.0045f, 0.0055f, 0.0055f);
            b.Biped(V(0.045f, 0f, 0f), V(0.05f, 0.012f, 0.03f));
            b.Motion = new AnimalRig.Motion
            {
                halfStride = 0.06f, lift = 0.035f, walkDrop = 0.006f, lieDrop = 0.115f, lieSeconds = 1f, footing = new Vector2(0.05f, 0.05f),
                headDown = new Vector3(100f, 34f, -66f), bodyTilt = 47f, muzzle = new Vector2(0.39f, 0.02f), chewSpeed = 2.4f, headBob = 0.022f, fullStrideSpeed = 0.2f,
            };
            b.Cells = new[] { 0.0048f, 0.0075f, 0.013f };
            b.ClickBox = new Bounds(V(0f, 0.24f, 0.02f), V(0.32f, 0.5f, 0.55f));
            b.Paint = m =>
            {
                m.SetColor("_CoatLight", new Color(0.50f, 0.25f, 0.10f));
                m.SetColor("_CoatDark", new Color(0.33f, 0.15f, 0.065f));
                m.SetColor("_Skin", new Color(0.72f, 0.07f, 0.05f));
                m.SetColor("_Horn", new Color(0.82f, 0.56f, 0.15f));
                m.SetColor("_Hoof", new Color(0.03f, 0.025f, 0.02f));
                m.SetFloat("_PatchCover", 0.5f);
                m.SetFloat("_PatchScale", 3f);
                m.SetFloat("_PaleBelow", 0f);
                m.SetColor("_YoungCoat", new Color(0.93f, 0.74f, 0.22f, 1f));
                if (male)
                {
                    m.SetColor("_CoatLight", new Color(0.66f, 0.27f, 0.06f));
                    m.SetColor("_CoatDark", new Color(0.40f, 0.10f, 0.04f));
                    m.SetColor("_Hoof", new Color(0.02f, 0.05f, 0.045f));
                }
            };
            b.Describe = s =>
            {
                s.displayName = "Gallina";
                s.breed = "Castellana roja";
                s.names = new[] { "Pita", "Clueca", "Turuleca", "Kika", "Cresta", "Pinta", "Rubia", "Caponata", "Coco", "Pluma", "Josefina", "Maruja", "Chispita", "Fina", "Roja", "Tina", "Yema", "Clara", "Pepa", "Quica" };
                Economy(s, 14f, 0.15f, 80, "eggs", "Recoger huevos", "Huevos", 0.042f, 3f, 1f);
                s.countable = true;
                s.warnWhenFull = false;
                Body(s, new Vector2(1.8f, 2.6f), 0.24f, 0.24f, 0.4f, 0.42f, 190f);
                Needs(s, "grain", 0.11f, 0.3f);
                s.grazeGain = 0.14f;
            };
            b.DescribeBreeding = s =>
            {
                Breeding(s, "Gallo", "Pollito", 18f, 2.5f, 1f, 3f, 2, 4, 0.3f, 0.19f, 1.18f,
                    "Quiquiriquí", "Kiko", "Claudio", "Espolón", "Fanfarrón", "Rey", "Madrugón", "Turco", "Farol", "Pregón", "Alba", "Coronel");
                s.nurses = false;
            };
            return b;
        }

        static void Breeding(SpeciesDefinition s, string male, string young, float treat, float maturity, float gestation, float recovery, int fewest, int most, float birthScale, float nose, float maleScale, params string[] maleNames)
        {
            s.maleName = male;
            s.youngName = young;
            s.maleNames = maleNames;
            s.breedingCost = treat;
            s.maturityDays = maturity;
            s.gestationDays = gestation;
            s.recoveryDays = recovery;
            s.litter = new Vector2Int(fewest, most);
            s.birthScale = birthScale;
            s.noseReach = nose;
            s.maleScale = maleScale;
        }

        static void Economy(SpeciesDefinition s, float price, float dailyCare, int maxOwned, string product, string verb, string label, float perHour, float capacity, float minHarvest)
        {
            s.starterCount = 0;
            s.price = price;
            s.dailyCare = dailyCare;
            s.maxOwned = maxOwned;
            s.product = product;
            s.harvestVerb = verb;
            s.productLabel = label;
            s.productPerHour = perHour;
            s.productCapacity = capacity;
            s.minHarvest = minHarvest;
        }

        static void Body(SpeciesDefinition s, Vector2 weight, float radius, float reach, float muzzle, float speed, float turn)
        {
            s.adultWeight = weight;
            s.bodyRadius = radius;
            s.reach = reach;
            s.muzzleHeight = muzzle;
            s.walkSpeed = speed;
            s.turnSpeed = turn;
        }

        static void Needs(SpeciesDefinition s, string feed, float foodCapacity, float waterCapacity)
        {
            s.feed = feed;
            s.foodCapacity = foodCapacity;
            s.waterCapacity = waterCapacity;
        }
    }
}
