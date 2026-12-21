using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LightSouls.Combat;
using LightSouls.Dialogue;
using LightSouls.Interaction;
using LightSouls.Player;
using LightSouls.Quest;
using LightSouls.Spells;
using LightSouls.World;
using NUnit.Framework;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// Sword (<see cref="SwordDamage"/>) and fire staff (rune → <see cref="FireballSpellCaster"/> → <see cref="FireballProjectile"/>)
    /// with the real quest gear in WolfArena, reached like a player: courtyard (Hub) → village → the forest gate. The gear
    /// is carried in the <see cref="PlayerInventory"/> (sheathed on the body until a hand takes it).
    /// <para>
    /// The wolf is held still from its first frame (AI and NavMeshAgent off; <see cref="EnemyAI.TakeDamage"/> still works),
    /// so swings and shots have a fixed geometry and its bites never change the player's health during a test.
    /// </para>
    /// <para>
    /// Held-sword tests pin the frame time to half a physics step (<see cref="Time.captureDeltaTime"/>): XRI moves an
    /// Instantaneous grab in Update while <see cref="SwordDamage"/> measures blade speed per FixedUpdate, so every physics
    /// step has to see hand movement, as it does in VR (72–120 Hz frames, 50 Hz physics).
    /// </para>
    /// Tuning values (damage, swing speed, mana cost) are read from the live components, so designers can retune freely.
    /// Not covered (needs a headset or the XR Device Simulator): the trigger-press sampling in SpellGestureInput.Update.
    /// </summary>
    public sealed class SwordAndSpellMechanicsTests
    {
        const string k_Arena = "WolfArena";
        const float k_HandRadius = 0.1f;      // the starter rig's near-far interactor casts a 0.1 m sphere
        const float k_HandHeight = 1.1f;      // above the rig floor: chest height
        const float k_HandReach = 0.35f;      // in front of the body
        const float k_RuneSize = 0.4f;        // metres: an arm-sized rune
        const float k_RuneDepth = 0.45f;      // in front of the drawing frame (the projection ignores it)
        const float k_ThrowDistance = 1.5f;   // blade tip to the wolf's centre
        const float k_ClearAirHeight = 2.5f;  // above the rig, where nothing else can stop a fireball
        const float k_Tolerance = 1e-4f;
        const int k_SettleSteps = 10;
        const int k_QuietSteps = 25;          // half a second of physics
        const double k_ArenaSeconds = 20;     // the walk through the village plus the first wave's preparation time

        LogCapture m_Log;
        bool m_PreviousIgnoreFailingMessages;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            typeof(WolfQuestRun).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            WolfArenaProgress.SkipFight = false;   // these tests play the real forest fight
            m_PreviousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            m_Log = new LogCapture();
            // The real door uses a single-mode load; preserve the Unity Test Framework coroutine owner.
            UnityEngine.Object.DontDestroyOnLoad(GameObject.Find("Code-based tests runner"));
            Assert.That(SceneUtility.GetBuildIndexByScenePath("Assets/LightSouls/Scenes/Hub.unity"), Is.GreaterThanOrEqualTo(0));
            yield return Load("Hub");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            WolfArenaProgress.SkipFight = false;
            try
            {
                Time.captureDeltaTime = 0f;
                PlayModeTestUtility.DestroyAllLoaded<SceneTransitioner>();
                yield return null;
                var previous = SceneManager.GetActiveScene();
                PlayModeTestUtility.CreateFreshScene(nameof(SwordAndSpellMechanicsTests));
                yield return PlayModeTestUtility.UnloadScene(previous);
                typeof(WolfQuestRun).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            }
            finally
            {
                m_Log?.Dispose();
                LogAssert.ignoreFailingMessages = m_PreviousIgnoreFailingMessages;
            }
            if (m_Log != null)
                Assert.That(m_Log.Entries.Where(HeadsetlessLogPolicy.IsUnexpected), Is.Empty);
        }

        // ---------------------------------------------------------------- Sword

        [UnityTest]
        public IEnumerator HeldSwordFastSwingDamagesWolfOncePerSwing()
        {
            yield return EnterArenaWith("sword");
            UseSteadyFrames();
            var sword = Gear("sword").GetComponent<SwordDamage>();
            var grab = sword.GetComponent<XRGrabInteractable>();
            var wolf = Wolves().Single();
            var lane = SwingLaneFor(wolf, sword);
            var hand = CreateHand(lane.HandPosition(-lane.Clear), lane.HandRotation);
            yield return Grab(hand, grab);
            Assert.That(sword.GetComponent<Rigidbody>().isKinematic, Is.True,
                "XRI must drive the held (Instantaneous) sword as a kinematic body.");

            var health = wolf.CurrentHealth;
            var overlapFrames = 0;
            yield return Sweep(hand.transform, lane, -lane.Clear, lane.Clear, FastSwingSpeed(sword),
                () => overlapFrames += Overlaps(Blade(sword), Hitbox(wolf)) ? 1 : 0);
            yield return FixedSteps(k_SettleSteps);

            AssertFollowsHand(hand, grab);
            Assert.That(grab.isSelected, Is.True, "The test hand must keep holding the sword.");
            Assert.That(overlapFrames, Is.GreaterThan(4), "The blade must stay inside the wolf for several physics steps.");
            Assert.That(wolf.CurrentHealth, Is.EqualTo(Mathf.Max(0f, health - HitDamage(sword))).Within(k_Tolerance),
                "One fast swing through the wolf must deal exactly one hit.");
        }

        [UnityTest]
        public IEnumerator SlowSwingDoesNotDamageWolf()
        {
            yield return EnterArenaWith("sword");
            UseSteadyFrames();
            var sword = Gear("sword").GetComponent<SwordDamage>();
            var wolf = Wolves().Single();
            var lane = SwingLaneFor(wolf, sword);
            var hand = CreateHand(lane.HandPosition(-lane.Clear), lane.HandRotation);
            yield return Grab(hand, sword.GetComponent<XRGrabInteractable>());

            var health = wolf.CurrentHealth;
            var overlapFrames = 0;
            yield return Sweep(hand.transform, lane, -lane.Clear, lane.Clear, SlowSwingSpeed(sword),
                () => overlapFrames += Overlaps(Blade(sword), Hitbox(wolf)) ? 1 : 0);
            yield return FixedSteps(k_SettleSteps);

            Assert.That(overlapFrames, Is.GreaterThan(0), "The slow blade must actually pass through the wolf.");
            Assert.That(wolf.CurrentHealth, Is.EqualTo(health),
                "A swing slower than the sword's minimum swing speed must not damage the wolf.");
        }

        [UnityTest]
        public IEnumerator SecondSwingAfterPauseHitsAgain()
        {
            yield return EnterArenaWith("sword");
            UseSteadyFrames();
            var sword = Gear("sword").GetComponent<SwordDamage>();
            var wolf = Wolves().Single();
            var damage = HitDamage(sword);
            GiveHealthFor(wolf, 3, damage); // a wrong third hit must stay visible instead of being clamped by death
            var lane = SwingLaneFor(wolf, sword);
            var hand = CreateHand(lane.HandPosition(-lane.Clear), lane.HandRotation);
            yield return Grab(hand, sword.GetComponent<XRGrabInteractable>());

            var health = wolf.CurrentHealth;
            yield return Sweep(hand.transform, lane, -lane.Clear, lane.Clear, FastSwingSpeed(sword));
            yield return FixedSteps(k_SettleSteps); // the hand holds still: the swing ends
            Assert.That(wolf.CurrentHealth, Is.EqualTo(health - damage).Within(k_Tolerance), "The first swing must hit once.");

            yield return Sweep(hand.transform, lane, lane.Clear, -lane.Clear, FastSwingSpeed(sword));
            yield return FixedSteps(k_SettleSteps);
            Assert.That(wolf.CurrentHealth, Is.EqualTo(health - 2f * damage).Within(k_Tolerance),
                "A new swing after a pause must hit the same wolf again, exactly once.");
        }

        [UnityTest]
        public IEnumerator ThrownSwordDamagesWolf()
        {
            yield return EnterArenaWith("sword");
            var sword = Gear("sword").GetComponent<SwordDamage>();
            var body = sword.GetComponent<Rigidbody>();
            // Carried swords sit sheathed (kinematic, blade off); one let go away from the body is a loose physics body.
            yield return LetGoAwayFromBody(sword.GetComponent<XRGrabInteractable>());
            Assert.That(body.isKinematic, Is.False, "A sword that is not held must be a physics body.");
            var wolf = Wolves().Single();
            var toWolf = TowardWolf(wolf);
            var tip = Hitbox(wolf).bounds.center - toWolf * k_ThrowDistance;

            var health = wolf.CurrentHealth;
            body.useGravity = false; // a straight, repeatable flight
            sword.transform.SetPositionAndRotation(tip - toWolf * BladeReach(sword), Quaternion.FromToRotation(Vector3.up, toWolf));
            Physics.SyncTransforms();
            body.linearVelocity = toWolf * ThrowSpeed(sword);
            body.angularVelocity = Vector3.zero;

            yield return WaitFor(() => wolf.CurrentHealth < health, "The thrown sword did not damage the wolf.");
            yield return FixedSteps(k_QuietSteps);
            Assert.That(wolf.CurrentHealth, Is.EqualTo(Mathf.Max(0f, health - HitDamage(sword))).Within(k_Tolerance),
                "A thrown sword passing through the wolf must deal exactly one hit.");
        }

        [UnityTest]
        public IEnumerator SwordNeverDamagesWielder()
        {
            yield return EnterArenaWith("sword");
            UseSteadyFrames();
            var player = Find<PlayerStats>();
            var sword = Gear("sword").GetComponent<SwordDamage>();
            var wolf = Wolves().Single();
            var lane = SwingLaneFor(wolf, sword);
            // The wielder's body sits on the same lane just before the wolf: one swing grazes it, then cuts the wolf.
            var bodySide = -(lane.Clear + 0.6f);
            var body = AddBodyStandIn(player, lane.BladePoint(bodySide, BladeReach(sword) * 0.5f));
            var start = bodySide - 0.5f;
            var hand = CreateHand(lane.HandPosition(start), lane.HandRotation);
            yield return Grab(hand, sword.GetComponent<XRGrabInteractable>());

            var playerHealth = player.Health;
            var wolfHealth = wolf.CurrentHealth;
            var bodyFrames = 0;
            yield return Sweep(hand.transform, lane, start, lane.Clear, FastSwingSpeed(sword),
                () => bodyFrames += Overlaps(Blade(sword), body) ? 1 : 0);
            yield return FixedSteps(k_SettleSteps);

            Assert.That(bodyFrames, Is.GreaterThan(0), "The blade never crossed the wielder's stand-in body collider.");
            Assert.That(player.Health, Is.EqualTo(playerHealth), "The sword must never damage its wielder.");
            Assert.That(wolf.CurrentHealth, Is.EqualTo(Mathf.Max(0f, wolfHealth - HitDamage(sword))).Within(k_Tolerance),
                "After grazing the wielder, the same swing must still hit the wolf exactly once.");
        }

        // ---------------------------------------------------------------- Spell

        [UnityTest]
        public IEnumerator WorldSpaceRuneCastsFireballAndSpendsMana()
        {
            yield return EnterArenaWith("staff");
            var staff = Gear("staff");
            var recognizer = staff.GetComponent<UnistrokeRuneRecognizer>();
            var caster = staff.GetComponent<FireballSpellCaster>();
            var player = Find<PlayerStats>();
            var wolf = Wolves().Single();
            AimStaffAt(staff, wolf);
            var manaCost = ManaCost(caster);
            var mana = player.Mana;
            var health = wolf.CurrentHealth;
            Assert.That(mana, Is.GreaterThanOrEqualTo(manaCost), "The player must start with enough mana for one cast.");
            var similarity = -1f;
            var rejections = 0;
            recognizer.RuneAccepted += value => similarity = value;
            recognizer.RuneRejected += _ => rejections++;

            SubmitWorldStroke(recognizer, RuneExampleStrokes.Create(0));

            Assert.That(rejections, Is.Zero, "The world-space inverted triangle was rejected.");
            Assert.That(similarity, Is.GreaterThanOrEqualTo(recognizer.RequiredSimilarity), "RuneAccepted did not fire.");
            Assert.That(player.Mana, Is.EqualTo(mana - manaCost).Within(k_Tolerance), "One cast must spend exactly the mana cost.");
            Assert.That(Fireballs(), Has.Length.EqualTo(1), "One accepted rune must launch one fireball.");
            yield return WaitFor(() => wolf.CurrentHealth < health, "The fireball did not damage the wolf it was aimed at.");
            yield return FixedSteps(k_SettleSteps);
            Assert.That(wolf.CurrentHealth, Is.EqualTo(Mathf.Max(0f, health - FireballDamage(caster))).Within(k_Tolerance),
                "One fireball must deal exactly one hit.");
        }

        [UnityTest]
        public IEnumerator WrongRunesAreRejectedWithoutCastingOrSpendingMana()
        {
            yield return EnterArenaWith("staff");
            var staff = Gear("staff");
            var recognizer = staff.GetComponent<UnistrokeRuneRecognizer>();
            var player = Find<PlayerStats>();
            var wolf = Wolves().Single();
            AimStaffAt(staff, wolf);
            var attempts = recognizer.Attempts;
            Assert.That(attempts.ConsecutiveMistakes, Is.Zero, "A freshly spawned staff starts a new streak.");
            int accepted = 0, rejected = 0, mistakes = 0, questResets = 0;
            recognizer.RuneAccepted += _ => accepted++;
            recognizer.RuneRejected += _ => rejected++;
            attempts.OnMistake.AddListener(() => mistakes++);
            attempts.OnQuestReset.AddListener(() => questResets++);
            var health = wolf.CurrentHealth;

            var wrongRunes = new (string Name, Action Submit)[]
            {
                ("circle", () => AssertShapeMismatch(recognizer, 1)),
                ("square", () => AssertShapeMismatch(recognizer, 2)),
                ("upright triangle", () => AssertShapeMismatch(recognizer, 3)),
                ("world-space upright triangle", () => SubmitWorldStroke(recognizer, RuneExampleStrokes.Create(3))),
            };
            for (var i = 0; i < wrongRunes.Length; ++i)
            {
                var (name, submit) = wrongRunes[i];
                var mana = player.Mana;
                submit();
                var count = i + 1;
                Assert.That(rejected, Is.EqualTo(count), $"The {name} was not rejected.");
                Assert.That(accepted, Is.Zero, $"The {name} was accepted.");
                Assert.That(player.Mana, Is.EqualTo(mana), $"The {name} spent mana.");
                Assert.That(Fireballs(), Is.Empty, $"The {name} cast a fireball.");
                Assert.That(mistakes, Is.EqualTo(count), "OnMistake must fire on every mistake, including the Limit-th.");
                Assert.That(attempts.ConsecutiveMistakes, Is.EqualTo(count % RuneAttempts.Limit),
                    $"After {count} mistakes the streak must count up and restart at {RuneAttempts.Limit}.");
                Assert.That(questResets, Is.EqualTo(count / RuneAttempts.Limit),
                    "OnQuestReset must fire once per Limit consecutive mistakes.");
            }

            yield return FixedSteps(k_QuietSteps);
            Assert.That(Fireballs(), Is.Empty);
            Assert.That(wolf.CurrentHealth, Is.EqualTo(health), "Rejected runes must not harm the wolf.");
        }

        [UnityTest]
        public IEnumerator AcceptedRuneWithoutEnoughManaDoesNotCast()
        {
            yield return EnterArenaWith("staff");
            var staff = Gear("staff");
            var recognizer = staff.GetComponent<UnistrokeRuneRecognizer>();
            var player = Find<PlayerStats>();
            var wolf = Wolves().Single();
            AimStaffAt(staff, wolf);
            var manaCost = ManaCost(caster: staff.GetComponent<FireballSpellCaster>());
            Assert.That(manaCost, Is.GreaterThan(0f), "The staff has no mana gate to test.");
            Assert.That(player.TrySpendMana(player.Mana - manaCost * 0.5f), Is.True, "Could not drain the player's mana.");
            var mana = player.Mana;
            Assert.That(mana, Is.LessThan(manaCost));
            var health = wolf.CurrentHealth;
            var accepted = 0;
            recognizer.RuneAccepted += _ => accepted++;

            Assert.That(recognizer.Submit2D(RuneExampleStrokes.Create(0), out _, out _), Is.True, "The rune itself is valid.");

            Assert.That(accepted, Is.EqualTo(1));
            Assert.That(Fireballs(), Is.Empty, "A rune without enough mana must not launch a fireball.");
            Assert.That(player.Mana, Is.EqualTo(mana).And.GreaterThanOrEqualTo(0f), "A failed cast must not touch the mana.");
            yield return FixedSteps(k_QuietSteps);
            Assert.That(Fireballs(), Is.Empty);
            Assert.That(wolf.CurrentHealth, Is.EqualTo(health), "A failed cast must not harm the wolf.");
        }

        [UnityTest]
        public IEnumerator HeldStaffCastDoesNotHurtCaster()
        {
            yield return EnterArenaWith("staff");
            var staff = Gear("staff");
            var recognizer = staff.GetComponent<UnistrokeRuneRecognizer>();
            var player = Find<PlayerStats>();
            var wolf = Wolves().Single();
            var handPosition = player.transform.position + Vector3.up * k_HandHeight + TowardWolf(wolf) * k_HandReach;
            var hand = CreateHand(handPosition, Quaternion.LookRotation(Hitbox(wolf).bounds.center - handPosition));
            Assert.That(hand.GetComponentInParent<PlayerStats>(), Is.SameAs(player),
                "The test hand must sit in the player's rig like a real controller.");
            yield return Grab(hand, staff.GetComponent<XRGrabInteractable>());
            var playerHealth = player.Health;
            var wolfHealth = wolf.CurrentHealth;

            SubmitWorldStroke(recognizer, RuneExampleStrokes.Create(0));
            var fireball = Fireballs().Single();
            var spawn = fireball.transform.position;
            var steps = 0;
            var travelled = 0f;
            var deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (travelled <= 1f && Time.realtimeSinceStartupAsDouble < deadline)
            {
                yield return new WaitForFixedUpdate();
                if (fireball == null)
                    break;
                ++steps;
                travelled = Vector3.Distance(spawn, fireball.transform.position);
            }

            Assert.That(travelled, Is.GreaterThan(1f),
                $"The fireball was destroyed {travelled:F2} m from the staff tip after {steps} physics steps (staff, hand or rig hit?).");
            Assert.That(steps, Is.GreaterThanOrEqualTo(3), "The fireball must survive several physics steps.");
            yield return WaitFor(() => fireball == null, "The fireball neither hit anything nor expired.");
            Assert.That(player.Health, Is.EqualTo(playerHealth), "Casting from a held staff must not hurt the caster.");
            Assert.That(wolf.CurrentHealth, Is.LessThan(wolfHealth), "The fireball from the held staff must reach the wolf.");
        }

        [UnityTest]
        public IEnumerator FireballPassingThroughPlayerDoesNotHurtPlayer()
        {
            yield return EnterArenaWith("staff");
            var player = Find<PlayerStats>();
            var caster = Gear("staff").GetComponent<FireballSpellCaster>();
            var direction = TowardWolf(Wolves().Single());
            var body = AddBodyStandIn(player, player.transform.position + Vector3.up * k_ClearAirHeight);
            var target = body.bounds.center;
            var start = target - direction * 1.5f;
            var health = player.Health;

            var fireball = UnityEngine.Object.Instantiate(ProjectilePrefab(caster), start, Quaternion.LookRotation(direction));
            fireball.Launch(direction);
            var lastPosition = start;
            var deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (fireball != null && Time.realtimeSinceStartupAsDouble < deadline)
            {
                lastPosition = fireball.transform.position;
                yield return new WaitForFixedUpdate();
            }

            Assert.That(fireball == null, Is.True, "The fireball neither hit anything nor expired.");
            Assert.That(Vector3.Distance(lastPosition, target), Is.LessThan(0.75f),
                "The fireball must end on the player's stand-in body collider.");
            Assert.That(player.Health, Is.EqualTo(health),
                "A fireball crossing the player's own body must not hurt the player (SwordDamage excludes PlayerStats; FireballProjectile does not).");
        }

        // ---------------------------------------------------------------- Arena setup

        static IEnumerator Load(string sceneName)
        {
            var loading = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.That(loading, Is.Not.Null);
            yield return loading;
            yield return null;
        }

        /// <summary>
        /// Accepts the quest, takes one piece of gear, walks out of the courtyard and through the village's forest gate and
        /// waits for the first wave; the wolf is frozen at its spawn.
        /// </summary>
        static IEnumerator EnterArenaWith(string gearId)
        {
            FinishConversation();
            AcquireGear(gearId);
            MoveViewerInto(Find<SceneTransitionDoor>());   // the courtyard's only door leads to the village
            var deadline = Time.realtimeSinceStartupAsDouble + k_ArenaSeconds;
            var gateUsed = false;
            while (!(ArenaReady() && Wolves().Length > 0) && Time.realtimeSinceStartupAsDouble < deadline)
            {
                var active = SceneManager.GetActiveScene().name;
                if (!gateUsed && active == "AnaScene" && !SceneTransitioner.IsRunning)
                {
                    MoveViewerInto(DoorTo(k_Arena));
                    gateUsed = true;
                }
                if (active == k_Arena)
                    HoldWolvesStill(); // from the first frame, so the wolf stays at its spawn point
                yield return null;
            }
            Assert.That(ArenaReady(), Is.True, $"The door did not take the player to {k_Arena}.");
            HoldWolvesStill();
            Assert.That(Wolves(), Has.Length.EqualTo(1), "The first wave has a single wolf.");
            Assert.That(GearIds(), Is.EqualTo(new[] { gearId }));
        }

        static bool ArenaReady() => SceneManager.GetActiveScene().name == k_Arena && !SceneTransitioner.IsRunning;

        static SceneTransitionDoor DoorTo(string scene) =>
            PlayModeTestUtility.FindAllInScene<SceneTransitionDoor>(SceneManager.GetActiveScene()).Single(door => door.TargetScene == scene);

        static void HoldWolvesStill()
        {
            foreach (var wolf in Wolves())
            {
                wolf.enabled = false;
                var agent = wolf.GetComponentInChildren<NavMeshAgent>();
                if (agent != null)
                    agent.enabled = false;
            }
        }

        /// <summary>Raises a wolf's health so that <paramref name="hits"/> hits stay countable instead of being clamped by death.</summary>
        static void GiveHealthFor(EnemyAI wolf, int hits, float damage)
        {
            var needed = damage * (hits + 1);
            if (wolf.CurrentHealth > needed)
                return;
            SetSerialized(wolf, "maxHealth", needed);
            SetSerialized(wolf, "currentHealth", needed);
        }

        static void UseSteadyFrames() => Time.captureDeltaTime = Time.fixedDeltaTime * 0.5f;

        static IEnumerator FixedSteps(int count)
        {
            for (var i = 0; i < count; ++i)
                yield return new WaitForFixedUpdate();
        }

        static void MoveViewerInto(SceneTransitionDoor door) => Viewer().position = door.GetComponent<Collider>().bounds.center;
        static void MoveViewerToNpc() => Viewer().position = Find<NpcDialogue>().transform.position + Vector3.back;
        static Transform Viewer() => Find<XROrigin>().Camera.transform;
        static T Find<T>() where T : Component => PlayModeTestUtility.FindAllInScene<T>(SceneManager.GetActiveScene()).Single();
        static QuestGearPickup Gear(string id) =>
            PlayModeTestUtility.FindAllInScene<QuestGearPickup>(SceneManager.GetActiveScene()).Single(gear => gear.Id == id);
        static EnemyAI[] Wolves() => PlayModeTestUtility.FindAllInScene<EnemyAI>(SceneManager.GetActiveScene())
            .Where(wolf => !wolf.IsDead).ToArray();
        static string[] GearIds() => PlayModeTestUtility.FindAllInScene<QuestGearPickup>(SceneManager.GetActiveScene())
            .Select(gear => gear.Id).ToArray();
        // The body box, not one of the bone hit zones (BoneHitboxes) that follow the animation.
        static Collider Hitbox(EnemyAI wolf) =>
            wolf.GetComponentsInChildren<CapsuleCollider>().First(c => c.name != BoneHitboxes.HitboxName);

        /// <summary>Horizontal direction from the player to the wolf: the open ground the wolf runs across.</summary>
        static Vector3 TowardWolf(EnemyAI wolf)
        {
            var toWolf = Vector3.ProjectOnPlane(Hitbox(wolf).bounds.center - Find<PlayerStats>().transform.position, Vector3.up);
            return toWolf.sqrMagnitude > 0.01f ? toWolf.normalized : Vector3.forward;
        }

        static void FinishConversation()
        {
            MoveViewerToNpc();
            var npc = Find<NpcDialogue>();
            var panel = npc.GetComponentsInChildren<TMP_Text>(true).Single(text => text.name == "Dialogue Body").transform.parent.gameObject;
            var select = npc.GetComponent<XRSimpleInteractable>().selectEntered;
            select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeSelf, Is.True);
            for (var i = 0; i < 16 && panel.activeSelf; ++i)
                select.Invoke(new SelectEnterEventArgs());
            Assert.That(panel.activeSelf, Is.False);
        }

        static void AcquireGear(string id)
        {
            var gear = PlayModeTestUtility.FindAllInScene<QuestGearPickup>(SceneManager.GetActiveScene()).Single(pickup => pickup.Id == id);
            if (!WolfQuestRun.IsGearUnlocked(id))
                Find<HubQuestGiver>().GrantReward();   // the staff is the wolves' reward; these tests are about the weapon
            var hand = new GameObject("Test hand");
            hand.AddComponent<SphereCollider>().isTrigger = true;
            var interactor = hand.AddComponent<XRDirectInteractor>();
            var grab = (IXRSelectInteractable)gear.GetComponent<XRGrabInteractable>();
            Assert.That(interactor.interactionManager.IsRegistered(grab) &&
                interactor.interactionManager.IsSelectPossible(interactor, grab), Is.True, $"{id} must be selectable after acceptance.");
            interactor.StartManualInteraction(grab);
            Assert.That(grab.isSelected, Is.True);
            interactor.EndManualInteraction();
            UnityEngine.Object.Destroy(hand);
        }

        static IEnumerator WaitFor(Func<bool> condition, string failure)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Assert.That(condition(), Is.True, failure);
        }

        // ---------------------------------------------------------------- Hands and bodies

        /// <summary>A test controller: trigger sphere + direct interactor under the rig's Camera Offset, like a real controller.</summary>
        static XRDirectInteractor CreateHand(Vector3 position, Quaternion rotation)
        {
            var hand = new GameObject("Test hand");
            hand.transform.SetParent(Find<XROrigin>().CameraFloorOffsetObject.transform, false);
            hand.transform.SetPositionAndRotation(position, rotation);
            var trigger = hand.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = k_HandRadius;
            return hand.AddComponent<XRDirectInteractor>();
        }

        /// <summary>Puts the gear's grip on the hand, grabs it and keeps holding until the attach ease-in is over.</summary>
        static IEnumerator Grab(XRDirectInteractor hand, XRGrabInteractable gear)
        {
            MoveGripTo(gear, hand);
            var select = (IXRSelectInteractable)gear;
            Assert.That(hand.interactionManager.IsSelectPossible(hand, select), Is.True, $"{gear.name} must be selectable by the test hand.");
            hand.StartManualInteraction(select);
            Assert.That(gear.isSelected, Is.True);
            var settled = Time.time + gear.attachEaseInTime + 0.1f;
            while (Time.time < settled)
                yield return null;
            yield return FixedSteps(k_SettleSteps);
            AssertFollowsHand(hand, gear);
        }

        // Grabbing from the rack would make XRI ease the gear across the arena, possibly through the wolf.
        static void MoveGripTo(XRGrabInteractable gear, XRDirectInteractor hand)
        {
            var body = gear.transform;
            var grip = gear.GetAttachTransform(hand);
            var target = hand.GetAttachTransform(gear);
            var gripToBodyRotation = Quaternion.Inverse(grip.rotation) * body.rotation;
            var gripToBodyPosition = Quaternion.Inverse(grip.rotation) * (body.position - grip.position);
            body.SetPositionAndRotation(target.position + target.rotation * gripToBodyPosition, target.rotation * gripToBodyRotation);
            var rigidbody = gear.GetComponent<Rigidbody>();
            if (!rigidbody.isKinematic)
            {
                rigidbody.linearVelocity = Vector3.zero;
                rigidbody.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }

        /// <summary>Grabs the gear and lets go of it in front of the player, out of reach of its place on the body.</summary>
        static IEnumerator LetGoAwayFromBody(XRGrabInteractable gear)
        {
            var player = Find<PlayerStats>().transform;
            var hand = CreateHand(player.position + Vector3.up * k_HandHeight + player.forward * 1.2f, Quaternion.identity);
            yield return Grab(hand, gear);
            hand.EndManualInteraction();
            yield return null;   // the inventory decides on the next frame: away from its place, it drops
            yield return null;
            UnityEngine.Object.Destroy(hand.gameObject);
        }

        static void AssertFollowsHand(XRDirectInteractor hand, XRGrabInteractable gear)
        {
            var gap = Vector3.Distance(gear.GetAttachTransform(hand).position, hand.GetAttachTransform(gear).position);
            Assert.That(gap, Is.LessThan(0.01f), $"{gear.name} does not follow the test hand ({gap:F3} m off).");
        }

        /// <summary>Test-only stand-in for a body collider of the player's rig (child of the PlayerStats object).</summary>
        static CapsuleCollider AddBodyStandIn(PlayerStats player, Vector3 position)
        {
            var body = new GameObject("Test body collider") { layer = player.gameObject.layer };
            body.transform.SetParent(player.transform, false);
            body.transform.position = position;
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.radius = 0.2f;
            capsule.height = 1.6f;
            Physics.SyncTransforms();
            return capsule;
        }

        static bool Overlaps(Collider a, Collider b) =>
            Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                b, b.transform.position, b.transform.rotation, out _, out _);

        // ---------------------------------------------------------------- Sword helpers

        static float HitDamage(SwordDamage sword) => Serialized<float>(sword, "damage");
        static float MinimumSwingSpeed(SwordDamage sword) => Serialized<float>(sword, "minimumSwingSpeed");
        static float FastSwingSpeed(SwordDamage sword) => Mathf.Max(4f, 2.5f * MinimumSwingSpeed(sword));
        static float SlowSwingSpeed(SwordDamage sword) => MinimumSwingSpeed(sword) / 3f;
        static float ThrowSpeed(SwordDamage sword) => Mathf.Max(6f, 4f * MinimumSwingSpeed(sword));
        static Collider Blade(SwordDamage sword) => Serialized<Collider>(sword, "hitCollider");

        /// <summary>Distance from the grip to the blade tip along the sword's up axis.</summary>
        static float BladeReach(SwordDamage sword)
        {
            var tip = Serialized<Transform>(sword, "bladeTip");
            Assert.That(tip != null, Is.True, "The sword has no blade tip to measure its reach.");
            return sword.transform.InverseTransformPoint(tip.position).y;
        }

        static SwingLane SwingLaneFor(EnemyAI wolf, SwordDamage sword)
        {
            var hitbox = Hitbox(wolf);
            var radius = Mathf.Max(hitbox.bounds.extents.x, hitbox.bounds.extents.z);
            var lane = new SwingLane(() => hitbox.bounds.center, TowardWolf(wolf), radius);
            Assert.That(BladeReach(sword), Is.GreaterThan(lane.Standoff), "From this lane the blade must reach past the wolf's centre.");
            return lane;
        }

        /// <summary>Moves the hand along the lane at <paramref name="speed"/> m/s, one frame at a time.</summary>
        static IEnumerator Sweep(Transform hand, SwingLane lane, float from, float to, float speed, Action eachFrame = null)
        {
            var direction = Mathf.Sign(to - from);
            for (var side = from; (to - side) * direction > 0f; side += direction * speed * Time.deltaTime)
            {
                hand.SetPositionAndRotation(lane.HandPosition(side), lane.HandRotation);
                yield return null;
                eachFrame?.Invoke();
            }
            hand.SetPositionAndRotation(lane.HandPosition(to), lane.HandRotation);
            yield return null;
            eachFrame?.Invoke();
        }

        /// <summary>
        /// A straight, horizontal slash past a target: the blade points along the reach into the target and the hand moves
        /// sideways. The hand (and handle) stay outside the target, so only the blade cuts. Re-reads the target every step.
        /// </summary>
        readonly struct SwingLane
        {
            const float k_HandClearance = 0.15f;
            const float k_SideClearance = 0.3f;

            readonly Func<Vector3> m_TargetCentre;
            readonly Vector3 m_Reach;
            readonly Vector3 m_Side;

            public SwingLane(Func<Vector3> targetCentre, Vector3 reach, float targetRadius)
            {
                m_TargetCentre = targetCentre;
                m_Reach = reach;
                m_Side = Vector3.Cross(Vector3.up, reach).normalized;
                Standoff = targetRadius + k_HandClearance;
                Clear = targetRadius + k_SideClearance;
            }

            /// <summary>Hand distance from the target centre along the reach.</summary>
            public float Standoff { get; }

            /// <summary>Sideways offset at which the blade is clear of the target.</summary>
            public float Clear { get; }

            /// <summary>Blade (sword up) along the reach, edge first along the swing.</summary>
            public Quaternion HandRotation => Quaternion.LookRotation(m_Side, m_Reach);

            public Vector3 HandPosition(float side) => m_TargetCentre() - m_Reach * Standoff + m_Side * side;

            public Vector3 BladePoint(float side, float alongBlade) => HandPosition(side) + m_Reach * alongBlade;
        }

        // ---------------------------------------------------------------- Spell helpers

        static FireballProjectile[] Fireballs() =>
            PlayModeTestUtility.FindAllInScene<FireballProjectile>(SceneManager.GetActiveScene()).ToArray();

        static float ManaCost(FireballSpellCaster caster)
        {
            Assert.That(Serialized<bool>(caster, "usePlayerMana"), Is.True, "The quest staff is expected to spend the player's mana.");
            return Serialized<float>(caster, "manaCost");
        }

        static FireballProjectile ProjectilePrefab(FireballSpellCaster caster) => Serialized<FireballProjectile>(caster, "projectilePrefab");
        static float FireballDamage(FireballSpellCaster caster) => Serialized<float>(ProjectilePrefab(caster), "damage");

        /// <summary>Aims the (unheld) staff at the wolf from the player's side, two metres away.</summary>
        static void AimStaffAt(QuestGearPickup staff, EnemyAI wolf)
        {
            var toWolf = TowardWolf(wolf);
            staff.transform.SetPositionAndRotation(Hitbox(wolf).bounds.center - toWolf * 2f, Quaternion.LookRotation(toWolf));
            Physics.SyncTransforms();
        }

        static void AssertShapeMismatch(UnistrokeRuneRecognizer recognizer, int kind)
        {
            Assert.That(recognizer.Submit2D(RuneExampleStrokes.Create(kind), out var similarity, out var reason), Is.False,
                $"Example stroke {kind} was accepted (similarity {similarity:F2}).");
            Assert.That(reason, Is.EqualTo(UnistrokeRuneRecognizer.Rejection.ShapeMismatch));
        }

        /// <summary>Sends a stroke through the real 3D path SpellGestureInput uses (private HandleGestureCompleted).</summary>
        static void SubmitWorldStroke(UnistrokeRuneRecognizer recognizer, IReadOnlyList<Vector2> stroke)
        {
            var handler = typeof(UnistrokeRuneRecognizer).GetMethod("HandleGestureCompleted", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(handler, Is.Not.Null, "UnistrokeRuneRecognizer.HandleGestureCompleted no longer exists; update the test.");
            handler.Invoke(recognizer, new object[] { WorldStroke(recognizer, stroke) });
        }

        /// <summary>Lays a 2D stroke into the world on the plane the recognizer projects onto.</summary>
        static Vector3[] WorldStroke(UnistrokeRuneRecognizer recognizer, IReadOnlyList<Vector2> stroke)
        {
            var frame = DrawingFrame(recognizer);
            if (frame != null)
                return stroke.Select(point => frame.TransformPoint(new Vector3(point.x * k_RuneSize, point.y * k_RuneSize, k_RuneDepth))).ToArray();

            // Best-fit fallback: any vertical plane works, the recognizer takes world up as the rune's up.
            var anchor = recognizer.transform.position + Vector3.up;
            return stroke.Select(point => anchor + Vector3.right * (point.x * k_RuneSize) + Vector3.up * (point.y * k_RuneSize)).ToArray();
        }

        /// <summary>The frame UnistrokeRuneRecognizer projects onto (same rules as TryProjectGesture); null means best-fit plane.</summary>
        static Transform DrawingFrame(UnistrokeRuneRecognizer recognizer)
        {
            var frame = Serialized<Transform>(recognizer, "projectionFrame");
            if (frame == null && Serialized<bool>(recognizer, "useMainCameraFrame") && Camera.main != null)
                frame = Camera.main.transform;
            return frame;
        }

        // ---------------------------------------------------------------- Reflection

        static FieldInfo SerializedField(object owner, string field)
        {
            var info = owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(info, Is.Not.Null, $"{owner.GetType().Name}.{field} no longer exists; update the test.");
            return info;
        }

        static T Serialized<T>(object owner, string field) => (T)SerializedField(owner, field).GetValue(owner);

        static void SetSerialized(object owner, string field, object value) => SerializedField(owner, field).SetValue(owner, value);
    }
}
