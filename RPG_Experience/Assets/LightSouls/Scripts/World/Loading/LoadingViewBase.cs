using System.Collections;
using UnityEngine;

namespace LightSouls.World.Loading
{
    /// <summary>
    /// Loading – What both loading views share: the <see cref="LoadingPanel"/>, its fades and the lazy follow. The follow is
    /// kept in the rig's tracking space (the head's parent), so when the transition moves the rig to the spawn point, or
    /// the next scene's camera takes over, the panel stays where it was in the room instead of sliding.
    /// </summary>
    public abstract class LoadingViewBase : MonoBehaviour, ILoadingView
    {
        LazyHeadFollow m_Follow;
        Transform m_Head;

        protected LoadingPanel Panel { get; private set; }

        public abstract string Kind { get; }

        public abstract int CameraLayerMask { get; }

        /// <summary>The object placed in front of the head (the canvas, or the composition layer).</summary>
        protected abstract Transform Placed { get; }

        protected void Initialize(LoadingPanel panel, LoadingScreenSettings settings)
        {
            Panel = panel;
            m_Follow = new LazyHeadFollow(settings.PanelDistance, settings.RecenterAngle);
        }

        public void Show(Transform head, LoadingHint hint, float fadeSeconds)
        {
            Panel.SetHint(hint);
            m_Head = head;
            if (m_Head != null)
            {
                m_Follow.Snap(HeadPosition(), HeadForward());
                Place();
            }
            Panel.FadeTo(1f, fadeSeconds);
        }

        public void Attach(Transform head)
        {
            m_Head = head;
            if (m_Head == null)
                return;
            // Same room, new rig: the tracking-space pose is still right. A panel the player cannot see re-centres lazily.
            m_Follow.Step(HeadPosition(), HeadForward(), 0f);
            Place();
        }

        public void SetProgress(float progress) => Panel.SetProgress(progress);

        public IEnumerator Hide(float fadeSeconds)
        {
            Panel.FadeTo(0f, fadeSeconds);
            while (Panel.IsFading)
                yield return null;
        }

        public virtual void Dispose()
        {
            if (Panel != null)
                Panel.DestroyOwnedMaterials();
            if (this != null)
                Destroy(gameObject);
        }

        protected virtual void LateUpdate()
        {
            var dt = Time.unscaledDeltaTime;
            Panel?.Tick(dt);
            if (m_Head == null || m_Follow == null)
                return;
            m_Follow.Step(HeadPosition(), HeadForward(), dt);
            Place();
        }

        Transform Space => m_Head != null ? m_Head.parent : null;

        Vector3 HeadPosition() => Space != null ? Space.InverseTransformPoint(m_Head.position) : m_Head.position;

        Vector3 HeadForward()
        {
            var forward = Space != null ? Space.InverseTransformDirection(m_Head.forward) : m_Head.forward;
            if (Mathf.Abs(forward.y) > 0.98f)   // looking straight up or down: the head's up shows where the face points
                forward = (Space != null ? Space.InverseTransformDirection(m_Head.up) : m_Head.up) * -Mathf.Sign(forward.y);
            return forward;
        }

        void Place()
        {
            var placed = Placed;
            if (placed == null)
                return;
            var space = Space;
            if (space != null)
                placed.SetPositionAndRotation(space.TransformPoint(m_Follow.Position), space.rotation * m_Follow.Rotation);
            else
                placed.SetPositionAndRotation(m_Follow.Position, m_Follow.Rotation);
        }
    }
}
