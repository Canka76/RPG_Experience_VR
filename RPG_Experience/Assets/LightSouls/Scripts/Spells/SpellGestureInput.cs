using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Spells
{

/// <summary>
/// Collects wand-tip positions only while the assigned cast trigger is held.
/// Connect the gesture recognizer to GestureCompleted and the spell visuals to
/// GesturePointSampled. The action and point transform are assigned in the Inspector.
/// </summary>
public sealed class SpellGestureInput : MonoBehaviour
{
    [Tooltip("Assign the right-controller cast/trigger action from the XR input actions asset.")]
    [SerializeField] private InputActionReference castGestureAction;
    [Tooltip("Assign the Transform at the tip of the wand; its world position is sampled while the trigger is held.")]
    [SerializeField] private Transform samplePoint;
    [SerializeField] private XRGrabInteractable requiredGrab;
    [Tooltip("Seconds between wand-tip samples while the trigger is held.")]
    [SerializeField, Min(0.005f)] private float sampleInterval = 0.02f;
    [Tooltip("Minimum world-space movement required before another point is stored.")]
    [SerializeField, Min(0f)] private float minimumSampleDistance = 0.01f;
    [Tooltip("Maximum points kept for one gesture; prevents unbounded list growth while holding the trigger.")]
    [SerializeField, Min(8)] private int maximumSampleCount = 2048;

    private readonly List<Vector3> points = new List<Vector3>(256);
    private bool recording;
    private bool enabledActionHere;
    private float nextSampleTime;

    public bool IsConfigured => castGestureAction != null && castGestureAction.action != null && samplePoint != null;

    private void Awake()
    {
        maximumSampleCount = Mathf.Max(8, maximumSampleCount);
    }

    /// <summary>Receives the sampled world positions when the trigger is released.</summary>
    public event Action<Vector3[]> GestureCompleted;

    /// <summary>Receives each accepted sample, useful for drawing a rune trail.</summary>
    public event Action<Vector3> GesturePointSampled;

    private void OnEnable()
    {
        if (castGestureAction == null || castGestureAction.action == null)
            return;

        if (!castGestureAction.action.enabled)
        {
            castGestureAction.action.Enable();
            enabledActionHere = true;
        }
    }

    private void OnDisable()
    {
        CancelGesture();

        if (enabledActionHere && castGestureAction != null && castGestureAction.action != null)
            castGestureAction.action.Disable();

        enabledActionHere = false;
    }

    private void Update()
    {
        if (!IsConfigured || (requiredGrab != null && !requiredGrab.isSelected))
        {
            if (recording)
                CancelGesture();
            return;
        }

        if (castGestureAction.action.IsPressed())
        {
            if (!recording)
                BeginGesture();

            if (Time.unscaledTime >= nextSampleTime)
                TrySamplePoint();

            return;
        }

        if (recording)
            CompleteGesture();
    }

    /// <summary>Stops and discards the current gesture.</summary>
    public void CancelGesture()
    {
        recording = false;
        points.Clear();
    }

    private void BeginGesture()
    {
        points.Clear();
        recording = true;
        nextSampleTime = 0f;
        TrySamplePoint();
    }

    private void TrySamplePoint()
    {
        if (points.Count >= maximumSampleCount)
        {
            CancelGesture();
            return;
        }

        Vector3 position = samplePoint.position;
        if (points.Count == 0 ||
            Vector3.Distance(points[points.Count - 1], position) >= minimumSampleDistance)
        {
            points.Add(position);
            GesturePointSampled?.Invoke(position);
        }

        nextSampleTime = Time.unscaledTime + sampleInterval;
    }

    private void CompleteGesture()
    {
        TrySamplePoint();
        recording = false;

        if (points.Count >= 2)
            GestureCompleted?.Invoke(points.ToArray());

        points.Clear();
    }
}
}
