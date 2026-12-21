using System.Collections.Generic;

namespace LightSouls.UI
{
    /// <summary>Credits – One credited item: its name (a person, a tool, an asset pack) and optional details (author, license).</summary>
    public sealed class CreditsEntry
    {
        public CreditsEntry(string title, IReadOnlyList<string> details)
        {
            Title = title ?? string.Empty;
            Details = details ?? System.Array.Empty<string>();
        }

        public string Title { get; }

        /// <summary>The columns after the title, in order (e.g. author, license). May be empty.</summary>
        public IReadOnlyList<string> Details { get; }
    }
}
