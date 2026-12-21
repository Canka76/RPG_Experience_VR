using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace LightSouls.Rendering
{
    /// <summary>
    /// Turns on fixed foveated rendering on standalone headsets (Android / Meta Quest). Needs the OpenXR "Foveated
    /// Rendering" feature enabled for Android; Unity ignores the runtime level otherwise. The level is a float 0–1
    /// (0 = off); the runtime maps it to its own discrete levels. Eye-tracked foveation is allowed where available.
    /// Does nothing in the editor or on PC, where the GPU budget does not need it.
    /// </summary>
    public sealed class XRFoveation : MonoBehaviour
    {
        /// <summary>Medium foveation: visible savings on the periphery without noticeable shimmer in the centre.</summary>
        public const float DefaultLevel = 0.5f;

        const int k_FramesBeforeApply = 3;   // Unity's docs: wait a few frames after XR starts before setting the level
        const int k_MaxAttempts = 120;

        static readonly List<XRDisplaySubsystem> s_Displays = new List<XRDisplaySubsystem>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.isEditor || Application.platform != RuntimePlatform.Android)
                return;
            var go = new GameObject(nameof(XRFoveation)) { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<XRFoveation>();
        }

        IEnumerator Start()
        {
            for (var i = 0; i < k_FramesBeforeApply; i++)
                yield return null;

            for (var attempt = 0; attempt < k_MaxAttempts; attempt++)
            {
                SubsystemManager.GetSubsystems(s_Displays);
                foreach (var display in s_Displays)
                {
                    if (!display.running)
                        continue;
                    display.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.GazeAllowed;
                    display.foveatedRenderingLevel = DefaultLevel;
                    Debug.Log($"[XRFoveation] Foveated rendering level {DefaultLevel} (caps: {SystemInfo.foveatedRenderingCaps}).");
                    Destroy(gameObject);
                    yield break;
                }
                yield return null;
            }

            Debug.LogWarning("[XRFoveation] No running XR display: foveated rendering not set.");
            Destroy(gameObject);
        }
    }
}
