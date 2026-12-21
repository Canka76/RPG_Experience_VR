using System.Collections;
using TMPro;
using UnityEngine;

namespace LightSouls.World
{
    /// <summary>
    /// Text in the dark, between a fade-out and a scene change (the rescue line, the ending's closing words and credits).
    /// <see cref="ScreenFader"/> covers everything, text included, so once the view is black the camera is switched to
    /// draw only the built-in UI layer on a black background: the scene stays hidden and only what is put on that layer
    /// shows. Nothing is switched back: the next scene load brings a new camera.
    /// </summary>
    public static class BlackoutView
    {
        const string k_UiLayerName = "UI";
        const int k_FallbackUiLayer = 5;   // Unity's built-in UI layer

        /// <summary>The layer the camera keeps drawing in the dark.</summary>
        public static int Layer
        {
            get
            {
                var layer = LayerMask.NameToLayer(k_UiLayerName);
                return layer >= 0 ? layer : k_FallbackUiLayer;
            }
        }

        /// <summary>Fades <paramref name="camera"/> to black, then leaves it drawing only <see cref="Layer"/> on black.</summary>
        public static IEnumerator HideWorld(Camera camera, FadeSettings fade)
        {
            if (camera == null)
                yield break;

            var fader = ScreenFader.GetOrCreate(camera, fade?.FadeMaterial);
            if (fader != null)
            {
                fader.Color = Color.black;
                yield return fader.FadeOut(fade != null ? fade.FadeOutDuration : 0.5f);
            }

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 1 << Layer;
        }

        /// <summary>
        /// How a camera clears and what it draws, so a blackout can be undone on a camera that stays (the loading screen
        /// covers the new scene's camera and gives it back once the scene is ready).
        /// </summary>
        public readonly struct CameraState
        {
            readonly CameraClearFlags m_ClearFlags;
            readonly Color m_Background;

            /// <summary>The layers the camera drew before the blackout.</summary>
            public int CullingMask { get; }

            public CameraState(Camera camera)
            {
                m_ClearFlags = camera.clearFlags;
                m_Background = camera.backgroundColor;
                CullingMask = camera.cullingMask;
            }

            /// <summary>Gives <paramref name="camera"/> back the settings captured from it.</summary>
            public void Restore(Camera camera)
            {
                if (camera == null)
                    return;
                camera.clearFlags = m_ClearFlags;
                camera.backgroundColor = m_Background;
                camera.cullingMask = CullingMask;
            }
        }

        /// <summary>
        /// Instantly leaves <paramref name="camera"/> drawing only <paramref name="cullingMask"/> on black (no fade) and
        /// returns what it drew before. The caller fades the view out first.
        /// </summary>
        public static CameraState ShowOnly(Camera camera, int cullingMask)
        {
            var state = new CameraState(camera);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = cullingMask;
            return state;
        }

        /// <summary>Puts <paramref name="target"/> (and its children) on the layer that stays visible in the dark.</summary>
        public static void MoveToLayer(GameObject target) => MoveToLayer(target, Layer);

        /// <summary>Puts <paramref name="target"/> (and its children) on <paramref name="layer"/>.</summary>
        public static void MoveToLayer(GameObject target, int layer)
        {
            if (target == null)
                return;
            foreach (var t in target.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        /// <summary>Places <paramref name="target"/> level in front of <paramref name="head"/>, facing it, at eye height.</summary>
        public static void PlaceInView(Transform target, Transform head, float distance)
        {
            if (target == null || head == null)
                return;
            var forward = head.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward = forward.sqrMagnitude < 0.001f ? Vector3.forward : forward.normalized;
            // TextMeshPro's readable side faces -Z: look along the view direction.
            target.SetPositionAndRotation(head.position + forward * distance, Quaternion.LookRotation(forward));
        }

        /// <summary>Shows <paramref name="message"/> on <paramref name="text"/> in the dark: fades it in, holds, fades it out.</summary>
        public static IEnumerator ShowCaption(TMP_Text text, string message, float fadeIn, float hold, float fadeOut)
        {
            if (text == null)
                yield break;
            MoveToLayer(text.gameObject);
            text.text = message;
            text.alpha = 0f;
            text.gameObject.SetActive(true);
            yield return FadeText(text, 1f, fadeIn);
            yield return new WaitForSecondsRealtime(hold);
            yield return FadeText(text, 0f, fadeOut);
            text.gameObject.SetActive(false);
        }

        /// <summary>Fades the alpha of <paramref name="text"/> to <paramref name="target"/> over <paramref name="seconds"/> (unscaled time).</summary>
        public static IEnumerator FadeText(TMP_Text text, float target, float seconds)
        {
            var start = text.alpha;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                text.alpha = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }
            text.alpha = target;
        }

        /// <summary>Fades a <see cref="CanvasGroup"/> to <paramref name="target"/> over <paramref name="seconds"/> (unscaled time).</summary>
        public static IEnumerator FadeGroup(CanvasGroup group, float target, float seconds)
        {
            var start = group.alpha;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }
            group.alpha = target;
        }
    }
}
