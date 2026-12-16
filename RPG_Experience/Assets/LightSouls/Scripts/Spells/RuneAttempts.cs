using System;
using UnityEngine;
using UnityEngine.Events;

namespace LightSouls.Spells
{
/// <summary>One streak per active rune task. Only submitted gestures count.</summary>
[Serializable]
public sealed class RuneAttempts
{
    public const int Limit = 3;

    [Tooltip("Optional non-looping smoke effect at the wand tip, with Play On Awake off.")]
    [SerializeField] private ParticleSystem wandSmoke;
    [Tooltip("Connect sound and haptics here. Fires on every mistake, including the third.")]
    [SerializeField] private UnityEvent onMistake = new UnityEvent();
    [Tooltip("Connect the quest scroll's reset action here. Fires once per three consecutive mistakes.")]
    [SerializeField] private UnityEvent onQuestReset = new UnityEvent();

    public UnityEvent OnMistake
    {
        get
        {
            if (onMistake == null)
                onMistake = new UnityEvent();
            return onMistake;
        }
    }

    public UnityEvent OnQuestReset
    {
        get
        {
            if (onQuestReset == null)
                onQuestReset = new UnityEvent();
            return onQuestReset;
        }
    }
    public int ConsecutiveMistakes { get; private set; }

    public void Clear() => ConsecutiveMistakes = 0;

    internal void Record(bool accepted)
    {
        if (accepted)
        {
            Clear();
            return;
        }

        bool restart = ++ConsecutiveMistakes >= Limit;
        if (restart) Clear();

        if (wandSmoke != null)
        {
            var main = wandSmoke.main;
            main.startColor = Color.gray;
            wandSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            wandSmoke.Play();
        }

        OnMistake.Invoke();
        if (restart) OnQuestReset.Invoke();
    }
}
}
