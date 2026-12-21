using System.Collections.Generic;

namespace LightSouls.UI
{
    /// <summary>Credits – One section of the credits (e.g. "Üçüncü Parti Varlıklar"): a heading and its entries.</summary>
    public sealed class CreditsSection
    {
        public CreditsSection(string heading, IReadOnlyList<CreditsEntry> entries)
        {
            Heading = heading ?? string.Empty;
            Entries = entries ?? System.Array.Empty<CreditsEntry>();
        }

        /// <summary>Empty for lines that come before the first heading.</summary>
        public string Heading { get; }

        public IReadOnlyList<CreditsEntry> Entries { get; }
    }
}
