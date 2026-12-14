using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LightSouls.Quest
{
    /// <summary>
    /// K1.5 – Builds the TextMeshPro rich-text body and formats the title of a quest scroll.
    /// Plain C# so the layout and Turkish casing rules can be unit-tested without a scene.
    /// </summary>
    public static class QuestTextFormatter
    {
        const string k_Bullet = "• ";

        static readonly CultureInfo s_TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>
        /// Trims <paramref name="title"/> (returning empty for null/whitespace) and uppercases it using Turkish rules
        /// (<c>tr-TR</c>: <c>i</c> → <c>İ</c>, <c>ı</c> → <c>I</c>) when <paramref name="uppercase"/> is true.
        /// </summary>
        public static string FormatTitle(string title, bool uppercase)
        {
            if (string.IsNullOrWhiteSpace(title))
                return string.Empty;

            var trimmed = title.Trim();
            return uppercase ? trimmed.ToUpper(s_TurkishCulture) : trimmed;
        }

        /// <summary>
        /// Returns the description, a blank line, the bold <paramref name="objectivesHeader"/> and one bullet per
        /// non-empty objective. Missing parts are skipped, so an empty quest returns an empty string.
        /// </summary>
        public static string BuildBody(string description, IReadOnlyList<string> objectives, string objectivesHeader)
        {
            var builder = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(description))
                builder.Append(description.Trim());

            if (objectives == null || !HasAnyObjective(objectives))
                return builder.ToString();

            if (builder.Length > 0)
                builder.Append("\n\n");

            if (!string.IsNullOrWhiteSpace(objectivesHeader))
                builder.Append("<b>").Append(objectivesHeader.Trim()).Append("</b>\n");

            var first = true;
            foreach (var objective in objectives)
            {
                if (string.IsNullOrWhiteSpace(objective))
                    continue;

                if (!first)
                    builder.Append('\n');

                builder.Append(k_Bullet).Append(objective.Trim());
                first = false;
            }

            return builder.ToString();
        }

        static bool HasAnyObjective(IReadOnlyList<string> objectives)
        {
            foreach (var objective in objectives)
            {
                if (!string.IsNullOrWhiteSpace(objective))
                    return true;
            }

            return false;
        }
    }
}
