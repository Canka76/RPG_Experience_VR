using System.Text.RegularExpressions;
using UnityEngine;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// K12.6 – Decides which console messages make a scene smoke test fail when it runs WITHOUT a headset.
    /// <para>
    /// Without an OpenXR runtime (no Link / Quest, no simulator runtime) the XR plug-in logs errors such as
    /// <c>XR_ERROR_RUNTIME_UNAVAILABLE</c>. Those say nothing about our scene, so the tests switch off LogAssert's
    /// "fail on any error" (<c>LogAssert.ignoreFailingMessages</c>) and judge the captured messages here instead:
    /// </para>
    /// <list type="bullet">
    /// <item><b>Exceptions</b> always fail (NullReference/MissingReference in Awake/Start = broken scene). A missing
    /// headset makes OpenXR log errors, not throw.</item>
    /// <item><b>Errors / asserts</b> fail unless they are XR runtime noise (<see cref="k_XrRuntimeNoisePattern"/>).
    /// Errors raised from LightSouls code always fail, even if they mention XR.</item>
    /// <item><b>Warnings</b> fail when they come from LightSouls code (e.g. <c>[ComfortLocomotion] No SnapTurnProvider</c>,
    /// <c>[PlayerStats] Multiple players</c>) or report a missing script.</item>
    /// </list>
    /// If another headset-only error shows up on a machine, extend <see cref="k_XrRuntimeNoisePattern"/> – do not
    /// loosen the other rules.
    /// </summary>
    public static class HeadsetlessLogPolicy
    {
        /// <summary>Messages of the XR plug-in / OpenXR loader when no runtime or device is available.</summary>
        public const string k_XrRuntimeNoisePattern =
            @"XR_ERROR_|OpenXR|\[XR\]|xrCreateInstance|xrGetSystem|XR Management|XRGeneralSettings|Oculus|No XR device|XR runtime";

        // Stack trace lines start with the declaring type, e.g. "LightSouls.Locomotion.ComfortLocomotion:Start () (at ...)".
        // The test assembly itself (LightSouls.Tests) is excluded.
        const string k_LightSoulsFramePattern = @"(^|\n)LightSouls\.(?!Tests\.)";

        const string k_MissingScriptPattern = @"referenced script .* is missing";

        static readonly Regex s_XrRuntimeNoise = new Regex(k_XrRuntimeNoisePattern, RegexOptions.IgnoreCase);
        static readonly Regex s_LightSoulsFrame = new Regex(k_LightSoulsFramePattern);
        static readonly Regex s_MissingScript = new Regex(k_MissingScriptPattern, RegexOptions.IgnoreCase);

        /// <summary>True when <paramref name="log"/> should fail a headset-less scene smoke test.</summary>
        public static bool IsUnexpected(CapturedLog log)
        {
            switch (log.Type)
            {
                case LogType.Exception:
                    return true;

                case LogType.Error:
                case LogType.Assert:
                    return IsFromLightSouls(log) || !s_XrRuntimeNoise.IsMatch(log.Message);

                case LogType.Warning:
                    return IsFromLightSouls(log) || s_MissingScript.IsMatch(log.Message);

                default:
                    return false;
            }
        }

        static bool IsFromLightSouls(CapturedLog log) => s_LightSoulsFrame.IsMatch(log.StackTrace);
    }
}
