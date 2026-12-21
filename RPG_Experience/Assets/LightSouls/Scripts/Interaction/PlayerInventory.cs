using System.Collections.Generic;
using LightSouls.Quest;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Interaction
{
    /// <summary>
    /// The player's weapons travel on the body, like a real adventurer's: the sword hangs at the left hip, the staff at
    /// the right hip. They follow the body, not the hands.
    ///  - Draw: reach to the weapon and grip it.
    ///  - Sheathe: bring the held weapon back to its place and let go: it snaps in.
    ///  - Let go anywhere else (or drop it in a fight): it falls, and after a few seconds returns to its place. Nothing is lost.
    /// There is no menu over the hand (it crowded the wrist status): the weapons are taken from the body, by touching them
    /// or by gripping an empty hand near their place (<see cref="k_DrawRadius"/>). In the editor,
    /// B brings the sword and U the staff to the right hand (or puts them away), for the XR simulator.
    /// Each scene starts with every carried weapon in its place. Installed on every XR Origin at scene load.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        const float k_SnapDistance = 0.32f;    // let go this close to the weapon's place and it is put away
        // Grip an empty hand this close to a sheathed weapon's place (the left or the right hip) and the weapon comes to
        // that hand: the hips are below the view, so touching the weapon's collider exactly was guesswork.
        const float k_DrawRadius = 0.28f;
        const float k_ReturnSeconds = 4f;      // a dropped weapon comes back after this
        const float k_ReadySeconds = 8f;       // brought to the hand but never gripped: put away again

        // The staff at the right hip, like the sword at the left (QuestStaff scaled to 0.3: grip at its origin, crystal top
        // 0.19 m along it): the grip at the belt, the crystal hanging down along the thigh, a little behind vertical.
        const float k_StaffHipRight = 0.2f;
        const float k_StaffDown = 0.94f;              // 20° behind vertical (down 0.94, back 0.34)
        const float k_StaffBack = 0.34f;

        // The sword at the left hip (QuestSword, saber: grip at its origin, point 0.86 m along its blade).
        const float k_SwordGripToPoint = 0.864f;
        const float k_SwordHipBelowEyes = 0.62f;      // the hilt at belt height
        const float k_SwordHipAboveFloor = 0.55f;     // lowest the hilt goes for short or seated players
        const float k_SwordHipLeft = 0.2f;
        const float k_SwordHipForward = 0.1f;
        const float k_SwordBladeDown = 0.854f;        // blade 31° behind vertical (down 0.854, back 0.521)
        const float k_SwordPointClearance = 0.05f;    // lowest the point may hang above the floor

        enum State { Holstered, Held, Ready, Loose }

        sealed class Item
        {
            public QuestGearPickup Gear;
            public Rigidbody Body;
            public State State;
            public float Since;
            public bool PendingRelease;
            public Vector3 ReleasePoint;
            public IXRSelectInteractor GiveTo;   // asked for in the hand: hand it over next frame
            public bool GiveRequested;
        }

        readonly Dictionary<string, Item> m_Items = new Dictionary<string, Item>();
        readonly List<string> m_Order = new List<string>();

        XROrigin m_Origin;
        CharacterController m_Body;
        Transform m_LeftHand;
        Transform m_RightHand;
        IXRSelectInteractor m_RightInteractor;
        IXRSelectInteractor m_LeftInteractor;
        bool m_RightWasSelecting;
        bool m_LeftWasSelecting;
        float m_BodyYaw;
        bool m_HasYaw;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AttachToScene();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToScene();

        static void AttachToScene()
        {
            foreach (var origin in FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
            {
                if (origin.GetComponent<PlayerInventory>() == null)
                    origin.gameObject.AddComponent<PlayerInventory>();
            }
        }

        /// <summary>True if the player carries a weapon with this id.</summary>
        public bool Has(string id) => m_Items.ContainsKey(id);

        /// <summary>True if the weapon is out of its place (in a hand, brought to the hand, or lying somewhere).</summary>
        public bool IsOut(string id) => m_Items.TryGetValue(id, out var item) && item.Gear != null && item.State != State.Holstered;

        void Awake()
        {
            m_Origin = GetComponent<XROrigin>();
            m_Body = GetComponentInChildren<CharacterController>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Left Controller" && m_LeftHand == null)
                    m_LeftHand = t;
                else if (t.name == "Right Controller" && m_RightHand == null)
                    m_RightHand = t;
            }
            m_RightInteractor = FindGrabInteractor(m_RightHand);
            m_LeftInteractor = FindGrabInteractor(m_LeftHand);

            // The weapons the player carries, in their places on the body.
            var catalog = GearCatalog.Instance;
            if (catalog != null)
            {
                foreach (var prefab in catalog.Prefabs)
                {
                    if (prefab == null || !WolfQuestRun.HasGear(prefab.Id))
                        continue;
                    var gear = Instantiate(prefab);
                    SceneManager.MoveGameObjectToScene(gear.gameObject, gameObject.scene);
                    gear.MarkCarried();
                    Holster(Adopt(gear));
                }
            }
        }

        void OnEnable()
        {
            QuestGearPickupEvents.Grabbed += OnGearGrabbed;
            Application.onBeforeRender += PoseCarried;
        }

        void OnDisable()
        {
            QuestGearPickupEvents.Grabbed -= OnGearGrabbed;
            Application.onBeforeRender -= PoseCarried;
        }

        void OnDestroy()
        {
            foreach (var item in m_Items.Values)
                if (item.Gear != null)
                    item.Gear.Grab.selectExited.RemoveListener(OnReleased);
        }

        void Update()
        {
            foreach (var item in m_Items.Values)
            {
                if (item.Gear == null)
                    continue;

                if (item.GiveRequested && item.Gear.Grab.isSelected)
                {
                    item.GiveRequested = false;   // the hand already took it by its collider
                    item.GiveTo = null;
                    continue;
                }
                if (item.GiveRequested)
                {
                    item.GiveRequested = false;
                    var interactor = item.GiveTo;
                    item.GiveTo = null;
                    GiveToHand(item, interactor);
                    continue;
                }

                if (item.State == State.Held && !item.Gear.Grab.isSelected && !item.PendingRelease)
                {
                    item.PendingRelease = true;   // released without an event reaching us (e.g. cancelled)
                    item.ReleasePoint = item.Gear.transform.position;
                }
                if (item.PendingRelease)
                {
                    item.PendingRelease = false;
                    if (!item.Gear.Grab.isSelected)
                    {
                        if (NearItsPlace(item, item.ReleasePoint) || NearItsPlace(item, item.Gear.transform.position))
                            Holster(item);
                        else
                            Drop(item);
                    }
                    continue;
                }

                var age = Time.time - item.Since;
                var head = Head();
                var tooFar = head != null && (item.Gear.transform.position - head.position).sqrMagnitude > 30f * 30f;
                if ((item.State == State.Loose && (age > k_ReturnSeconds || tooFar)) || (item.State == State.Ready && age > k_ReadySeconds))
                {
                    Holster(item);
                }
            }
            DrawFromBody(m_RightInteractor, ref m_RightWasSelecting);
            DrawFromBody(m_LeftInteractor, ref m_LeftWasSelecting);

#if UNITY_EDITOR
            var keys = Keyboard.current;
            if (keys != null && keys.bKey.wasPressedThisFrame)
                Toggle("sword");
            if (keys != null && keys.uKey.wasPressedThisFrame)
                Toggle("staff");
#endif
        }

        void LateUpdate()
        {
            UpdateBodyYaw();
            KeepOffBody();
            PoseCarried();
        }

        /// <summary>
        /// The weapons hang at the hips, inside the body capsule's reach: if the body ever collided with them, walking
        /// toward the sword's side (left) or the staff's (right) would stop against an invisible wall. Physics forgets an
        /// IgnoreCollision as soon as either collider is switched off and on (the rig does that, e.g. when it is placed
        /// at a spawn), so it is set again every frame, not only when a weapon is taken or put away.
        /// </summary>
        void KeepOffBody()
        {
            if (m_Body == null)
                m_Body = GetComponentInChildren<CharacterController>();
            foreach (var item in m_Items.Values)
                if (item.Gear != null)
                    IgnoreBody(item.Gear);
        }

        /// <summary>Keeps sheathed weapons on the body and a brought-out one in the hand (again just before rendering, after tracking).</summary>
        void PoseCarried()
        {
            if (Head() == null)
                return;
            foreach (var pair in m_Items)
            {
                var item = pair.Value;
                if (item.Gear == null || item.Gear.Grab.isSelected)
                    continue;
                if (item.State == State.Holstered)
                {
                    var pose = PlaceOf(pair.Key, out _);
                    item.Gear.transform.SetPositionAndRotation(pose.position, pose.rotation);
                }
                else if (item.State == State.Ready)
                {
                    var pose = HandPose(item);
                    item.Gear.transform.SetPositionAndRotation(pose.position, pose.rotation);
                }
            }
        }

        // ------------------------------------------------------------------ bringing a weapon to the hand
        /// <summary>
        /// A sheathed or dropped weapon goes into the given hand (or, if its grip is not held, waits in that hand to be
        /// gripped); one in a hand goes back to its place.
        /// </summary>
        public void Toggle(string id, IXRSelectInteractor by = null)
        {
            if (!m_Items.TryGetValue(id, out var item) || item.Gear == null)
                return;
            if (item.State == State.Held || item.State == State.Ready)
                Holster(item);
            else
            {
                // Next frame: whatever the hand is selecting right now has to finish first.
                item.GiveTo = by ?? m_RightInteractor;
                item.GiveRequested = true;
            }
        }

        /// <summary>
        /// The moment <paramref name="hand"/>'s grip goes down with nothing in it, the sheathed weapon whose place is
        /// within <see cref="k_DrawRadius"/> is handed to it (next frame, as for the editor keys).
        /// </summary>
        void DrawFromBody(IXRSelectInteractor hand, ref bool wasSelecting)
        {
            if (hand == null)
                return;
            var selecting = hand.isSelectActive;
            var pressed = selecting && !wasSelecting;
            wasSelecting = selecting;
            if (!pressed || hand.hasSelection || Head() == null || !(hand is Component handComponent))
                return;

            var handPosition = handComponent.transform.position;
            Item best = null;
            var bestDistance = k_DrawRadius * k_DrawRadius;
            foreach (var pair in m_Items)
            {
                var item = pair.Value;
                if (item.Gear == null || item.State != State.Holstered || item.Gear.Grab.isSelected || item.GiveRequested)
                    continue;
                var pose = PlaceOf(pair.Key, out var reach);
                var distance = Mathf.Min((handPosition - reach).sqrMagnitude, (handPosition - pose.position).sqrMagnitude);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = item;
                }
            }
            if (best == null)
                return;
            // A pocketed potion closer to the hand than the weapon is the one meant (PotionBelt hands it over).
            if (TryGetComponent<PotionBelt>(out var belt) && belt.HolsteredDistanceSqr(handPosition) < bestDistance)
                return;
            best.GiveTo = hand;
            best.GiveRequested = true;
        }

        /// <summary>Brings the weapon into the right hand's grip, waiting there to be gripped.</summary>
        public void TakeOut(string id)
        {
            if (!m_Items.TryGetValue(id, out var item) || item.Gear == null)
                return;
            MakeReady(item);
        }

        void GiveToHand(Item item, IXRSelectInteractor interactor)
        {
            var grab = item.Gear.Grab;
            var manager = grab.interactionManager;
            // Weapons are press-to-hold (ToggleGrip), so an input hand takes it even when the grip was only tapped
            // (or never pressed: the editor keys). Waiting in front of the hand, unheld, it could not cast or cut.
            var toggles = interactor is UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor;
            if (interactor == null || manager == null || (!toggles && !interactor.isSelectActive))
            {
                MakeReady(item);
                return;
            }

            // Let go of whatever the hand holds and take the weapon instead.
            foreach (var selected in new List<IXRSelectInteractable>(interactor.interactablesSelected))
                manager.SelectExit(interactor, selected);
            SetGearLayer(item, false);
            SetPhysics(item, kinematic: true);
            var pose = HandPose(item, interactor);
            item.Gear.transform.SetPositionAndRotation(pose.position, pose.rotation);
            manager.SelectEnter(interactor, (IXRSelectInteractable)grab);
            if (!grab.isSelected)
            {
                Debug.LogWarning($"[Inventory] {item.Gear.Id} could not be put in the hand; it waits there to be gripped.", item.Gear);
                MakeReady(item);
            }
        }

        void MakeReady(Item item)
        {
            SetGearLayer(item, false);
            SetPhysics(item, kinematic: true);
            item.State = State.Ready;
            item.Since = Time.time;
            var pose = HandPose(item);
            item.Gear.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // ------------------------------------------------------------------ states
        void Holster(Item item)
        {
            var grab = item.Gear.Grab;
            item.State = State.Holstered;   // first, so the cancelled selection below is not taken for a drop
            item.Since = Time.time;
            item.GiveTo = null;
            item.GiveRequested = false;
            item.PendingRelease = false;
            if (grab.isSelected && grab.interactionManager != null)
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            SetPhysics(item, kinematic: true);
            SetGearLayer(item, true);
            if (Head() != null)
            {
                var pose = PlaceOf(item.Gear.Id, out _);
                item.Gear.transform.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        void Drop(Item item)
        {
            SetGearLayer(item, false);
            SetPhysics(item, kinematic: false);
            item.State = State.Loose;
            item.Since = Time.time;
        }

        void OnGearGrabbed(QuestGearPickup gear)
        {
            if (gear == null)
                return;
            if (!m_Items.TryGetValue(gear.Id, out var item))
                item = Adopt(gear);   // first taken from the rack: this one is the player's now
            else if (item.Gear != gear)
            {
                // Taken from the rack again although a copy is carried: keep the one in the hand.
                if (item.Gear != null)
                    Destroy(item.Gear.gameObject);
                item.Gear = gear;
                item.Body = gear.GetComponent<Rigidbody>();
                gear.Grab.selectExited.AddListener(OnReleased);
                gear.Grab.farAttachMode = InteractableFarAttachMode.Near;
            }
            SetGearLayer(item, false);
            item.State = State.Held;
            item.GiveTo = null;
            item.GiveRequested = false;
            item.PendingRelease = false;
        }

        void OnReleased(SelectExitEventArgs args)
        {
            foreach (var item in m_Items.Values)
            {
                if (item.Gear == null || (Object)item.Gear.Grab != (Object)args.interactableObject)
                    continue;
                if (item.State != State.Held)
                    return;   // put away on purpose (Holster cancels the selection itself)
                item.PendingRelease = true;
                item.ReleasePoint = args.interactorObject != null ? args.interactorObject.transform.position : item.Gear.transform.position;
                return;
            }
        }

        Item Adopt(QuestGearPickup gear)
        {
            var item = new Item { Gear = gear, Body = gear.GetComponent<Rigidbody>(), State = State.Held, Since = Time.time };
            m_Items[gear.Id] = item;
            if (!m_Order.Contains(gear.Id))
                m_Order.Add(gear.Id);
            gear.Grab.selectExited.AddListener(OnReleased);
            // Brought to the hand from afar, it comes all the way into the hand (not left hanging at the ray's end).
            gear.Grab.farAttachMode = InteractableFarAttachMode.Near;
            IgnoreBody(gear);
            return item;
        }

        static void SetPhysics(Item item, bool kinematic)
        {
            if (item.Body == null)
                return;
            if (kinematic && !item.Body.isKinematic)
            {
                item.Body.linearVelocity = Vector3.zero;
                item.Body.angularVelocity = Vector3.zero;
            }
            item.Body.isKinematic = kinematic;
            item.Body.useGravity = !kinematic;
        }

        /// <summary>
        /// A sheathed weapon stays grabbable (same layer: the hands only reach Default) but harmless: its blade is
        /// switched off, so walking past a wolf with the sword at the hip does not cut it.
        /// </summary>
        void SetGearLayer(Item item, bool holstered)
        {
            foreach (var damage in item.Gear.GetComponentsInChildren<SwordDamage>(true))
                damage.enabled = !holstered;
            IgnoreBody(item.Gear);   // the player's body never collides with their own weapon
        }

        void IgnoreBody(QuestGearPickup gear)
        {
            if (m_Body == null || gear == null)
                return;
            foreach (var c in gear.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(m_Body, c, true);
        }

        // ------------------------------------------------------------------ where things go
        Transform Head() => m_Origin != null && m_Origin.Camera != null ? m_Origin.Camera.transform : null;

        /// <summary>The body turns with the head, but lazily: glancing around does not swing the sword about.</summary>
        void UpdateBodyYaw()
        {
            var head = Head();
            if (head == null)
                return;
            var f = head.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 0.0001f)
                f = Vector3.ProjectOnPlane(head.up, Vector3.up);
            var yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            if (!m_HasYaw)
            {
                m_BodyYaw = yaw;
                m_HasYaw = true;
                return;
            }
            var diff = Mathf.Abs(Mathf.DeltaAngle(m_BodyYaw, yaw));
            var rate = diff > 50f ? 8f : 2.5f;
            m_BodyYaw = Mathf.LerpAngle(m_BodyYaw, yaw, 1f - Mathf.Exp(-rate * Time.deltaTime));
        }

        /// <summary>The weapon's place on the body (its pose) and the point the hand goes to for it.</summary>
        Pose PlaceOf(string id, out Vector3 reachPoint)
        {
            var head = Head().position;
            var turn = Quaternion.Euler(0f, m_BodyYaw, 0f);
            var f = turn * Vector3.forward;
            var r = turn * Vector3.right;
            var u = Vector3.up;

            var floor = transform.position.y;
            var hipY = BeltHeight(head.y, floor);
            if (id == "staff")
            {
                // At the right hip, mirroring the sword: the grip at the belt, the crystal hanging down by the thigh.
                var grip = new Vector3(head.x, hipY, head.z) + r * k_StaffHipRight + f * k_SwordHipForward;
                var dir = (-u * k_StaffDown - f * k_StaffBack).normalized;
                reachPoint = grip;
                return new Pose(grip, Quaternion.LookRotation(dir, Vector3.ProjectOnPlane(f, dir).normalized));
            }

            // The sword (and anything else) at the left hip: hilt forward and up, blade down and back, for a cross-draw.
            // With the hilt low (short or seated players) the blade swings further back so the point stays off the floor.
            var handle = new Vector3(head.x, hipY, head.z) - r * k_SwordHipLeft + f * k_SwordHipForward;
            var down = Mathf.Clamp(Mathf.Min(k_SwordBladeDown, (hipY - floor - k_SwordPointClearance) / k_SwordGripToPoint), 0f, 1f);
            var blade = -u * down - f * Mathf.Sqrt(1f - down * down);
            reachPoint = handle;
            return new Pose(handle, Quaternion.LookRotation(Vector3.ProjectOnPlane(r, blade).normalized, blade));
        }

        /// <summary>The belt line, where the weapons hang and the potions sit (<see cref="PotionBelt"/>).</summary>
        internal static float BeltHeight(float headY, float floorY) => Mathf.Max(headY - k_SwordHipBelowEyes, floorY + k_SwordHipAboveFloor);

        /// <summary>Squared distance from the hand to the nearest sheathed weapon within draw reach; infinity if none.</summary>
        internal float HolsteredDistanceSqr(Vector3 handPosition)
        {
            if (Head() == null)
                return float.PositiveInfinity;
            var best = float.PositiveInfinity;
            foreach (var pair in m_Items)
            {
                var item = pair.Value;
                if (item.Gear == null || item.State != State.Holstered || item.Gear.Grab.isSelected || item.GiveRequested)
                    continue;
                var pose = PlaceOf(pair.Key, out var reach);
                var distance = Mathf.Min((handPosition - reach).sqrMagnitude, (handPosition - pose.position).sqrMagnitude);
                if (distance < k_DrawRadius * k_DrawRadius && distance < best)
                    best = distance;
            }
            return best;
        }

        bool NearItsPlace(Item item, Vector3 point)
        {
            if (Head() == null)
                return false;
            var pose = PlaceOf(item.Gear.Id, out var reach);
            return (point - reach).sqrMagnitude < k_SnapDistance * k_SnapDistance ||
                   (point - pose.position).sqrMagnitude < k_SnapDistance * k_SnapDistance;
        }

        /// <summary>Where the weapon sits when the hand holds it by its grip (its attach point on the hand's attach point).</summary>
        Pose HandPose(Item item, IXRSelectInteractor interactor = null)
        {
            interactor ??= m_RightInteractor;
            var grab = item.Gear.Grab;
            Transform hand = null;
            if (interactor != null)
                hand = interactor.GetAttachTransform(grab);
            if (hand == null)
                hand = m_RightHand != null ? m_RightHand : Head();
            if (hand == null)
                return new Pose(item.Gear.transform.position, item.Gear.transform.rotation);

            var gearRoot = item.Gear.transform;
            var gearAttach = grab.attachTransform != null ? grab.attachTransform : gearRoot;
            var localRot = Quaternion.Inverse(gearRoot.rotation) * gearAttach.rotation;
            var localPos = Vector3.Scale(gearRoot.InverseTransformPoint(gearAttach.position), gearRoot.lossyScale);
            var rot = hand.rotation * Quaternion.Inverse(localRot);
            return new Pose(hand.position - rot * localPos, rot);
        }

        internal static IXRSelectInteractor FindGrabInteractor(Transform hand)
        {
            if (hand == null)
                return null;
            IXRSelectInteractor fallback = null;
            foreach (var behaviour in hand.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!(behaviour is IXRSelectInteractor interactor))
                    continue;
                var type = behaviour.GetType().Name;
                if (type == "NearFarInteractor" || type == "XRDirectInteractor")
                    return interactor;
                if (fallback == null && type == "XRRayInteractor")
                    fallback = interactor;
            }
            return fallback;
        }
    }

    /// <summary>Raised when a quest weapon is grabbed, so the inventory can keep it with the player.</summary>
    public static class QuestGearPickupEvents
    {
        public static event System.Action<QuestGearPickup> Grabbed;

        internal static void RaiseGrabbed(QuestGearPickup gear) => Grabbed?.Invoke(gear);
    }
}
