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
    }
}
