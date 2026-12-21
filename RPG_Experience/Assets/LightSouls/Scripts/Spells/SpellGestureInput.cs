using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Spells
{

/// <summary>
/// Collects wand-tip positions only while the assigned cast trigger is held.
/// A short press with the tip held still (path shorter than Maximum Tap Path) is a tap: it raises
/// Tapped (the staff's basic shot) instead of GestureCompleted. A longer stroke is a drawing and goes to
/// GestureCompleted (the rune recognizer). Spell visuals can follow GesturePointSampled.
/// The action and point transform are assigned in the Inspector.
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
    [Tooltip("The drawing is sampled this far (m) ahead of the sample point along its forward: a short staff turned at the wrist then draws as large a rune as a long one.")]
    [SerializeField, Min(0f)] private float sampleReach = 0.35f;
    [Tooltip("A press whose wand-tip path stays shorter than this (m) is a tap (basic shot), not a rune drawing.")]
    [SerializeField, Min(0f)] private float maximumTapPath = 0.12f;

    private readonly List<Vector3> points = new List<Vector3>(256);
    private bool recording;
    private bool enabledActionHere;
    private float nextSampleTime;
    private float pathLength;

    public bool IsConfigured => castGestureAction != null && castGestureAction.action != null && samplePoint != null;

    private void Awake()
    {
        maximumSampleCount = Mathf.Max(8, maximumSampleCount);
    }

    /// <summary>Receives the sampled world positions when the trigger is released.</summary>
    public event Action<Vector3[]> GestureCompleted;

    /// <summary>Receives each accepted sample, useful for drawing a rune trail.</summary>
    public event Action<Vector3> GesturePointSampled;

    /// <summary>Raised when the trigger is released after a press that did not draw anything (see <see cref="IsTap"/>).</summary>
    public event Action Tapped;

    public float MaximumTapPath => maximumTapPath;

    /// <summary>A press is a tap when the wand tip travelled no more than <paramref name="maximumTapPath"/> metres.</summary>
    public static bool IsTap(float pathLength, float maximumTapPath) => pathLength <= maximumTapPath;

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

        if (CastPressed())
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

    static readonly string[] k_TriggerControls = { "triggerPressed", "triggerButton" };

    /// <summary>
    /// The cast trigger: the assigned action (the right hand's), or the trigger of whichever hand holds the staff (it may
    /// be the left), or in the editor either simulated hand's trigger (the XR simulator's T presses the active one).
    /// </summary>
    private bool CastPressed()
    {
        if (castGestureAction.action.IsPressed())
            return true;
        if (requiredGrab != null)
            foreach (var interactor in requiredGrab.interactorsSelecting)
                if (interactor is XRBaseInputInteractor hand && hand.activateInput != null && hand.activateInput.ReadIsPerformed())
                    return true;
#if UNITY_EDITOR
        return TriggerHeld(XRController.rightHand) || TriggerHeld(XRController.leftHand);
#else
        return false;
#endif
    }

    private static bool TriggerHeld(UnityEngine.InputSystem.InputDevice hand)
    {
        if (hand == null)
            return false;
        foreach (var control in k_TriggerControls)
            if (hand.TryGetChildControl<ButtonControl>(control) is ButtonControl button && button.isPressed)
                return true;
        return false;
    }

    /// <summary>Stops and discards the current gesture.</summary>
    public void CancelGesture()
    {
        recording = false;
        points.Clear();
        pathLength = 0f;
    }

    private void BeginGesture()
    {
        points.Clear();
        pathLength = 0f;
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

        Vector3 position = samplePoint.position + samplePoint.forward * sampleReach;
        if (points.Count == 0 ||
            Vector3.Distance(points[points.Count - 1], position) >= minimumSampleDistance)
        {
            if (points.Count > 0)
                pathLength += Vector3.Distance(points[points.Count - 1], position);
            points.Add(position);
            GesturePointSampled?.Invoke(position);
        }

        nextSampleTime = Time.unscaledTime + sampleInterval;
    }

    private void CompleteGesture()
    {
        TrySamplePoint();
        recording = false;

        if (IsTap(pathLength, maximumTapPath))
        {
            Debug.Log($"[Staff] Trigger tap (tip moved {pathLength:0.00} m): basic bolt.", this);
            Tapped?.Invoke();
        }
        else if (points.Count >= 2)
        {
            Debug.Log($"[Staff] Trigger stroke ({pathLength:0.00} m, {points.Count} points): rune drawing.", this);
            GestureCompleted?.Invoke(points.ToArray());
        }

        points.Clear();
        pathLength = 0f;
    }
}
}
