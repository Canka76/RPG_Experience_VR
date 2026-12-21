using System.Collections;
using LightSouls.World;
using TMPro;
using UnityEngine;

namespace LightSouls.Quest
{
    /// <summary>
    /// "Usta seni kurtardı": what happens when the player falls in the Dark Forest or the old mine. The view fades to black,
    /// one short line says Bilge Usta pulled them out, and they wake in his courtyard with full health and mana.
    /// The quest stays active and unfinished: the gates stay open, the gear and rewards are kept, and going back in starts the
    /// arena or the mine fresh (its progress script restarts it on load). Usta speaks a rescue line the next time the player
    /// talks to him (<see cref="TryTakeUnheardRescue"/>). One place for both levels, so they cannot drift apart.
    /// </summary>
    public static class PlayerRescue
    {
        /// <summary>Where the rescued player wakes up: Usta's courtyard, at its arrival spot in front of him.</summary>
        public const string RescueScene = "Hub";
        public const string RescueSpawnPoint = "hub-entry";

        const float k_CaptionDistance = 2.2f;
        const float k_CaptionFadeSeconds = 0.8f;
        const float k_CaptionHoldSeconds = 2.8f;

        static RescueSite s_Unheard;

        /// <summary>The rescue Usta has not talked about yet (<see cref="RescueSite.None"/> when there is none).</summary>
        public static RescueSite UnheardRescue => s_Unheard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Unheard = RescueSite.None;

        /// <summary>Forgets any rescue (a new run from the main menu).</summary>
        public static void ResetRun() => ResetStatics();

        /// <summary>Drops an unheard rescue that no longer matters (the level was cleared on the next try).</summary>
        public static void Forget() => s_Unheard = RescueSite.None;

        /// <summary>Remembers that the player was rescued from <paramref name="site"/>, for Usta's next words.</summary>
        public static void Record(RescueSite site) => s_Unheard = site;

        /// <summary>True (once) when there is a rescue Usta has not spoken about; it then counts as heard.</summary>
        public static bool TryTakeUnheardRescue(out RescueSite site)
        {
            site = s_Unheard;
            s_Unheard = RescueSite.None;
            return site != RescueSite.None;
        }

        /// <summary><paramref name="rescueLines"/> followed by <paramref name="lines"/> (either may be null or empty).</summary>
        public static string[] WithRescueLines(string[] rescueLines, string[] lines)
        {
            lines ??= System.Array.Empty<string>();
            if (rescueLines == null || rescueLines.Length == 0)
                return lines;
            var all = new string[rescueLines.Length + lines.Length];
            rescueLines.CopyTo(all, 0);
            lines.CopyTo(all, rescueLines.Length);
            return all;
        }

        /// <summary>The rescue text for each place, in the courtyard's caption and Usta's voice.</summary>
        public static string CaptionFor(RescueSite site) => site == RescueSite.Mine
            ? "Gölge seni yuttu...\n<size=70%>Ama Bilge Usta seni madenin ağzından son anda çekip aldı.</size>"
            : "Kurtlar seni yere serdi...\n<size=70%>Ama Bilge Usta seni ormanın kıyısından son anda kurtardı.</size>";

        /// <summary>
        /// Starts the rescue: fade out, the caption on <paramref name="caption"/> in the dark, then the courtyard with full
        /// stats. Runs on <paramref name="host"/> until the scene change takes over. <paramref name="delaySeconds"/> is a pause
        /// after the fall before the view fades. <paramref name="fallbackSpawnPoint"/> is used only when the courtyard is not
        /// in the build and the level restarts itself. False when it could not start.
        /// </summary>
        public static bool Begin(MonoBehaviour host, RescueSite site, TMP_Text caption, FadeSettings fade,
            float delaySeconds = 0f, string fallbackSpawnPoint = "")
        {
            if (host == null || !host.isActiveAndEnabled)
                return false;
            host.StartCoroutine(Run(host, site, caption, fade ?? new FadeSettings(), delaySeconds, fallbackSpawnPoint ?? string.Empty));
            return true;
        }

        static IEnumerator Run(MonoBehaviour host, RescueSite site, TMP_Text caption, FadeSettings fade, float delaySeconds,
            string fallbackSpawnPoint)
        {
            while (SceneTransitioner.IsRunning)
                yield return null;
            if (delaySeconds > 0f)
                yield return new WaitForSecondsRealtime(delaySeconds);

            var head = Camera.main;
            if (head != null)
            {
                yield return BlackoutView.HideWorld(head, fade);
                if (caption != null)
                {
                    BlackoutView.PlaceInView(caption.transform, head.transform, k_CaptionDistance);
                    yield return BlackoutView.ShowCaption(caption, CaptionFor(site), k_CaptionFadeSeconds, k_CaptionHoldSeconds, k_CaptionFadeSeconds);
                }
            }

            Record(site);
            // A restart refills health and mana; the quest stages and the carried gear are static and stay as they are.
            if (SceneTransitioner.TryRestart(RescueScene, RescueSpawnPoint, fade, host))
                yield break;

            // No courtyard in the build (a test scene): fall back to restarting the level itself.
            Debug.LogWarning($"[Rescue] '{RescueScene}' cannot be loaded: restarting '{host.gameObject.scene.name}' instead.", host);
            if (!SceneTransitioner.TryRestart(host.gameObject.scene.name, fallbackSpawnPoint, fade, host) && caption != null)
                caption.text = "Yeniden başlatılamadı\nOyunu yeniden aç";
        }
    }
}
