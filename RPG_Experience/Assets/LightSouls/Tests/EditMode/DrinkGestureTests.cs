using LightSouls.Potions;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>K5.1 – Geometry decisions of the drinking gesture (default settings).</summary>
    public class DrinkGestureTests
    {
        // Head 1.6 m above the origin looking along +Z.
        // With the defaults the mouth is at (0, 1.52, 0.08) and the chest at (0, 1.2, 0.1).
        static readonly Pose s_Head = new Pose(new Vector3(0f, 1.6f, 0f), Quaternion.identity);
        static readonly Vector3 s_Mouth = new Vector3(0f, 1.52f, 0.08f);
        static readonly Vector3 s_Chest = new Vector3(0f, 1.2f, 0.1f);
        static readonly Vector3 s_TiltedUp = Vector3.forward;   // bottle lying horizontally (90°)
        static readonly Vector3 s_UprightUp = Vector3.up;       // bottle standing (0°)

        DrinkGestureSettings m_Settings;

        [SetUp]
        public void SetUp() => m_Settings = new DrinkGestureSettings();

        [Test]
        public void NearMouthAndTilted_IsDrinking()
        {
            Assert.IsTrue(DrinkGesture.IsDrinking(s_Mouth, s_TiltedUp, s_Head, m_Settings));
        }

        [Test]
        public void NearMouthButUpright_IsNotDrinking()
        {
            Assert.IsFalse(DrinkGesture.IsDrinking(s_Mouth, s_UprightUp, s_Head, m_Settings));
        }

        [Test]
        public void NearMouthWithTooLittleTilt_IsNotDrinking()
        {
            var tilted50 = Quaternion.Euler(50f, 0f, 0f) * Vector3.up;

            Assert.IsFalse(DrinkGesture.IsDrinking(s_Mouth, tilted50, s_Head, m_Settings));
        }

        [Test]
        public void FarAwayAndTilted_IsNotDrinking()
        {
            var armsLength = new Vector3(0f, 1.2f, 0.6f);

            Assert.IsFalse(DrinkGesture.IsDrinking(armsLength, s_TiltedUp, s_Head, m_Settings));
        }

        [Test]
        public void AtChestUpright_IsDrinking()
        {
            m_Settings.ChestZoneEnabled = true;   // off by default: only the mouth counts in the game
            Assert.IsTrue(DrinkGesture.IsAtChest(s_Chest, s_UprightUp, s_Head, m_Settings));
            Assert.IsTrue(DrinkGesture.IsDrinking(s_Chest, s_UprightUp, s_Head, m_Settings));
        }

        [Test]
        public void AtChest_WhenChestZoneDisabled_IsNotDrinking()
        {
            // The default: an upright bottle at the chest (on its way to the belt) is not drunk.

            Assert.IsFalse(DrinkGesture.IsDrinking(s_Chest, s_UprightUp, s_Head, m_Settings));
        }

        [Test]
        public void AtChestUpright_WhenChestRequiresTilt_IsNotDrinking()
        {
            m_Settings.ChestZoneEnabled = true;
            m_Settings.ChestRequiresTilt = true;

            Assert.IsFalse(DrinkGesture.IsDrinking(s_Chest, s_UprightUp, s_Head, m_Settings));
            Assert.IsTrue(DrinkGesture.IsDrinking(s_Chest, s_TiltedUp, s_Head, m_Settings));
        }

        [Test]
        public void MouthFollowsHeadYaw()
        {
            var headTurnedRight = new Pose(s_Head.position, Quaternion.Euler(0f, 90f, 0f));
            var mouthWhenTurned = new Vector3(0.08f, 1.52f, 0f);

            Assert.IsTrue(DrinkGesture.IsAtMouth(mouthWhenTurned, Vector3.right, headTurnedRight, m_Settings));
            Assert.IsFalse(DrinkGesture.IsAtMouth(new Vector3(-0.08f, 1.52f, 0f), Vector3.right, headTurnedRight, m_Settings));
        }

        [Test]
        public void ChestIgnoresHeadPitch()
        {
            var lookingDown = new Pose(s_Head.position, Quaternion.Euler(60f, 0f, 0f));

            var chest = DrinkGesture.ChestPoint(lookingDown, m_Settings);

            Assert.That(Vector3.Distance(chest, s_Chest), Is.LessThan(0.001f));
        }

        [Test]
        public void TiltAngle_MeasuresAngleFromWorldUp()
        {
            Assert.AreEqual(0f, DrinkGesture.TiltAngle(Vector3.up), 0.01f);
            Assert.AreEqual(90f, DrinkGesture.TiltAngle(Vector3.forward), 0.01f);
            Assert.AreEqual(180f, DrinkGesture.TiltAngle(Vector3.down), 0.01f);
        }
    }
}
