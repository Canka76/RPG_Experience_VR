using System;
using System.Collections.Generic;
using System.Text;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – Decides when the new scene is ready to be shown: asks every <see cref="ILoadReadinessCheck"/> each frame
    /// (all at once, not one after another) and applies the <see cref="LoadTimingPolicy"/>. Remembers which check came true
    /// last, for the one log line per transition. Plain C#: the frame loop and clock are passed in, so it is unit-testable.
    /// </summary>
    public sealed class LoadReadinessGate
    {
        readonly ILoadReadinessCheck[] m_Checks;
        readonly bool[] m_Holding;
        readonly float[] m_HeldSince;
        readonly LoadTimingPolicy m_Policy;
        float m_Waiting;

        public LoadReadinessGate(IEnumerable<ILoadReadinessCheck> checks, LoadTimingPolicy policy)
        {
            var list = new List<ILoadReadinessCheck>();
            if (checks != null)
                foreach (var check in checks)
                    if (check != null)
                        list.Add(check);
            m_Checks = list.ToArray();
            m_Holding = new bool[m_Checks.Length];
            m_HeldSince = new float[m_Checks.Length];
            m_Policy = policy;
        }

        public IReadOnlyList<ILoadReadinessCheck> Checks => m_Checks;

        /// <summary>Seconds since <see cref="Begin"/>.</summary>
        public float WaitingSeconds => m_Waiting;

        /// <summary>True when every check held on the last <see cref="Tick"/>.</summary>
        public bool AllReady { get; private set; }

        /// <summary>
        /// <see cref="WaitingSeconds"/> when every check last started holding together (-1 while not all hold). Smaller than
        /// <see cref="WaitingSeconds"/> at the reveal when the minimum visible time was what the player waited for.
        /// </summary>
        public float AllReadySince { get; private set; } = -1f;

        /// <summary>The decision of the last <see cref="Tick"/>.</summary>
        public RevealDecision Decision { get; private set; }

        /// <summary>Average progress of the checks, 0–1 (1 with no checks).</summary>
        public float Progress
        {
            get
            {
                if (m_Checks.Length == 0)
                    return 1f;
                var sum = 0f;
                foreach (var check in m_Checks)
                    sum += Math.Max(0f, Math.Min(1f, check.Progress));
                return sum / m_Checks.Length;
            }
        }

        /// <summary>The check that came true last (the one the player waited for), or null with no checks.</summary>
        public ILoadReadinessCheck LastToHold
        {
            get
            {
                ILoadReadinessCheck last = null;
                var lastTime = float.MinValue;
                for (var i = 0; i < m_Checks.Length; i++)
                {
                    if (!m_Holding[i] || m_HeldSince[i] < lastTime)
                        continue;
                    last = m_Checks[i];
                    lastTime = m_HeldSince[i];
                }
                return last;
            }
        }

        /// <summary>Starts the readiness phase.</summary>
        public void Begin()
        {
            m_Waiting = 0f;
            AllReady = false;
            AllReadySince = -1f;
            Decision = RevealDecision.Wait;
            for (var i = 0; i < m_Checks.Length; i++)
            {
                m_Checks[i].Begin();
                m_Holding[i] = false;
                m_HeldSince[i] = 0f;
            }
        }

        /// <summary>One frame of the readiness phase. <paramref name="visibleSeconds"/> = time since the panel appeared.</summary>
        public RevealDecision Tick(float unscaledDeltaTime, float visibleSeconds)
        {
            m_Waiting += Math.Max(0f, unscaledDeltaTime);
            var all = true;
            for (var i = 0; i < m_Checks.Length; i++)
            {
                var holds = m_Checks[i].Evaluate(unscaledDeltaTime);
                if (holds && !m_Holding[i])
                    m_HeldSince[i] = m_Waiting;
                m_Holding[i] = holds;
                all &= holds;
            }

            if (all && !AllReady)
                AllReadySince = m_Waiting;
            else if (!all)
                AllReadySince = -1f;
            AllReady = all;
            Decision = m_Policy.Decide(all, visibleSeconds, m_Waiting);
            return Decision;
        }

        /// <summary>The checks that did not hold on the last tick, with what they were waiting for.</summary>
        public string DescribeUnmet()
        {
            var text = new StringBuilder();
            for (var i = 0; i < m_Checks.Length; i++)
            {
                if (m_Holding[i])
                    continue;
                if (text.Length > 0)
                    text.Append("; ");
                text.Append(m_Checks[i].Name).Append(" (").Append(m_Checks[i].Status).Append(')');
            }
            return text.Length > 0 ? text.ToString() : "none";
        }
    }
}
