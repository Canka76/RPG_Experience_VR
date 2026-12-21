using System;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – Compiles shader variants behind the loading screen so their first use in the scene does not hitch.
    /// Warms an optional <see cref="ShaderVariantCollection"/> and/or a Unity 6 <see cref="GraphicsStateCollection"/>
    /// (assigned in <see cref="LoadingScreenSettings"/>) a few variants per frame. A collection recorded for another
    /// graphics API is skipped. Used only when at least one collection is assigned; otherwise
    /// <see cref="HiddenWorldFramesCheck"/> lets the camera draw the hidden world for a few frames instead.
    /// </summary>
    public sealed class ShaderWarmupCheck : ILoadReadinessCheck
    {
        readonly ShaderVariantCollection m_Variants;
        readonly GraphicsStateCollection m_States;
        readonly int m_PerFrame;
        JobHandle m_StatesJob;
        bool m_VariantsDone;
        bool m_StatesDone;

        public ShaderWarmupCheck(ShaderVariantCollection variants, GraphicsStateCollection states, int variantsPerFrame)
        {
            m_Variants = variants;
            m_States = states;
            m_PerFrame = Math.Max(1, variantsPerFrame);
        }

        /// <summary>True when there is something to warm up.</summary>
        public static bool HasWork(ShaderVariantCollection variants, GraphicsStateCollection states) =>
            variants != null || states != null;

        public string Name => "shader warm-up";

        public float Progress => (Part(m_VariantsDone, m_Variants != null ? m_Variants.warmedUpVariantCount : 0, m_Variants != null ? m_Variants.variantCount : 0)
            + Part(m_StatesDone, m_States != null ? m_States.completedWarmupCount : 0, m_States != null ? m_States.totalGraphicsStateCount : 0)) * 0.5f;

        public string Status => $"variants {(m_VariantsDone ? "done" : "warming")}, graphics states {(m_StatesDone ? "done" : "warming")}";

        public void Begin()
        {
            m_VariantsDone = m_Variants == null || m_Variants.isWarmedUp;
            m_StatesDone = m_States == null || m_States.isWarmedUp || m_States.graphicsDeviceType != SystemInfo.graphicsDeviceType;
            m_StatesJob = default;
        }

        public bool Evaluate(float unscaledDeltaTime)
        {
            if (!m_VariantsDone)
                m_VariantsDone = m_Variants.WarmUpProgressively(m_PerFrame);

            if (!m_StatesDone)
            {
                if (m_StatesJob.IsCompleted)
                {
                    m_StatesJob.Complete();
                    m_StatesDone = m_States.isWarmedUp || m_States.completedWarmupCount >= m_States.totalGraphicsStateCount;
                    if (!m_StatesDone)
                        m_StatesJob = m_States.WarmUpProgressively(m_PerFrame, default);
                }
            }

            return m_VariantsDone && m_StatesDone;
        }

        static float Part(bool done, int completed, int total) =>
            done ? 1f : total > 0 ? Mathf.Clamp01(completed / (float)total) : 0f;
    }
}
