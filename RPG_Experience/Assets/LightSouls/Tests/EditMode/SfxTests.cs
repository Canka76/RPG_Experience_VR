using LightSouls.Audio;
using NUnit.Framework;
using UnityEngine;

namespace LightSouls.Tests
{
    /// <summary>Audio – Clip variant choice, volume/pitch jitter and the library lookup.</summary>
    public class SfxTests
    {
        [Test]
        public void Picker_NoClips_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, SfxVariantPicker.Pick(0, -1, 0.5f));
        }

        [Test]
        public void Picker_OneClip_AlwaysReturnsIt()
        {
            Assert.AreEqual(0, SfxVariantPicker.Pick(1, 0, 0.9f));
        }

        [Test]
        public void Picker_NeverRepeatsThePreviousClip()
        {
            for (int previous = 0; previous < 3; previous++)
            {
                foreach (float random in new[] { 0f, 0.2f, 0.5f, 0.75f, 0.999f, 1f })
                {
                    int index = SfxVariantPicker.Pick(3, previous, random);
                    Assert.AreNotEqual(previous, index, $"previous {previous}, random {random}");
                    Assert.That(index, Is.InRange(0, 2));
                }
            }
        }

        [Test]
        public void Picker_WithoutPrevious_CoversEveryClip()
        {
            Assert.AreEqual(0, SfxVariantPicker.Pick(3, -1, 0f));
            Assert.AreEqual(1, SfxVariantPicker.Pick(3, -1, 0.5f));
            Assert.AreEqual(2, SfxVariantPicker.Pick(3, -1, 1f));
        }

        [Test]
        public void Settings_Jitter_StaysInsideItsRange()
        {
            var settings = new SfxCueSettings(SfxCue.SwordHit, null, volume: 0.8f, volumeJitter: 0.1f, pitchJitter: 0.05f);

            Assert.AreEqual(0.8f, settings.SampleVolume(0.5f), 1e-5f);
            Assert.AreEqual(0.72f, settings.SampleVolume(0f), 1e-5f);
            Assert.AreEqual(0.88f, settings.SampleVolume(1f), 1e-5f);
            Assert.AreEqual(1f, settings.SamplePitch(0.5f), 1e-5f);
            Assert.AreEqual(0.95f, settings.SamplePitch(0f), 1e-5f);
            Assert.AreEqual(1.05f, settings.SamplePitch(1f), 1e-5f);
        }

        [Test]
        public void Settings_Volume_NeverExceedsOne()
        {
            var settings = new SfxCueSettings(SfxCue.FireballImpact, null, volume: 1f, volumeJitter: 0.5f);
            Assert.LessOrEqual(settings.SampleVolume(1f), 1f);
        }

        [Test]
        public void Library_FindsOnlyCuesWithClips()
        {
            var library = ScriptableObject.CreateInstance<SfxLibrary>();
            var clip = AudioClip.Create("test", 441, 1, 44100, false);
            try
            {
                library.SetCues(new[]
                {
                    new SfxCueSettings(SfxCue.SwordSwing, new AudioClip[0]),
                    new SfxCueSettings(SfxCue.SwordHit, new[] { clip }),
                });

                Assert.IsTrue(library.TryGet(SfxCue.SwordHit, out var hit));
                Assert.AreSame(clip, hit.Clips[0]);
                Assert.IsFalse(library.TryGet(SfxCue.SwordSwing, out _), "a cue without clips is silent");
                Assert.IsFalse(library.TryGet(SfxCue.PlayerHurt, out _));
            }
            finally
            {
                Object.DestroyImmediate(clip);
                Object.DestroyImmediate(library);
            }
        }

        [Test]
        public void Library_InResources_HasEveryCue()
        {
            var library = Resources.Load<SfxLibrary>(SfxLibrary.ResourcePath);
            Assert.IsNotNull(library, "Resources/SfxLibrary.asset is missing");
            foreach (SfxCue cue in System.Enum.GetValues(typeof(SfxCue)))
            {
                if (cue != SfxCue.None)
                    Assert.IsTrue(library.TryGet(cue, out _), $"{cue} has no clips");
            }
        }
    }
}
