using LightSouls.UI;
using NUnit.Framework;

namespace LightSouls.Tests
{
    /// <summary>Credits – The plain-text credits format and its rich-text layout.</summary>
    public class CreditsParserTests
    {
        const string k_Sample =
            "// a comment\n" +
            "# Ekip\r\n" +
            "TODO: ekip isimleri | Programlama\n" +
            "\n" +
            "#  Üçüncü Parti Varlıklar  \n" +
            "Decrepit Dungeon LITE |  Yazar  | | Lisans \n" +
            "Sadece bir satır\n";

        [Test]
        public void Parse_SplitsSectionsAtHeadings()
        {
            var sections = CreditsParser.Parse(k_Sample);

            Assert.AreEqual(2, sections.Count);
            Assert.AreEqual("Ekip", sections[0].Heading);
            Assert.AreEqual("Üçüncü Parti Varlıklar", sections[1].Heading);
            Assert.AreEqual(1, sections[0].Entries.Count);
            Assert.AreEqual(2, sections[1].Entries.Count);
        }

        [Test]
        public void Parse_ColumnsBecomeTrimmedDetails_EmptyOnesDropped()
        {
            var entry = CreditsParser.Parse(k_Sample)[1].Entries[0];

            Assert.AreEqual("Decrepit Dungeon LITE", entry.Title);
            CollectionAssert.AreEqual(new[] { "Yazar", "Lisans" }, entry.Details);
        }

        [Test]
        public void Parse_LineWithoutColumns_HasNoDetails()
        {
            var entry = CreditsParser.Parse(k_Sample)[1].Entries[1];

            Assert.AreEqual("Sadece bir satır", entry.Title);
            Assert.AreEqual(0, entry.Details.Count);
        }

        [Test]
        public void Parse_LinesBeforeTheFirstHeading_GoToAnUntitledSection()
        {
            var sections = CreditsParser.Parse("Oynadığın için teşekkürler!\n# Ekip\nAda");

            Assert.AreEqual(2, sections.Count);
            Assert.AreEqual(string.Empty, sections[0].Heading);
            Assert.AreEqual("Oynadığın için teşekkürler!", sections[0].Entries[0].Title);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("// yalnızca yorum\n\n")]
        public void Parse_NothingToShow_ReturnsNoSections(string text)
        {
            Assert.AreEqual(0, CreditsParser.Parse(text).Count);
        }

        [Test]
        public void Parse_HeadingWithoutEntries_IsKept()
        {
            var sections = CreditsParser.Parse("# Ses ve Müzik\n// TODO\n# Teşekkürler\nSen");

            Assert.AreEqual(2, sections.Count);
            Assert.AreEqual(0, sections[0].Entries.Count);
        }

        [Test]
        public void ToRichText_FormatsHeadingsTitlesAndDetails()
        {
            var text = CreditsFormatter.ToRichText(CreditsParser.Parse("# Ekip\nAda | Kod\nCan"));

            Assert.AreEqual(
                "<size=125%><color=" + CreditsFormatter.HeadingColor + ">Ekip</color></size>\n" +
                "Ada\n<size=72%><color=" + CreditsFormatter.DetailColor + ">Kod</color></size>\n" +
                "Can", text);
        }

        [Test]
        public void ToRichText_SeparatesSectionsWithABlankLine_JoinsDetails()
        {
            var text = CreditsFormatter.ToRichText(CreditsParser.Parse("# A\nx | y | z\n# B\nw"));

            StringAssert.Contains("y – z", text);
            StringAssert.Contains("</size>\n\n<size=125%>", text);
        }

        [Test]
        public void TheProjectCreditsFile_Parses()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextAsset>(LightSouls.EditorTools.WorldUiStyles.CreditsPath);
            Assert.IsNotNull(asset, "Credits.txt is missing.");

            var sections = CreditsParser.Parse(asset.text);

            Assert.That(sections.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(sections, Has.Some.Matches<CreditsSection>(s => s.Heading == "Ekip" && s.Entries.Count > 0));
        }
    }
}
