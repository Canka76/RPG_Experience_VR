using System;
using System.Collections.Generic;

namespace LightSouls.UI
{
    /// <summary>
    /// Credits – Reads the plain-text credits file (Assets/LightSouls/Data/Credits/Credits.txt), so anyone can edit it:
    /// <list type="bullet">
    /// <item><c># Heading</c> starts a section.</item>
    /// <item><c>Title | detail | detail</c> is an entry; the columns after the title are its details (author, license...).</item>
    /// <item>A line without <c>|</c> is an entry with no details. Blank lines and <c>//</c> comments are skipped.</item>
    /// </list>
    /// Pure C#: unit-tested without a scene.
    /// </summary>
    public static class CreditsParser
    {
        const string k_HeadingPrefix = "#";
        const string k_CommentPrefix = "//";
        const char k_ColumnSeparator = '|';

        public static IReadOnlyList<CreditsSection> Parse(string text)
        {
            var sections = new List<CreditsSection>();
            if (string.IsNullOrEmpty(text))
                return sections;

            string heading = null;
            var entries = new List<CreditsEntry>();

            void Flush()
            {
                if (heading != null || entries.Count > 0)
                    sections.Add(new CreditsSection(heading ?? string.Empty, entries.ToArray()));
                entries.Clear();
            }

            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(k_CommentPrefix, StringComparison.Ordinal))
                    continue;

                if (line.StartsWith(k_HeadingPrefix, StringComparison.Ordinal))
                {
                    Flush();
                    heading = line.TrimStart('#').Trim();
                    continue;
                }

                entries.Add(ParseEntry(line));
            }

            Flush();
            return sections;
        }

        static CreditsEntry ParseEntry(string line)
        {
            var columns = line.Split(k_ColumnSeparator);
            var details = new List<string>(columns.Length - 1);
            for (var i = 1; i < columns.Length; ++i)
            {
                var detail = columns[i].Trim();
                if (detail.Length > 0)
                    details.Add(detail);
            }
            return new CreditsEntry(columns[0].Trim(), details.ToArray());
        }
    }
}
