using System.Collections.Generic;
using System.Text;

namespace LightSouls.UI
{
    /// <summary>
    /// Credits – Lays parsed credits out as one TextMeshPro rich-text block: gold headings, entry titles in full size and
    /// their details smaller and dimmer underneath, a blank line between sections. Pure C#: unit-tested.
    /// </summary>
    public static class CreditsFormatter
    {
        public const string HeadingColor = "#FFD98A";
        public const string DetailColor = "#C9C2B8";
        const string k_DetailSeparator = " – ";

        public static string ToRichText(IReadOnlyList<CreditsSection> sections)
        {
            var text = new StringBuilder();
            if (sections == null)
                return string.Empty;

            foreach (var section in sections)
            {
                if (text.Length > 0)
                    text.Append("\n\n");
                if (section.Heading.Length > 0)
                    text.Append("<size=125%><color=").Append(HeadingColor).Append('>').Append(section.Heading).Append("</color></size>\n");

                for (var i = 0; i < section.Entries.Count; ++i)
                {
                    var entry = section.Entries[i];
                    if (i > 0)
                        text.Append('\n');
                    text.Append(entry.Title);
                    if (entry.Details.Count > 0)
                        text.Append("\n<size=72%><color=").Append(DetailColor).Append('>')
                            .Append(string.Join(k_DetailSeparator, entry.Details)).Append("</color></size>");
                }
            }

            return text.ToString();
        }
    }
}
