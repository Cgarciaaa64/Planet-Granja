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
        /// <summary>Altura del comedero del que come o bebe, en metros.</summary>
        public float RimHeight;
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

        /// <summary>Medidas del movimiento de una especie. Los valores por defecto son los de una vaca.</summary>
        [Serializable]
        public class Motion
        {
            [Tooltip("Medio recorrido del casco mientras apoya.")]
            public float halfStride = 0.33f;
            public float lift = 0.13f;
            [Tooltip("Cuánto baja el cuerpo al caminar, para que alcancen las patas.")]
            public float walkDrop = 0.055f;
            public float lieDrop = 0.6f;
            public float lieSeconds = 2.6f;
            [Tooltip("Del centro a los puntos donde mide la pendiente, delante y detrás.")]
            public Vector2 footing = new Vector2(0.55f, 0.65f);
            [Tooltip("Grados que giran la base del cuello, su mitad y la cabeza al bajar al suelo.")]
            public Vector3 headDown = new Vector3(80f, 20f, -50f);
            [Tooltip("Grados que se inclina el cuerpo al bajar la cabeza.")]
            public float bodyTilt = 2.5f;
            [Tooltip("Altura del hocico con la cabeza alta y en el suelo.")]
            public Vector2 muzzle = new Vector2(1.245f, 0.12f);
            public float chewSpeed = 1f;
            [Tooltip("Vaivén de la cabeza al andar, en metros. Propio de las aves.")]
            public float headBob;
            [Tooltip("Velocidad a la que el paso alcanza toda su amplitud.")]
            public float fullStrideSpeed = 0.8f;
        }

        const float StanceShare = 0.62f;

        [SerializeField] Transform body, chest, hips, neckBase, neckMiddle, head, leftEar, rightEar;
        [SerializeField] Transform[] tail = Array.Empty<Transform>();
        [SerializeField] Leg[] legs = Array.Empty<Leg>();
        [SerializeField] Motion motion = new Motion();

        struct LegRest
        {
            public Vector3 UpperDirection, LowerDirection;
            public float UpperLength, LowerLength;
        }

        LegRest[] _rest;
        Vector3 _bodyRest, _headRest;
        float _cycle, _walk, _lie, _headDown, _time, _pitch, _seed, _earFlick, _nextFlick, _tender, _suckle, _look, _lookTarget, _nextLook;

        public void Configure(Transform[] core, Transform[] tailBones, Leg[] legBones, Motion motionValues)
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
            motion = motionValues;
        }

        public void SetSeed(float seed)
        {
            _seed = seed;
            _time = seed * 13.7f;
            _cycle = seed * 0.37f % 1f;
        }

        /// <summary>Las crías tienen la cabeza grande para su cuerpo.</summary>
        public void SetYouth(float youth) => head.localScale = Vector3.one * (1f + 0.32f * Mathf.Clamp01(youth));

        /// <summary>Coloca el esqueleto ya en la postura final, sin transición.</summary>
        public void Snap(in AnimalPose pose, IWorldGround ground)
        {
            _lie = pose.Activity == Activity.Lying ? 1f : 0f;
            _headDown = HeadTarget(pose);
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
            _walk = Damp(_walk, Mathf.Max(Mathf.Clamp01(pose.Speed / motion.fullStrideSpeed), turning), 6f, deltaTime);
            _lie = Mathf.MoveTowards(_lie, pose.Activity == Activity.Lying ? 1f : 0f, deltaTime / motion.lieSeconds);
            _headDown = Damp(_headDown, HeadTarget(pose), 1.9f, deltaTime);
            _cycle = Mathf.Repeat(_cycle + (pose.Speed / transform.lossyScale.y + turning * motion.halfStride * 1.8f) * StanceShare / (2f * motion.halfStride) * deltaTime, 1f);

            PoseBody(pose, deltaTime, ground);
            PoseNeck(pose, deltaTime);
            for (int i = 0; i < legs.Length; i++)
                PoseLeg(legs[i], _rest[i], ground);
            PoseTail(pose);
        }

        float HeadTarget(in AnimalPose pose)
        {
            if (pose.Activity == Activity.Grazing)
                return 1f;
            if (pose.Activity == Activity.Courting)
                return 0.1f;
            if (pose.Activity != Activity.Eating && pose.Activity != Activity.Drinking)
                return 0f;
            // Un palmo por debajo del borde. Al principio el cuello gira mucho y la cabeza baja poco.
            float target = pose.RimHeight / transform.lossyScale.y - 0.05f * motion.muzzle.x;
            return Mathf.Pow(Mathf.InverseLerp(motion.muzzle.x, motion.muzzle.y, target), 0.75f);
        }

        void PoseBody(in AnimalPose pose, float deltaTime, IWorldGround ground)
        {
            float lie = Ease(_lie), beat = _cycle * Mathf.PI * 2f;
            float bob = _walk * motion.walkDrop * (1f + 0.22f * Mathf.Cos(beat * 2f));
            float breath = 0.004f * _bodyRest.y * Mathf.Sin(_time * 1.6f);
            body.localPosition = _bodyRest + new Vector3(0.012f * _bodyRest.y * _walk * Mathf.Sin(beat), breath - bob - motion.lieDrop * lie, 0f);

            // El lomo sigue la pendiente del terreno.
            Vector3 origin = transform.position, forward = transform.forward;
            float scale = transform.lossyScale.y, span = (motion.footing.x + motion.footing.y) * scale;
            float front = Height(ground, origin + forward * motion.footing.x * scale), back = Height(ground, origin - forward * motion.footing.y * scale);
            _pitch = Damp(_pitch, Mathf.Clamp(-Mathf.Atan2(front - back, span) * Mathf.Rad2Deg, -25f, 25f), 7f, deltaTime <= 0f ? 1f : deltaTime);
            // Al tumbarse dobla primero las manos; al levantarse sube primero las patas.
            float kneel = Mathf.Sin(_lie * Mathf.PI) * 9f;
            body.localRotation = Quaternion.Euler(_pitch + kneel + _headDown * motion.bodyTilt, 0f, 1.3f * _walk * Mathf.Sin(beat) + 7f * lie);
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
            float rhythm = _time * motion.chewSpeed;
            float chew = pose.Activity == Activity.Grazing ? 4.5f * Mathf.Sin(rhythm * 5.2f) + 6f * Mathf.Sin(_time * 0.9f + _seed)
                : pose.Activity == Activity.Eating ? 5f * Mathf.Sin(rhythm * 4.6f)
                : pose.Activity == Activity.Drinking ? 1.5f * Mathf.Sin(rhythm * 6f)
                : 0.8f * Mathf.Sin(_time * 4f);
            float sweep = pose.Activity == Activity.Grazing ? 11f * Mathf.Sin(_time * 0.55f + _seed) : 0f;
            float lift = 0f, tilt = 0f;
            _tender = Mathf.MoveTowards(_tender, pose.Activity == Activity.Courting ? 1f : 0f, deltaTime * 1.2f);
            _suckle = Mathf.MoveTowards(_suckle, pose.Activity == Activity.Nursing ? 1f : 0f, deltaTime * 1.5f);
            if (_tender > 0f)
            {
                // Se saludan frotando las caras, cada uno a su ritmo.
                sweep += _tender * 15f * Mathf.Sin(_time * 1.5f + _seed);
                tilt = _tender * 13f * Mathf.Sin(_time * 1.5f + _seed + 0.9f);
                lift = _tender * 5f * Mathf.Sin(_time * 0.8f + _seed);
            }
            // La cría estira el cuello hacia arriba y da empujoncitos.
            lift -= _suckle * (20f + 5f * Mathf.Sin(_time * 7f));
            float nod = 3f * _walk * Mathf.Sin(beat);

            neckBase.localRotation = Quaternion.Euler(motion.headDown.x * down + nod + lift, _look * 0.35f + sweep * 0.6f, 0f);
            neckMiddle.localRotation = Quaternion.Euler(motion.headDown.y * down + nod * 0.5f, _look * 0.3f + sweep * 0.4f, 0f);
            head.localRotation = Quaternion.Euler(motion.headDown.z * Mathf.Lerp(down, down * down, 0.9f) + chew * 0.6f - nod, _look * 0.35f + sweep * 0.5f * _tender, chew * 0.25f + tilt);

            // Las aves mantienen la cabeza quieta en el aire y la adelantan de golpe en cada paso.
            if (motion.headBob > 0f)
                head.localPosition = _headRest + new Vector3(0f, 0f, motion.headBob * _walk * (Mathf.Repeat(_cycle * 2f, 1f) - 0.5f) * -2f);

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
                reach = Mathf.Lerp(motion.halfStride, -motion.halfStride, t / StanceShare);
            }
            else
            {
                float swing = (t - StanceShare) / (1f - StanceShare);
                reach = Mathf.Lerp(-motion.halfStride, motion.halfStride, Ease(swing));
                lift = motion.lift * Mathf.Sin(swing * Mathf.PI);
            }
            float lie = Ease(_lie);
            Vector3 local = leg.foot + new Vector3(0f, lift * _walk, reach * _walk);
            local = Vector3.Lerp(local, leg.folded, lie);
            Vector3 target = transform.TransformPoint(local);
            target.y = Height(ground, target) + local.y * transform.lossyScale.y;

            Vector3 hip = leg.upper.position, toFoot = target - hip;
            float upper = rest.UpperLength * transform.lossyScale.y, lower = rest.LowerLength * transform.lossyScale.y;
            float distance = Mathf.Clamp(toFoot.magnitude, Mathf.Abs(upper - lower) * 1.02f + 0.0001f, (upper + lower) * 0.998f);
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
            float swing = (12f + 10f * Mathf.Sin(_time * 0.31f + _seed)) * Mathf.Sin(_time * Mathf.Lerp(1.9f, 6.5f, Mathf.Max(_suckle, _tender * 0.5f)) + _seed), lie = Ease(_lie);
            for (int i = 0; i < tail.Length; i++)
                tail[i].localRotation = Quaternion.Euler(i == 0 ? 6f * _walk - 30f * lie : 5f * Mathf.Sin(_time * 1.3f + i), 0f, swing * (0.4f + 0.35f * i) + (i == 0 ? 0f : 14f * lie));
        }

        void MeasureRest()
        {
            _bodyRest = body.localPosition;
            _headRest = head.localPosition;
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
