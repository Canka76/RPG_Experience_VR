using System.Collections.Generic;
using LightSouls.Potions;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Interaction
{
    /// <summary>
    /// The potions travel on a belt across the front of the waist, the way the weapons hang at the hips (<see cref="PlayerInventory"/>).
    ///  - Take one from the rack (or anywhere): it is the player's now and gets a pocket on the belt.
    ///  - Put it away: bring it to the front of the belly and let go: it snaps into its pocket.
    ///  - Draw: grip an empty hand at the pocket (<see cref="k_DrawRadius"/>), or touch the bottle and grip it.
    ///  - Let go anywhere else: it falls, and after a few seconds returns to its pocket. Drunk, it is gone for good.
    /// Carried potions come along to every scene (they are rebuilt from <see cref="GearCatalog.PotionPrefabs"/>), and a
    /// scene's own bottle once taken does not come back when the scene is entered again. Installed on every XR Origin.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PotionBelt : MonoBehaviour
    {
        // Pockets left and right of the navel, then the middle; a bottle hangs with its top at the belt (pivot at its bottom).
        static readonly float[] k_PocketSide = { -0.09f, 0.09f, 0f };
        const float k_BeltForward = 0.16f;       // in front of the head's centre: the front of the belly
        const float k_HangBelowBelt = 0.1f;       // bottle bottom under the belt line; its top stays clear of the chest drink zone
        const float k_BottleMiddle = 0.08f;       // from the bottle's pivot up to its middle, where the hand takes it
        const float k_SnapDistance = 0.2f;
        const float k_DrawRadius = 0.16f;
        const float k_ReturnSeconds = 4f;

        enum State { Holstered, Held, Loose }

        sealed class Carried
        {
            public PotionDefinition Definition;
            public int Pocket;
        }

        sealed class Item
        {
            public PotionBottle Bottle;
            public XRGrabInteractable Grab;
            public Rigidbody Body;
            public Carried Entry;
            public State State;
            public float Since;
            public bool PendingRelease;
            public Vector3 ReleasePoint;
            public IXRSelectInteractor GiveTo;
            public bool GiveRequested;
        }

        // The run's potions (kept across scene loads) and the scene bottles already taken ("scene/path").
        static readonly List<Carried> s_Carried = new List<Carried>();
        static readonly HashSet<string> s_Taken = new HashSet<string>(System.StringComparer.Ordinal);

        readonly List<Item> m_Items = new List<Item>();
        readonly Dictionary<PotionBottle, string> m_SceneKeys = new Dictionary<PotionBottle, string>();

        XROrigin m_Origin;
        CharacterController m_Body;
        PlayerInventory m_Inventory;
        IXRSelectInteractor m_RightInteractor;
        IXRSelectInteractor m_LeftInteractor;
        bool m_RightWasSelecting;
        bool m_LeftWasSelecting;
        float m_Yaw;
        bool m_HasYaw;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Carried.Clear();
            s_Taken.Clear();
        }

        /// <summary>A new run from the main menu: no potions carried, every scene's bottles back in place.</summary>
        public static void ResetRun() => ResetStatics();

        /// <summary>How many potions the player carries in this run.</summary>
        public static int CarriedCount => s_Carried.Count;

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
                if (origin.GetComponent<PotionBelt>() == null)
                    origin.gameObject.AddComponent<PotionBelt>();
        }

        void Awake()
        {
            m_Origin = GetComponent<XROrigin>();
            m_Body = GetComponentInChildren<CharacterController>();
            Transform left = null, right = null;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Left Controller" && left == null)
                    left = t;
                else if (t.name == "Right Controller" && right == null)
                    right = t;
            }
            m_RightInteractor = PlayerInventory.FindGrabInteractor(right);
            m_LeftInteractor = PlayerInventory.FindGrabInteractor(left);

            // The potions carried from the last scene, back in their pockets.
            var catalog = GearCatalog.Instance;
            for (var i = s_Carried.Count - 1; i >= 0; i--)
            {
                var entry = s_Carried[i];
                var prefab = catalog != null ? catalog.FindPotion(entry.Definition) : null;
                if (prefab == null)
                {
                    Debug.LogWarning($"[PotionBelt] No potion prefab for '{(entry.Definition != null ? entry.Definition.name : "?")}' in the GearCatalog: it is lost.");
                    s_Carried.RemoveAt(i);
                    continue;
                }
                var bottle = Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(bottle.gameObject, gameObject.scene);
                var item = Adopt(bottle, entry);
                if (item != null)
                    Holster(item);
            }
        }

        void Start()
        {
            m_Inventory = GetComponent<PlayerInventory>();
            // The scene's own bottles: the ones already taken in this run are on the belt (or drunk), not here.
            foreach (var bottle in FindObjectsByType<PotionBottle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (bottle.gameObject.scene != gameObject.scene || IsOwned(bottle))
                    continue;
                var key = SceneKey(bottle.transform);
                if (s_Taken.Contains(key))
                {
                    Destroy(bottle.gameObject);
                    continue;
                }
                m_SceneKeys[bottle] = key;
                if (bottle.TryGetComponent<XRGrabInteractable>(out var grab))
                {
                    grab.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;
                    grab.selectEntered.AddListener(OnSceneBottleGrabbed);
                }
            }
        }

        void OnEnable() => Application.onBeforeRender += PoseHolstered;

        void OnDisable() => Application.onBeforeRender -= PoseHolstered;

        void OnDestroy()
        {
            foreach (var pair in m_SceneKeys)
                if (pair.Key != null && pair.Key.TryGetComponent<XRGrabInteractable>(out var grab))
                    grab.selectEntered.RemoveListener(OnSceneBottleGrabbed);
            foreach (var item in m_Items)
                Unhook(item);
        }

        // ------------------------------------------------------------------ taking a bottle
        void OnSceneBottleGrabbed(SelectEnterEventArgs args)
        {
            if (!(args.interactorObject is XRBaseInputInteractor))
                return;   // a socket, not a hand
            var bottle = (args.interactableObject as Component)?.GetComponent<PotionBottle>();
            if (bottle == null || bottle.IsSpent || IsOwned(bottle))
                return;
            var pocket = FreePocket();
            if (pocket < 0)
                return;   // the belt is full: this one is just a bottle in the hand
            var entry = new Carried { Definition = bottle.Definition, Pocket = pocket };
            var item = Adopt(bottle, entry);
            if (item == null)
                return;
            s_Carried.Add(entry);
            if (m_SceneKeys.TryGetValue(bottle, out var key))
            {
                s_Taken.Add(key);
                m_SceneKeys.Remove(bottle);
            }
            bottle.GetComponent<XRGrabInteractable>().selectEntered.RemoveListener(OnSceneBottleGrabbed);
            item.State = State.Held;
        }

        Item Adopt(PotionBottle bottle, Carried entry)
        {
            var grab = bottle.GetComponent<XRGrabInteractable>();
            if (grab == null)
                return null;
            var item = new Item { Bottle = bottle, Grab = grab, Body = bottle.GetComponent<Rigidbody>(), Entry = entry, State = State.Held, Since = Time.time };
            m_Items.Add(item);
            // Taken with the ray, the bottle flies into the hand instead of hanging at the ray's end.
            grab.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;
            grab.selectEntered.AddListener(OnSelected);
            grab.selectExited.AddListener(OnReleased);
            bottle.Consumed.AddListener(OnConsumed);
            if (m_Body != null)
                foreach (var c in bottle.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(m_Body, c, true);
            return item;
        }

        void Unhook(Item item)
        {
            if (item.Grab != null)
            {
                item.Grab.selectEntered.RemoveListener(OnSelected);
                item.Grab.selectExited.RemoveListener(OnReleased);
            }
            if (item.Bottle != null)
                item.Bottle.Consumed.RemoveListener(OnConsumed);
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            var item = Find(args.interactableObject);
            if (item == null || !(args.interactorObject is XRBaseInputInteractor))
                return;
            item.State = State.Held;
            item.GiveRequested = false;
            item.GiveTo = null;
            item.PendingRelease = false;
        }

        void OnReleased(SelectExitEventArgs args)
        {
            var item = Find(args.interactableObject);
            if (item == null || item.State != State.Held)
                return;   // put away on purpose (Holster cancels the selection itself)
            item.PendingRelease = true;
            item.ReleasePoint = args.interactorObject != null ? args.interactorObject.transform.position : item.Bottle.transform.position;
        }

        void OnConsumed(PotionBottle bottle)
        {
            for (var i = m_Items.Count - 1; i >= 0; i--)
            {
                if (m_Items[i].Bottle != bottle)
                    continue;
                Unhook(m_Items[i]);
                s_Carried.Remove(m_Items[i].Entry);
                m_Items.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ every frame
        void Update()
        {
            for (var i = m_Items.Count - 1; i >= 0; i--)
            {
                var item = m_Items[i];
                if (item.Bottle == null)
                {
                    m_Items.RemoveAt(i);   // destroyed by something else: it stays carried and comes back next scene
                    continue;
                }

                if (item.GiveRequested)
                {
                    item.GiveRequested = false;
                    var hand = item.GiveTo;
                    item.GiveTo = null;
                    if (!item.Grab.isSelected)
                        GiveToHand(item, hand);
                    continue;
                }

                if (item.State == State.Held && !item.Grab.isSelected && !item.PendingRelease)
                {
                    item.PendingRelease = true;
                    item.ReleasePoint = item.Bottle.transform.position;
                }
                if (item.PendingRelease)
                {
                    item.PendingRelease = false;
                    if (!item.Grab.isSelected)
                    {
                        if (NearPocket(item, item.ReleasePoint) || NearPocket(item, item.Bottle.transform.position))
                            Holster(item);
                        else
                            Drop(item);
                    }
                    continue;
                }

                if (item.State == State.Loose)
                {
                    var head = Head();
                    var tooFar = head != null && (item.Bottle.transform.position - head.position).sqrMagnitude > 30f * 30f;
                    if (Time.time - item.Since > k_ReturnSeconds || tooFar)
                        Holster(item);
                }
            }
            DrawFromBelt(m_RightInteractor, ref m_RightWasSelecting);
            DrawFromBelt(m_LeftInteractor, ref m_LeftWasSelecting);
        }

        void LateUpdate()
        {
            UpdateYaw();
            KeepOffBody();
            PoseHolstered();
        }

        /// <summary>
        /// The pocketed bottles ride in front of the belly, inside the body capsule's reach: the body must never collide
        /// with them (that stops walking forward). Physics forgets an IgnoreCollision when a collider is switched off and
        /// on, so it is set again every frame.
        /// </summary>
        void KeepOffBody()
        {
            if (m_Body == null)
                m_Body = GetComponentInChildren<CharacterController>();
            if (m_Body == null)
                return;
            foreach (var item in m_Items)
            {
                if (item.Bottle == null)
                    continue;
                foreach (var c in item.Bottle.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(m_Body, c, true);
            }
        }

        void PoseHolstered()
        {
            if (Head() == null)
                return;
            foreach (var item in m_Items)
            {
                if (item.Bottle == null || item.State != State.Holstered || item.Grab.isSelected)
                    continue;
                var pose = PocketPose(item.Entry.Pocket, out _);
                item.Bottle.transform.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        // ------------------------------------------------------------------ drawing
        /// <summary>The moment a hand's grip goes down with nothing in it, the pocketed bottle at that hand comes to it.</summary>
        void DrawFromBelt(IXRSelectInteractor hand, ref bool wasSelecting)
        {
            if (hand == null)
                return;
            var selecting = hand.isSelectActive;
            var pressed = selecting && !wasSelecting;
            wasSelecting = selecting;
            if (!pressed || hand.hasSelection || Head() == null || !(hand is Component handComponent))
                return;

            var handPosition = handComponent.transform.position;
            var best = Nearest(handPosition, out var bestDistance);
            if (best == null)
                return;
            // A weapon's place at least as close wins: the sword's hilt is not far from the left pocket.
            if (m_Inventory != null && m_Inventory.HolsteredDistanceSqr(handPosition) <= bestDistance)
                return;
            best.GiveTo = hand;
            best.GiveRequested = true;
        }

        Item Nearest(Vector3 handPosition, out float bestDistance)
        {
            Item best = null;
            bestDistance = k_DrawRadius * k_DrawRadius;
            foreach (var item in m_Items)
            {
                if (item.Bottle == null || item.State != State.Holstered || item.Grab.isSelected || item.GiveRequested)
                    continue;
                var pose = PocketPose(item.Entry.Pocket, out var reach);
                var distance = Mathf.Min((handPosition - reach).sqrMagnitude, (handPosition - pose.position).sqrMagnitude);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = item;
                }
            }
            return best;
        }

        /// <summary>Squared distance from the hand to the nearest pocketed bottle within reach; infinity if none.</summary>
        internal float HolsteredDistanceSqr(Vector3 handPosition)
        {
            if (Head() == null)
                return float.PositiveInfinity;
            return Nearest(handPosition, out var distance) != null ? distance : float.PositiveInfinity;
        }

        void GiveToHand(Item item, IXRSelectInteractor interactor)
        {
            var manager = item.Grab.interactionManager;
            // Potions follow the hand's normal grip (hold to carry): with the grip already let go, there is nothing to give.
            if (interactor == null || manager == null || !interactor.isSelectActive)
                return;
            foreach (var selected in new List<IXRSelectInteractable>(interactor.interactablesSelected))
                manager.SelectExit(interactor, selected);
            var attach = interactor.GetAttachTransform(item.Grab);
            if (attach != null)
                item.Bottle.transform.position = attach.position;
            item.State = State.Held;
            manager.SelectEnter(interactor, (IXRSelectInteractable)item.Grab);
            if (!item.Grab.isSelected)
                Holster(item);
        }

        // ------------------------------------------------------------------ states
        void Holster(Item item)
        {
            item.State = State.Holstered;   // first, so the cancelled selection below is not taken for a drop
            item.Since = Time.time;
            item.GiveTo = null;
            item.GiveRequested = false;
            item.PendingRelease = false;
            if (item.Grab.isSelected && item.Grab.interactionManager != null)
                item.Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)item.Grab);
            SetPhysics(item, kinematic: true);
            if (Head() != null)
            {
                var pose = PocketPose(item.Entry.Pocket, out _);
                item.Bottle.transform.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        void Drop(Item item)
        {
            SetPhysics(item, kinematic: false);
            item.State = State.Loose;
            item.Since = Time.time;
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

        // ------------------------------------------------------------------ where the pockets are
        Transform Head() => m_Origin != null && m_Origin.Camera != null ? m_Origin.Camera.transform : null;

        void UpdateYaw()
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
                m_Yaw = yaw;
                m_HasYaw = true;
                return;
            }
            // Same lazy body turn as the weapons, so belt and hips stay together.
            var rate = Mathf.Abs(Mathf.DeltaAngle(m_Yaw, yaw)) > 50f ? 8f : 2.5f;
            m_Yaw = Mathf.LerpAngle(m_Yaw, yaw, 1f - Mathf.Exp(-rate * Time.deltaTime));
        }

        /// <summary>The bottle's pose in its pocket (upright, pivot at its bottom) and the point the hand goes to for it.</summary>
        Pose PocketPose(int pocket, out Vector3 reachPoint)
        {
            var head = Head().position;
            if (!m_HasYaw)
                UpdateYaw();
            var turn = Quaternion.Euler(0f, m_Yaw, 0f);
            var f = turn * Vector3.forward;
            var r = turn * Vector3.right;
            var beltY = PlayerInventory.BeltHeight(head.y, transform.position.y);
            var side = k_PocketSide[Mathf.Clamp(pocket, 0, k_PocketSide.Length - 1)];
            var bottom = new Vector3(head.x, beltY - k_HangBelowBelt, head.z) + f * k_BeltForward + r * side;
            reachPoint = bottom + Vector3.up * k_BottleMiddle;
            return new Pose(bottom, turn);
        }

        bool NearPocket(Item item, Vector3 point)
        {
            if (Head() == null)
                return false;
            var pose = PocketPose(item.Entry.Pocket, out var reach);
            return (point - reach).sqrMagnitude < k_SnapDistance * k_SnapDistance ||
                   (point - pose.position).sqrMagnitude < k_SnapDistance * k_SnapDistance;
        }

        int FreePocket()
        {
            for (var pocket = 0; pocket < k_PocketSide.Length; pocket++)
            {
                var used = false;
                foreach (var entry in s_Carried)
                    used |= entry.Pocket == pocket;
                if (!used)
                    return pocket;
            }
            return -1;
        }

        bool IsOwned(PotionBottle bottle)
        {
            foreach (var item in m_Items)
                if (item.Bottle == bottle)
                    return true;
            return false;
        }

        Item Find(IXRInteractable interactable)
        {
            foreach (var item in m_Items)
                if (item.Grab != null && (Object)item.Grab == (Object)interactable)
                    return item;
            return null;
        }

        static string SceneKey(Transform t)
        {
            var path = t.name;
            for (var p = t.parent; p != null; p = p.parent)
                path = p.name + "/" + path;
            return t.gameObject.scene.name + "/" + path;
        }
    }
}
