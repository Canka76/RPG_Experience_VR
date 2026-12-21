using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – The loading screen of one scene change, driven by <see cref="SceneTransitioner"/>:
    /// <list type="number">
    /// <item><see cref="Show"/> after the fade-out: the eye camera draws only the panel on black, the panel fades in.</item>
    /// <item><see cref="ReportLoadProgress"/> while the scene loads (bar 0–90 %).</item>
    /// <item><see cref="Attach"/> when the new scene is loaded: its camera is covered the same way and the panel follows it
    /// (the panel lives under the transition's DontDestroyOnLoad object, so it survives the swap).</item>
    /// <item><see cref="WaitUntilReady"/>: the camera now draws the real world behind the opaque fader (shaders compile,
    /// textures stream where nobody sees it) until the <see cref="LoadReadinessGate"/> says ready (bar 90–100 %).</item>
    /// <item><see cref="Hide"/>: the panel fades out and the camera gets its own settings back; the caller fades in.</item>
    /// </list>
    /// Logs one line per transition: destination, total time and the condition that was met last.
    /// </summary>
    public sealed class LoadingScreen
    {
        const float k_LoadShare = 0.9f;          // AsyncOperation.progress stops at 0.9 until activation
        const int k_FadeSphereLayer = 0;         // ScreenFader's sphere is a primitive on the Default layer

        readonly LoadingScreenSettings m_Settings;
        readonly string m_SceneName;
        readonly Transform m_Host;
        ILoadingView m_View;
        string m_FallbackReason;
        Camera m_Camera;
        BlackoutView.CameraState m_CameraState;
        bool m_HasCameraState;
        float m_ShownAt;
        float m_ActivatedAt;
        float m_PreviousTimeScale = 1f;
        bool m_Paused;

        public LoadingScreen(Transform host, string sceneName, LoadingScreenSettings settings = null)
        {
            m_Host = host;
            m_SceneName = sceneName ?? string.Empty;
            m_Settings = settings != null ? settings : LoadingScreenSettings.Load();
        }

        /// <summary>The panel, once shown.</summary>
        public ILoadingView View => m_View;

        float Now => Time.realtimeSinceStartup;

        float VisibleSeconds => Now - m_ShownAt;

        /// <summary>Covers <paramref name="camera"/> (already faded to black) and fades the panel in in front of it.</summary>
        public void Show(Camera camera)
        {
            m_View = LoadingViewFactory.Create(m_Host, m_Settings, out m_FallbackReason);
            Cover(camera);
            m_View.Show(camera != null ? camera.transform : null, m_Settings.FindHint(m_SceneName), m_Settings.PanelFadeSeconds);
            m_View.SetProgress(0f);
            m_ShownAt = Now;
        }

        /// <summary><paramref name="asyncProgress"/> = <see cref="AsyncOperation.progress"/> (0–0.9 while loading).</summary>
        public void ReportLoadProgress(float asyncProgress) =>
            m_View?.SetProgress(Mathf.Clamp01(asyncProgress / k_LoadShare) * k_LoadShare);

        /// <summary>The new scene is loaded: cover its camera, move the panel onto it and hold game time.</summary>
        public void Attach(Camera camera)
        {
            m_ActivatedAt = Now;
            m_View?.SetProgress(k_LoadShare);
            Cover(camera);
            m_View?.Attach(camera != null ? camera.transform : null);
            if (m_Settings.PauseWhileHidden && !m_Paused)
            {
                m_PreviousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                m_Paused = true;
            }
        }

        /// <summary>Lets the camera draw the hidden world and waits until the scene is ready (or the timeout).</summary>
        public IEnumerator WaitUntilReady()
        {
            if (m_ActivatedAt <= 0f)
                m_ActivatedAt = Now;
            DrawHiddenWorld();

            var gate = CreateGate(m_Settings);
            gate.Begin();
            var minVisible = Mathf.Max(0.01f, m_Settings.MinVisibleSeconds);
            while (true)
            {
                yield return null;
                var decision = gate.Tick(Time.unscaledDeltaTime, VisibleSeconds);
                var readiness = Mathf.Min(gate.Progress, VisibleSeconds / minVisible);
                m_View?.SetProgress(k_LoadShare + (1f - k_LoadShare) * Mathf.Clamp01(readiness));
                if (decision != RevealDecision.Wait)
                {
                    Report(gate, decision);
                    yield break;
                }
            }
        }

        /// <summary>Fades the panel out, then gives the camera its own settings back and resumes game time.</summary>
        public IEnumerator Hide()
        {
            if (m_View != null)
            {
                m_View.SetProgress(1f);
                yield return m_View.Hide(m_Settings.PanelFadeSeconds);
            }
            Close();
        }

        /// <summary>Removes the panel and undoes everything at once (the transition ended or was destroyed).</summary>
        public void Close()
        {
            if (m_HasCameraState && m_Camera != null)
                m_CameraState.Restore(m_Camera);
            m_HasCameraState = false;
            if (m_Paused)
            {
                Time.timeScale = m_PreviousTimeScale;
                m_Paused = false;
            }
            m_View?.Dispose();
            m_View = null;
        }

        /// <summary>The checks the scene must pass: textures, shaders, frame time (see <see cref="ILoadReadinessCheck"/>).</summary>
        public static LoadReadinessGate CreateGate(LoadingScreenSettings settings)
        {
            var target = FrameBudget.TargetFrameSeconds(settings.FallbackRefreshRate, out var onHeadset);
            var checks = new List<ILoadReadinessCheck> { new TextureStreamingCheck() };
            if (ShaderWarmupCheck.HasWork(settings.ShaderVariants, settings.GraphicsStates))
                checks.Add(new ShaderWarmupCheck(settings.ShaderVariants, settings.GraphicsStates, settings.WarmupPerFrame));
            else
                checks.Add(new HiddenWorldFramesCheck(settings.HiddenWarmupFrames));
            checks.Add(new FrameStabilityCheck(settings.StableFrames, target, settings.FrameTimeMultiplier, adaptive: !onHeadset));
            return new LoadReadinessGate(checks, new LoadTimingPolicy(settings.MinVisibleSeconds, settings.TimeoutSeconds));
        }

        void Cover(Camera camera)
        {
            if (camera == null || m_View == null)
                return;
            if (camera != m_Camera)
            {
                m_Camera = camera;
                m_CameraState = BlackoutView.ShowOnly(camera, m_View.CameraLayerMask);
                m_HasCameraState = true;
                return;
            }
            BlackoutView.ShowOnly(camera, m_View.CameraLayerMask);
        }

        // The real world is drawn, but under the fade sphere at full cover; the world-space panel draws on top of both.
        void DrawHiddenWorld()
        {
            if (!m_HasCameraState || m_Camera == null)
                return;
            m_CameraState.Restore(m_Camera);
            m_Camera.cullingMask = m_CameraState.CullingMask | (1 << k_FadeSphereLayer) | (m_View != null ? m_View.CameraLayerMask : 0);
        }

        void Report(LoadReadinessGate gate, RevealDecision decision)
        {
            var total = VisibleSeconds;
            var load = m_ActivatedAt - m_ShownAt;
            var view = m_View != null ? m_View.Kind : "none";
            if (m_FallbackReason != null && m_View != null)
                view += $" ({m_FallbackReason})";
            if (decision == RevealDecision.RevealTimedOut)
            {
                Debug.LogWarning($"[Loading] '{m_SceneName}' revealed after the {m_Settings.TimeoutSeconds:0} s timeout " +
                    $"({total:0.00} s total, load {load:0.00} s); not ready: {gate.DescribeUnmet()}; view: {view}");
                return;
            }
            var last = gate.LastToHold;
            var lastText = last != null ? $"{last.Name} ({last.Status})" : "none";
            if (gate.AllReadySince >= 0f && gate.WaitingSeconds - gate.AllReadySince > 0.05f)
                lastText = $"minimum visible time {m_Settings.MinVisibleSeconds:0.0} s (checks done after {gate.AllReadySince:0.00} s, last {lastText})";
            Debug.Log($"[Loading] '{m_SceneName}' ready in {total:0.00} s (load {load:0.00} s, readiness {gate.WaitingSeconds:0.00} s); " +
                $"last: {lastText}; view: {view}");
        }
    }
}
