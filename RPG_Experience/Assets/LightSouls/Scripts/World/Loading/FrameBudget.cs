using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – The frame time the headset is running at: the refresh rate a running <see cref="XRDisplaySubsystem"/>
    /// reports (72/90/120 Hz on Quest), else a fallback (Editor, XR Device Simulator).
    /// </summary>
    public static class FrameBudget
    {
        static readonly List<XRDisplaySubsystem> s_Displays = new List<XRDisplaySubsystem>();

        /// <summary>True when an XR display is rendering (a real headset or Link).</summary>
        public static bool TryGetRefreshRate(out float hertz)
        {
            hertz = 0f;
            s_Displays.Clear();
            SubsystemManager.GetSubsystems(s_Displays);
            foreach (var display in s_Displays)
            {
                if (display == null || !display.running)
                    continue;
                if (display.TryGetDisplayRefreshRate(out var rate) && rate > 1f)
                {
                    hertz = rate;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Seconds per frame of the running XR display, or 1/<paramref name="fallbackHertz"/>.</summary>
        public static float TargetFrameSeconds(float fallbackHertz, out bool onHeadset)
        {
            onHeadset = TryGetRefreshRate(out var hertz);
            return 1f / (onHeadset ? hertz : Mathf.Max(1f, fallbackHertz));
        }
    }
}
