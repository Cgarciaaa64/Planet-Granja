using System;
using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Animals
{
    /// <summary>Lo que la animación necesita saber en cada fotograma.</summary>
    public struct AnimalPose
    {
        public Activity Activity;
        /// <summary>Metros por segundo.</summary>
        public float Speed;
        /// <summary>Grados por segundo.</summary>
        public float Turn;
    }

    /// <summary>
    /// Anima un cuadrúpedo por código. En cada paso el casco queda clavado en el suelo mientras apoya y las
    /// articulaciones se resuelven a partir de él, así que ni patina ni flota en pendiente.
    /// </summary>
    public sealed class AnimalRig : MonoBehaviour
    {
        [Serializable]
        public struct Leg
        {
            public Transform upper, lower;
            [Tooltip("Posición del casco en reposo, respecto al animal.")]
            public Vector3 foot;
            [Tooltip("Dónde queda el casco al tumbarse.")]
            public Vector3 folded;
            [Tooltip("Hacia dónde apunta la articulación: 1 adelante, -1 atrás.")]
            public float bend;
            [Range(0f, 1f)] public float phase;
        }

        const float StepsPerMeter = 1f / 1.06f;
        const float StanceShare = 0.62f;
        const float HalfStride = 0.33f;
        const float LieDrop = 0.6f;
        const float LieSeconds = 2.6f;

        [SerializeField] Transform body, chest, hips, neckBase, neckMiddle, head, leftEar, rightEar;
        [SerializeField] Transform[] tail = Array.Empty<Transform>();
        [SerializeField] Leg[] legs = Array.Empty<Leg>();

        struct LegRest
        {
            public Vector3 UpperDirection, LowerDirection;
            public float UpperLength, LowerLength;
        }

        LegRest[] _rest;
        Vector3 _bodyRest;
        float _cycle, _walk, _lie, _headDown, _time, _pitch, _seed, _earFlick, _nextFlick, _look, _lookTarget, _nextLook;

        public void Configure(Transform[] core, Transform[] tailBones, Leg[] legBones)
        {
            body = core[0];
            chest = core[1];
            hips = core[2];
            neckBase = core[3];
            neckMiddle = core[4];
            head = core[5];
            leftEar = core[6];
            rightEar = core[7];
            tail = tailBones;
            legs = legBones;
        }

        public void SetSeed(float seed)
        {
            _seed = seed;
            _time = seed * 13.7f;
            _cycle = seed * 0.37f % 1f;
        }

        /// <summary>Coloca el esqueleto ya en la postura final, sin transición.</summary>
        public void Snap(in AnimalPose pose, IWorldGround ground)
        {
            _lie = pose.Activity == Activity.Lying ? 1f : 0f;
            _headDown = HeadTarget(pose.Activity);
            _walk = 0f;
            _pitch = 0f;
            Animate(pose, 0f, ground);
        }

        public void Animate(in AnimalPose pose, float deltaTime, IWorldGround ground)
        {
            if (_rest == null)
                MeasureRest();
            _time += deltaTime;
            float turning = Mathf.Clamp01(Mathf.Abs(pose.Turn) / 60f) * 0.35f;
            _walk = Damp(_walk, Mathf.Max(Mathf.Clamp01(pose.Speed / 0.8f), turning), 6f, deltaTime);
            _lie = Mathf.MoveTowards(_lie, pose.Activity == Activity.Lying ? 1f : 0f, deltaTime / LieSeconds);
            _headDown = Damp(_headDown, HeadTarget(pose.Activity), 1.9f, deltaTime);
            _cycle = Mathf.Repeat(_cycle + (pose.Speed + turning * 0.6f) * StepsPerMeter * deltaTime, 1f);

            PoseBody(pose, deltaTime, ground);
            PoseNeck(pose, deltaTime);
            for (int i = 0; i < legs.Length; i++)
                PoseLeg(legs[i], _rest[i], ground);
            PoseTail(pose);
        }

        static float HeadTarget(Activity activity) => activity switch
        {
            Activity.Grazing => 1f,
            Activity.Eating => 0.47f,
            Activity.Drinking => 0.56f,
            _ => 0f,
        };

        void PoseBody(in AnimalPose pose, float deltaTime, IWorldGround ground)
        {
            float lie = Ease(_lie), beat = _cycle * Mathf.PI * 2f;
            float bob = _walk * (0.055f + 0.012f * Mathf.Cos(beat * 2f));
            float breath = 0.004f * Mathf.Sin(_time * 1.6f);
            body.localPosition = _bodyRest + new Vector3(0.012f * _walk * Mathf.Sin(beat), breath - bob - LieDrop * lie, 0f);

            // El lomo sigue la pendiente del terreno.
            Vector3 origin = transform.position, forward = transform.forward;
            float front = Height(ground, origin + forward * 0.55f), back = Height(ground, origin - forward * 0.65f);
            _pitch = Damp(_pitch, Mathf.Clamp(-Mathf.Atan2(front - back, 1.2f) * Mathf.Rad2Deg, -25f, 25f), 7f, deltaTime <= 0f ? 1f : deltaTime);
            // Al tumbarse dobla primero las manos; al levantarse sube primero las patas.
            float kneel = Mathf.Sin(_lie * Mathf.PI) * 9f;
            body.localRotation = Quaternion.Euler(_pitch + kneel + _headDown * 2.5f, 0f, 1.3f * _walk * Mathf.Sin(beat) + 7f * lie);
            chest.localRotation = Quaternion.Euler(0f, 1.6f * _walk * Mathf.Sin(beat), 0f);
            hips.localRotation = Quaternion.Euler(0f, -2.2f * _walk * Mathf.Sin(beat), 1.5f * _walk * Mathf.Sin(beat));
            chest.localScale = Vector3.one * (1f + 0.008f * Mathf.Sin(_time * 1.6f));
        }

        void PoseNeck(in AnimalPose pose, float deltaTime)
        {
            float beat = _cycle * Mathf.PI * 4f, down = _headDown;
            if (_time > _nextLook)
            {
                _lookTarget = down > 0.3f ? 0f : (Hash(_time) - 0.5f) * 60f;
                _nextLook = _time + 3f + Hash(_time + 5f) * 6f;
            }
            _look = Damp(_look, pose.Speed > 0.1f ? Mathf.Clamp(pose.Turn * 0.35f, -25f, 25f) : _lookTarget * (1f - down), 1.7f, deltaTime);

            // Mordiscos cortos al pastar, sorbos al beber y rumia el resto del tiempo.
            float chew = pose.Activity == Activity.Grazing ? 4.5f * Mathf.Sin(_time * 5.2f) + 6f * Mathf.Sin(_time * 0.9f + _seed)
                : pose.Activity == Activity.Eating ? 5f * Mathf.Sin(_time * 4.6f)
                : pose.Activity == Activity.Drinking ? 1.5f * Mathf.Sin(_time * 6f)
                : 0.8f * Mathf.Sin(_time * 4f);
            float sweep = pose.Activity == Activity.Grazing ? 11f * Mathf.Sin(_time * 0.55f + _seed) : 0f;
            float nod = 3f * _walk * Mathf.Sin(beat);

            neckBase.localRotation = Quaternion.Euler(80f * down + nod, _look * 0.35f + sweep * 0.6f, 0f);
            neckMiddle.localRotation = Quaternion.Euler(20f * down + nod * 0.5f, _look * 0.3f + sweep * 0.4f, 0f);
            head.localRotation = Quaternion.Euler(-46f * down * down - 4f * down + chew * 0.6f - nod, _look * 0.35f, chew * 0.25f);

            if (_time > _nextFlick)
            {
                _earFlick = 1f;
                _nextFlick = _time + 1.5f + Hash(_time + 11f) * 5f;
            }
            _earFlick = Mathf.Max(0f, _earFlick - deltaTime * 2.2f);
            float flick = Mathf.Sin(_earFlick * Mathf.PI * 3f) * 26f * _earFlick;
            leftEar.localRotation = Quaternion.Euler(0f, flick, 6f * Mathf.Sin(_time * 0.7f));
            rightEar.localRotation = Quaternion.Euler(0f, -flick * 0.6f, -6f * Mathf.Sin(_time * 0.8f + 1f));
        }

        void PoseLeg(in Leg leg, in LegRest rest, IWorldGround ground)
        {
            float t = Mathf.Repeat(_cycle + leg.phase, 1f), reach, lift = 0f;
            if (t < StanceShare)
            {
                reach = Mathf.Lerp(HalfStride, -HalfStride, t / StanceShare);
            }
            else
            {
                float swing = (t - StanceShare) / (1f - StanceShare);
                reach = Mathf.Lerp(-HalfStride, HalfStride, Ease(swing));
                lift = 0.13f * Mathf.Sin(swing * Mathf.PI);
            }
            float lie = Ease(_lie);
            Vector3 local = leg.foot + new Vector3(0f, lift * _walk, reach * _walk);
            local = Vector3.Lerp(local, leg.folded, lie);
            Vector3 target = transform.TransformPoint(local);
            target.y = Height(ground, target) + local.y * transform.lossyScale.y;

            Vector3 hip = leg.upper.position, toFoot = target - hip;
            float upper = rest.UpperLength * transform.lossyScale.y, lower = rest.LowerLength * transform.lossyScale.y;
            float distance = Mathf.Clamp(toFoot.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.002f);
            Vector3 along = toFoot.normalized;
            float offset = (upper * upper - lower * lower + distance * distance) / (2f * distance);
            float height = Mathf.Sqrt(Mathf.Max(0f, upper * upper - offset * offset));
            Vector3 side = Vector3.ProjectOnPlane(transform.forward * leg.bend, along).normalized;
            Vector3 knee = hip + along * offset + side * height;

            Quaternion upright = transform.rotation;
            leg.upper.rotation = Quaternion.FromToRotation(upright * rest.UpperDirection, knee - hip) * upright;
            leg.lower.rotation = Quaternion.FromToRotation(upright * rest.LowerDirection, hip + along * distance - knee) * upright;
        }

        void PoseTail(in AnimalPose pose)
        {
            float swing = (12f + 10f * Mathf.Sin(_time * 0.31f + _seed)) * Mathf.Sin(_time * 1.9f + _seed), lie = Ease(_lie);
            for (int i = 0; i < tail.Length; i++)
                tail[i].localRotation = Quaternion.Euler(i == 0 ? 6f * _walk - 30f * lie : 5f * Mathf.Sin(_time * 1.3f + i), 0f, swing * (0.4f + 0.35f * i) + (i == 0 ? 0f : 14f * lie));
        }

        void MeasureRest()
        {
            _bodyRest = body.localPosition;
            _rest = new LegRest[legs.Length];
            Quaternion toLocal = Quaternion.Inverse(transform.rotation);
            float scale = 1f / transform.lossyScale.y;
            for (int i = 0; i < legs.Length; i++)
            {
                Vector3 upper = toLocal * (legs[i].lower.position - legs[i].upper.position) * scale;
                Vector3 lower = transform.InverseTransformPoint(legs[i].lower.position);
                lower = legs[i].foot - lower;
                _rest[i] = new LegRest { UpperDirection = upper.normalized, UpperLength = upper.magnitude, LowerDirection = lower.normalized, LowerLength = lower.magnitude };
            }
        }

        float Hash(float value) => Noise.Hash01((int)(value * 10f), (int)(_seed * 7f), 31);

        static float Height(IWorldGround ground, Vector3 point) => ground?.GetHeight(point.x, point.z) ?? 0f;

        static float Ease(float t) => t * t * (3f - 2f * t);

        static float Damp(float from, float to, float sharpness, float deltaTime) => Mathf.Lerp(from, to, 1f - Mathf.Exp(-sharpness * deltaTime));
    }
}
