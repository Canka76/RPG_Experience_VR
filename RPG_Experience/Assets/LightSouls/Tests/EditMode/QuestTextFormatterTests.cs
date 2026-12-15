using LightSouls.Quest;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>K1.5 – Layout of the quest scroll body text.</summary>
    public class QuestTextFormatterTests
    {
        [Test]
        public void BuildBody_DescriptionHeaderAndBullets()
        {
            var body = QuestTextFormatter.BuildBody("Hazırlan.", new[] { "Asayı al", "Zindana gir" }, "Hedefler");

            Assert.AreEqual("Hazırlan.\n\n<b>Hedefler</b>\n• Asayı al\n• Zindana gir", body);
        }

        [Test]
        public void BuildBody_SkipsEmptyObjectives()
        {
            var body = QuestTextFormatter.BuildBody(string.Empty, new[] { " ", "Can iksirini iç", null }, string.Empty);

            Assert.AreEqual("• Can iksirini iç", body);
        }

        [Test]
        public void BuildBody_NoObjectives_ReturnsDescriptionOnly()
        {
            Assert.AreEqual("Sadece metin", QuestTextFormatter.BuildBody("  Sadece metin ", null, "Hedefler"));
            Assert.AreEqual(string.Empty, QuestTextFormatter.BuildBody(null, new string[0], "Hedefler"));
        }

        [TestCase("İlk Sınav", "İLK SINAV")]
        [TestCase("Zindana giriş", "ZİNDANA GİRİŞ")]
        [TestCase("çöüğışi", "ÇÖÜĞIŞİ")]
        public void FormatTitle_Uppercase_AppliesTurkishCasing(string rawTitle, string expected)
        {
            Assert.AreEqual(expected, QuestTextFormatter.FormatTitle(rawTitle, uppercase: true));
        }

        [Test]
        public void FormatTitle_NoUppercaseOrEmpty_TrimsOrReturnsEmpty()
        {
            Assert.AreEqual("İlk Sınav", QuestTextFormatter.FormatTitle("  İlk Sınav  ", uppercase: false));
            Assert.AreEqual(string.Empty, QuestTextFormatter.FormatTitle(null, uppercase: true));
            Assert.AreEqual(string.Empty, QuestTextFormatter.FormatTitle("   ", uppercase: true));
        }
    }
}
