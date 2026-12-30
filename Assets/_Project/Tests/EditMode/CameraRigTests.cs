using ImperioAnimal.CameraSystem;
using NUnit.Framework;
using UnityEngine;

namespace ImperioAnimal.Tests.EditMode
{
    public sealed class CameraRigTests
    {
        CameraRigSettings _settings;
        FlatGround _ground;
        CameraRig _rig;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<CameraRigSettings>();
            _ground = new FlatGround();
            _rig = new CameraRig(_settings, _ground);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        [Test]
        public void Zoom_StaysWithinLimits()
        {
            _rig.Zoom(500f);
            Assert.That(_rig.Target.Distance, Is.EqualTo(_settings.minDistance).Within(0.001f));
            _rig.Zoom(-500f);
            Assert.That(_rig.Target.Distance, Is.EqualTo(_settings.maxDistance).Within(0.001f));
        }

        [Test]
        public void Pitch_StaysWithinLimits()
        {
            _rig.Rotate(0f, 1000f);
            Assert.That(_rig.Target.Pitch, Is.EqualTo(_settings.maxPitch));
            _rig.Rotate(0f, -1000f);
            Assert.That(_rig.Target.Pitch, Is.EqualTo(_settings.minPitch));
        }

        [Test]
        public void Focus_NeverLeavesPlayableArea()
        {
            for (int i = 0; i < 500; i++)
                _rig.Pan(new Vector2(1f, 1f), true, 0.1f);
            Vector3 focus = _rig.Target.Focus;
            Assert.That(Mathf.Abs(focus.x), Is.LessThanOrEqualTo(500f));
            Assert.That(Mathf.Abs(focus.z), Is.LessThanOrEqualTo(500f));
        }

        [Test]
        public void Pan_FollowsViewDirection()
        {
            _rig.SetTarget(new CameraRigState { Yaw = 90f, Pitch = 45f, Distance = 50f });
            _rig.Pan(Vector2.up, false, 0.5f);
            Assert.That(_rig.Target.Focus.x, Is.GreaterThan(1f), "Mirando al este, adelante es +X");
            Assert.That(_rig.Target.Focus.z, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void Zoom_KeepsPointUnderCursorStill()
        {
            _rig.SetTarget(new CameraRigState { Yaw = 30f, Pitch = 50f, Distance = 200f });
            _rig.Snap();
            var anchor = new Vector3(40f, _ground.Height, 25f);
            Vector2 before = Direction(anchor);
            _rig.Zoom(4f, anchor);
            for (int i = 0; i < 20; i++)
            {
                _rig.Tick(0.016f);
                Assert.That(Vector2.Distance(Direction(anchor), before), Is.LessThan(0.002f), "También durante la transición");
            }
        }

        [Test]
        public void Smoothing_IsIndependentOfFrameRate()
        {
            var other = new CameraRig(_settings, _ground);
            _rig.Rotate(80f, 20f);
            other.Rotate(80f, 20f);
            for (int i = 0; i < 6; i++)
                _rig.Tick(1f / 30f);
            for (int i = 0; i < 24; i++)
                other.Tick(1f / 120f);
            Assert.That(_rig.Current.Yaw, Is.EqualTo(other.Current.Yaw).Within(0.01f));
            Assert.That(_rig.Current.Pitch, Is.EqualTo(other.Current.Pitch).Within(0.01f));
        }

        [Test]
        public void Camera_NeverGoesBelowGround()
        {
            _rig.SetTarget(new CameraRigState { Pitch = 0f, Distance = 60f });
            _rig.Snap();
            _ground.Height = 45f;
            Assert.That(_rig.GetPose().position.y, Is.GreaterThanOrEqualTo(45f + _settings.groundClearance - 0.001f));
        }

        [Test]
        public void Recenter_TurnsTheShortWay()
        {
            _rig.Rotate(700f, 0f);
            _rig.Snap();
            _rig.Recenter();
            Assert.That(Mathf.Abs(_rig.Target.Yaw - _rig.Current.Yaw), Is.LessThanOrEqualTo(180f));
        }

        [Test]
        public void LongRotation_WrapsWithoutJump()
        {
            _rig.Rotate(715f - _rig.Target.Yaw, 0f);
            _rig.Snap();
            Quaternion before = _rig.GetPose().rotation;
            _rig.Rotate(10f, 0f);
            _rig.Tick(0f);
            Assert.That(Quaternion.Angle(before, _rig.GetPose().rotation), Is.LessThan(0.1f));
            Assert.That(Mathf.Abs(_rig.Target.Yaw), Is.LessThan(720f));
        }

        /// <summary>Posición de un punto en pantalla, en unidades de tangente.</summary>
        Vector2 Direction(Vector3 point)
        {
            Pose pose = _rig.GetPose();
            Vector3 local = Quaternion.Inverse(pose.rotation) * (point - pose.position);
            return new Vector2(local.x, local.y) / local.z;
        }
    }
}
