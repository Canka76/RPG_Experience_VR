using System.Collections.Generic;
using LightSouls.Quest;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Interaction
{
    /// <summary>
    /// The player's weapons travel on the body, like a real adventurer's: the sword hangs at the left hip, the staff
    /// across the back (its top above the right shoulder). They follow the body, not the hands.
    ///  - Draw: reach to the weapon and grip it (cross-draw the sword, reach over the right shoulder for the staff).
    ///  - Sheathe: bring the held weapon back to its place and let go: it snaps in.
    ///  - Let go anywhere else (or drop it in a fight): it falls, and after a few seconds returns to its place. Nothing is lost.
    /// A small strip over the left hand shows what is carried and where; pointing at a tile and gripping puts that weapon
    /// straight into the hand (or puts it away): the quick way, and the way that works in the XR simulator.
    /// Each scene starts with every carried weapon in its place. Installed on every XR Origin at scene load.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        const float k_SnapDistance = 0.32f;    // let go this close to the weapon's place and it is put away
        const float k_ReturnSeconds = 4f;      // a dropped weapon comes back after this
        const float k_ReadySeconds = 8f;       // brought to the hand but never gripped: put away again
        const float k_TileSize = 0.085f;
        const float k_TileGap = 0.012f;
        const float k_AboveHand = 0.13f;

        // The staff on the back (QuestStaff, ruby staff: grip at its origin, butt 0.33 m behind it, crystal top 0.64 m
        // ahead, 0.97 m long).
        const float k_StaffGripToCrown = 0.64f;
        const float k_StaffGripToButt = 0.33f;
        const float k_StaffTiltCos = 0.906f;          // 25° off vertical: 0.88 m tall, 0.41 m wide across the back
        const float k_StaffTiltSin = 0.423f;
        const float k_StaffCrownAboveEyes = 0.2f;     // the crystal's top ~0.1 m over the top of the head
        const float k_StaffCrownRight = 0.3f;         // above the right shoulder
        const float k_StaffBehindEyes = 0.2f;         // behind the head and the shoulder blades
        const float k_StaffReachBelowCrown = 0.35f;   // the shaft behind the right shoulder (0.15 m right, 0.12 m below the eyes)
        const float k_StaffButtClearance = 0.12f;     // lowest the butt may hang above the floor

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
            public Tile Tile;
            public bool PendingRelease;
            public Vector3 ReleasePoint;
            public IXRSelectInteractor GiveTo;   // a tile asked for it: hand it over next frame
            public bool GiveRequested;
        }

        sealed class Tile
        {
            public Transform Root;
            public TextMeshPro Label;
            public Renderer Back;
        }

        readonly Dictionary<string, Item> m_Items = new Dictionary<string, Item>();
        readonly List<string> m_Order = new List<string>();

        XROrigin m_Origin;
        CharacterController m_Body;
        Transform m_LeftHand;
        Transform m_RightHand;
        IXRSelectInteractor m_RightInteractor;
        Transform m_Tray;
        TextMeshPro m_Hint;
        Material m_StoredMaterial;
        Material m_OutMaterial;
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

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            m_StoredMaterial = new Material(lit) { color = new Color(0.22f, 0.16f, 0.1f) };
            m_OutMaterial = new Material(lit) { color = new Color(0.12f, 0.3f, 0.16f) };

            m_Tray = new GameObject("Inventory Tray").transform;
            SceneManager.MoveGameObjectToScene(m_Tray.gameObject, gameObject.scene);
            var header = CreateText("Header", m_Tray, new Vector3(0f, k_TileSize * 0.4f + 0.02f, 0f), 0.18f, new Vector2(0.3f, 0.03f));
            header.text = "Silahların";
            header.color = new Color(1f, 0.88f, 0.6f);
            m_Hint = CreateText("Hint", m_Tray, new Vector3(0f, -k_TileSize * 0.4f - 0.018f, 0f), 0.1f, new Vector2(0.32f, 0.03f));
            m_Hint.color = new Color(0.85f, 0.85f, 0.8f);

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
            RefreshTray();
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
            if (m_Tray != null)
                Destroy(m_Tray.gameObject);
            foreach (var item in m_Items.Values)
                if (item.Gear != null)
                    item.Gear.Grab.selectExited.RemoveListener(OnReleased);
        }

        void Update()
        {
            var changed = false;
            foreach (var item in m_Items.Values)
            {
                if (item.Gear == null)
                    continue;

                if (item.GiveRequested)
                {
                    item.GiveRequested = false;
                    var interactor = item.GiveTo;
                    item.GiveTo = null;
                    GiveToHand(item, interactor);
                    changed = true;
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
                        changed = true;
                    }
                    continue;
                }

                var age = Time.time - item.Since;
                var head = Head();
                var tooFar = head != null && (item.Gear.transform.position - head.position).sqrMagnitude > 30f * 30f;
                if ((item.State == State.Loose && (age > k_ReturnSeconds || tooFar)) || (item.State == State.Ready && age > k_ReadySeconds))
                {
                    Holster(item);
                    changed = true;
                }
            }
            if (changed)
                RefreshTray();
        }

        void LateUpdate()
        {
            UpdateBodyYaw();
            PoseCarried();
            PlaceTray();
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

        // ------------------------------------------------------------------ the tile actions
        /// <summary>
        /// The tile action. A sheathed or dropped weapon goes into the hand that pointed at the tile (or, if its grip is
        /// already released, waits in that hand to be gripped); one in a hand goes back to its place.
        /// </summary>
        public void Toggle(string id, IXRSelectInteractor by = null)
        {
            if (!m_Items.TryGetValue(id, out var item) || item.Gear == null)
                return;
            if (item.State == State.Held || item.State == State.Ready)
                Holster(item);
            else
            {
                // Next frame: the tile's own selection has to finish first.
                item.GiveTo = by ?? m_RightInteractor;
                item.GiveRequested = true;
            }
            RefreshTray();
        }

        /// <summary>Brings the weapon into the right hand's grip, waiting there to be gripped.</summary>
        public void TakeOut(string id)
        {
            if (!m_Items.TryGetValue(id, out var item) || item.Gear == null)
                return;
            MakeReady(item);
            RefreshTray();
        }

        void GiveToHand(Item item, IXRSelectInteractor interactor)
        {
            var grab = item.Gear.Grab;
            var manager = grab.interactionManager;
            if (interactor == null || manager == null || !interactor.isSelectActive)
            {
                MakeReady(item);
                return;
            }

            // Let go of the tile and take the weapon instead, while the grip is still held.
            foreach (var selected in new List<IXRSelectInteractable>(interactor.interactablesSelected))
                manager.SelectExit(interactor, selected);
            SetGearLayer(item, false);
            SetPhysics(item, kinematic: true);
            var pose = HandPose(item, interactor);
            item.Gear.transform.SetPositionAndRotation(pose.position, pose.rotation);
            manager.SelectEnter(interactor, (IXRSelectInteractable)grab);
            if (!grab.isSelected)
                MakeReady(item);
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
            RefreshTray();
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

            if (id == "staff")
            {
                // Across the back, 25° off vertical: the crystal just above and behind the right side of the head, the
                // butt behind the small of the back. The hand reaches over the right shoulder to the shaft below the crown; the grab
                // then brings the grip to the hand.
                var dir = (u * k_StaffTiltCos + r * k_StaffTiltSin).normalized;
                var crown = head + u * k_StaffCrownAboveEyes + r * k_StaffCrownRight - f * k_StaffBehindEyes;
                var grip = crown - dir * k_StaffGripToCrown;
                // Short players: lift it so the butt stays off the floor.
                var butt = grip - dir * k_StaffGripToButt;
                var lift = Mathf.Max(0f, transform.position.y + k_StaffButtClearance - butt.y);
                grip += u * lift;
                reachPoint = crown + u * lift - dir * k_StaffReachBelowCrown;
                return new Pose(grip, Quaternion.LookRotation(dir, Vector3.ProjectOnPlane(-f, dir).normalized));
            }

            // The sword (and anything else) at the left hip: hilt forward and up, blade down and back, for a cross-draw.
            // With the hilt low (short or seated players) the blade swings further back so the point stays off the floor.
            var floor = transform.position.y;
            var hipY = Mathf.Max(head.y - k_SwordHipBelowEyes, floor + k_SwordHipAboveFloor);
            var handle = new Vector3(head.x, hipY, head.z) - r * k_SwordHipLeft + f * k_SwordHipForward;
            var down = Mathf.Clamp(Mathf.Min(k_SwordBladeDown, (hipY - floor - k_SwordPointClearance) / k_SwordGripToPoint), 0f, 1f);
            var blade = -u * down - f * Mathf.Sqrt(1f - down * down);
            reachPoint = handle;
            return new Pose(handle, Quaternion.LookRotation(Vector3.ProjectOnPlane(r, blade).normalized, blade));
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

        static IXRSelectInteractor FindGrabInteractor(Transform hand)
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

        // ------------------------------------------------------------------ the strip over the left hand
        void PlaceTray()
        {
            var head = Head();
            if (head == null || m_LeftHand == null)
                return;
            var pos = m_LeftHand.position + Vector3.up * k_AboveHand;
            var toTray = pos - head.position;
            if (toTray.sqrMagnitude < 0.0001f)
                return;
            // Text is read from its -Z side: face away from the head.
            m_Tray.SetPositionAndRotation(pos, Quaternion.LookRotation(toTray.normalized, Vector3.up));
        }

        void RefreshTray()
        {
            if (m_Tray == null)
                return;
            m_Tray.gameObject.SetActive(m_Items.Count > 0);
            var width = m_Order.Count * k_TileSize + (m_Order.Count - 1) * k_TileGap;
            var hints = new List<string>();
            for (var i = 0; i < m_Order.Count; ++i)
            {
                var id = m_Order[i];
                var item = m_Items[id];
                if (item.Tile == null)
                    item.Tile = CreateTile(id);
                item.Tile.Root.localPosition = new Vector3(-width * 0.5f + k_TileSize * 0.5f + i * (k_TileSize + k_TileGap), 0f, 0f);
                var state = item.Gear == null ? State.Holstered : item.State;
                var (where, action) = state switch
                {
                    State.Held => ("elinde", "yerine koy"),
                    State.Ready => ("elinde", "yerine koy"),
                    State.Loose => ("yerde", "geri çağır"),
                    _ => (PlaceName(id), "eline al")
                };
                item.Tile.Label.text = $"{DisplayName(id)}\n<size=60%>{where}\n<color=#FFD98A>{action}</color></size>";
                item.Tile.Back.sharedMaterial = state == State.Holstered ? m_StoredMaterial : m_OutMaterial;
                if (state == State.Holstered)
                    hints.Add(id == "staff" ? "asa: sağ omzunun üstüne uzan" : $"{DisplayName(id).ToLowerInvariant()}: sol kalçana uzan");
            }
            m_Hint.text = hints.Count > 0 ? string.Join(" · ", hints) + " ve kavra" : "geri koymak için yerine götür ve bırak";
        }

        Tile CreateTile(string id)
        {
            var go = new GameObject($"Tile ({id})");
            go.SetActive(false);   // colliders first, then the interactable picks them up when it wakes
            go.transform.SetParent(m_Tray, false);

            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Back";
            DestroyImmediate(back.GetComponent<Collider>());
            back.transform.SetParent(go.transform, false);
            back.transform.localScale = new Vector3(k_TileSize, k_TileSize * 0.8f, 0.008f);
            back.transform.localPosition = new Vector3(0f, 0f, 0.006f);

            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(k_TileSize, k_TileSize * 0.8f, 0.03f);
            var body = go.AddComponent<Rigidbody>();   // moves every frame with the hand
            body.isKinematic = true;
            body.useGravity = false;
            if (m_Body != null)
                Physics.IgnoreCollision(m_Body, box, true);

            var label = CreateText("Label", go.transform, Vector3.zero, 0.17f, new Vector2(k_TileSize, k_TileSize * 0.8f));
            var interactable = go.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(args => Toggle(id, args.interactorObject));
            go.SetActive(true);

            return new Tile { Root = go.transform, Label = label, Back = back.GetComponent<Renderer>() };
        }

        static TextMeshPro CreateText(string name, Transform parent, Vector3 localPosition, float fontSize, Vector2 size)
        {
            var text = new GameObject(name).AddComponent<TextMeshPro>();
            text.transform.SetParent(parent, false);
            text.transform.localPosition = localPosition;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = size;
            text.color = Color.white;
            return text;
        }

        static string DisplayName(string id) => id switch
        {
            "sword" => "Kılıç",
            "staff" => "Asa",
            _ => id
        };

        static string PlaceName(string id) => id == "staff" ? "sırtında" : "kalçanda";
    }

    /// <summary>Raised when a quest weapon is grabbed, so the inventory can keep it with the player.</summary>
    public static class QuestGearPickupEvents
    {
        public static event System.Action<QuestGearPickup> Grabbed;

        internal static void RaiseGrabbed(QuestGearPickup gear) => Grabbed?.Invoke(gear);
    }
}
