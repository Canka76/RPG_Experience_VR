using LightSouls.Spells;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>Staff attacks: trigger tap vs. rune drawing, and the big fireball's damage falloff.</summary>
    public class StaffAttackTests
    {
        [TestCase(0f, true)]
        [TestCase(0.05f, true)]
        [TestCase(0.12f, true)]
        [TestCase(0.13f, false)]
        [TestCase(0.9f, false)]
        public void ShortPressIsATapLongStrokeIsADrawing(float path, bool tap) =>
            Assert.That(SpellGestureInput.IsTap(path, 0.12f), Is.EqualTo(tap));

        [Test]
        public void ExplosionDealsFullDamageAtTheCentre() =>
            Assert.That(FireballProjectile.ExplosionDamageAt(0f, 4f, 40f, 0.5f), Is.EqualTo(40f).Within(0.001f));

        [Test]
        public void ExplosionFallsOffToTheEdgeFraction()
        {
            Assert.That(FireballProjectile.ExplosionDamageAt(2f, 4f, 40f, 0.5f), Is.EqualTo(30f).Within(0.001f));
            Assert.That(FireballProjectile.ExplosionDamageAt(4f, 4f, 40f, 0.5f), Is.EqualTo(20f).Within(0.001f));
        }

        [Test]
        public void ExplosionDoesNothingOutsideItsRadius() =>
            Assert.That(FireballProjectile.ExplosionDamageAt(4.1f, 4f, 40f, 0.5f), Is.Zero);
    }
}
