using System.Collections;
using System.Linq;
using LightSouls.Player;
using LightSouls.Potions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.Tests.PlayMode
{
    /// <summary>
    /// K12.6 – Potion flow in a running scene (checklist section 5, without the hand gesture): drinking a bottle
    /// restores exactly what its <see cref="PotionDefinition"/> says, only once, and <see cref="SpentPotionDespawner"/>
    /// hides the empty bottle and destroys it after its delay.
    /// <para>
    /// The prefab tests use <c>HealthPotion.prefab</c> / <c>ManaPotion.prefab</c> and are ignored until
    /// "LightSouls/Potions/Create Potion Assets" has generated them. A bottle built in code covers the same
    /// consume → despawn chain in the meantime.
    /// </para>
    /// </summary>
    public class PotionFlowTests
    {
        const string k_HealthPotionPrefabPath = "Assets/LightSouls/Prefabs/Potions/HealthPotion.prefab";
        const string k_ManaPotionPrefabPath = "Assets/LightSouls/Prefabs/Potions/ManaPotion.prefab";
        const string k_CreatePotionsHint = "Generate it with 'LightSouls/Potions/Create Potion Assets'.";

        const float k_MaxHealth = 100f;
        const float k_MaxMana = 100f;
        const float k_StartHealth = 50f;
        const float k_StartMana = 20f;
        const float k_RuntimeRestoreAmount = 25f;

        // Extra time on top of the despawner's delay before the bottle must be gone.
        const float k_DestroyGraceSeconds = 1f;

        // Used when the delay cannot be read (outside the Editor): generous upper bound.
        const float k_FallbackDestroyTimeoutSeconds = 5f;

        const float k_Tolerance = 0.001f;

        static readonly Vector3 s_BottleSpawnPosition = new Vector3(0f, 1f, 0f);

        Scene m_Scene;
        PlayerStats m_Player;
        PotionDefinition m_RuntimeDefinition;
        RestoreHealthEffect m_RuntimeEffect;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_Scene = PlayModeTestUtility.CreateFreshScene(nameof(PotionFlowTests));

            // Created explicitly so XRI does not auto-create one somewhere else.
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";

            // No StatRegeneration: the stats must only change through the potion.
            m_Player = new GameObject("Player").AddComponent<PlayerStats>();
            m_Player.Configure(k_MaxHealth, k_MaxMana, k_StartHealth, k_StartMana);

            yield return null; // Start
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return PlayModeTestUtility.UnloadScene(m_Scene);
            m_Scene = default;
            m_Player = null;

            if (m_RuntimeDefinition != null)
                Object.Destroy(m_RuntimeDefinition);

            if (m_RuntimeEffect != null)
                Object.Destroy(m_RuntimeEffect);

            m_RuntimeDefinition = null;
            m_RuntimeEffect = null;
        }

        [UnityTest]
        public IEnumerator HealthPotionPrefab_RestoresHealthOnceAndDespawns()
        {
            var prefab = PlayModeTestUtility.LoadAssetOrIgnore<GameObject>(k_HealthPotionPrefabPath, k_CreatePotionsHint);
            var bottle = SpawnBottle(prefab);
            Assert.Greater(TotalHealthRestored(bottle.Definition), 0f, "The health potion restores no health.");

            yield return DrinkOnceAndExpectDespawn(bottle);
        }

        [UnityTest]
        public IEnumerator ManaPotionPrefab_RestoresManaOnceAndDespawns()
        {
            var prefab = PlayModeTestUtility.LoadAssetOrIgnore<GameObject>(k_ManaPotionPrefabPath, k_CreatePotionsHint);
            var bottle = SpawnBottle(prefab);
            Assert.Greater(TotalManaRestored(bottle.Definition), 0f, "The mana potion restores no mana.");

            yield return DrinkOnceAndExpectDespawn(bottle);
        }

        [UnityTest]
        public IEnumerator RuntimeBuiltBottle_RestoresHealthOnceAndDespawns()
        {
            var bottle = BuildBottleInCode();

            yield return DrinkOnceAndExpectDespawn(bottle);
        }

        /// <summary>
        /// Drinks <paramref name="bottle"/> twice and checks: stats rise by the definition's amounts (clamped),
        /// the second drink does nothing, the bottle is hidden right away and destroyed after the despawn delay.
        /// </summary>
        IEnumerator DrinkOnceAndExpectDespawn(PotionBottle bottle)
        {
            yield return null; // Awake/OnEnable/Start of the bottle's components
            Assert.IsTrue(bottle.Definition != null, $"'{bottle.name}' has no PotionDefinition.");
            Assert.IsTrue(bottle.TryGetComponent<SpentPotionDespawner>(out var despawner), $"'{bottle.name}' has no SpentPotionDespawner.");

            var expectedHealth = Mathf.Min(m_Player.MaxHealth, m_Player.Health + TotalHealthRestored(bottle.Definition));
            var expectedMana = Mathf.Min(m_Player.MaxMana, m_Player.Mana + TotalManaRestored(bottle.Definition));

            Assert.IsTrue(bottle.Consume(m_Player.gameObject), "First drink was refused.");
            Assert.AreEqual(expectedHealth, m_Player.Health, k_Tolerance, "Health after drinking.");
            Assert.AreEqual(expectedMana, m_Player.Mana, k_Tolerance, "Mana after drinking.");
            Assert.IsTrue(bottle.IsSpent);

            Assert.IsFalse(bottle.Consume(m_Player.gameObject), "A spent bottle was drunk again.");
            Assert.AreEqual(expectedHealth, m_Player.Health, k_Tolerance, "Second drink changed health.");
            Assert.AreEqual(expectedMana, m_Player.Mana, k_Tolerance, "Second drink changed mana.");

            yield return null; // SpentPotionDespawner reacted in LateUpdate of the drink frame
            var bottleObject = bottle.gameObject;
            Assert.IsTrue(bottleObject != null, "The bottle was destroyed immediately; it should outlive the despawn delay.");
            AssertHiddenAndUngrabbable(bottleObject);

            yield return PlayModeTestUtility.WaitUntilOrTimeout(() => bottleObject == null, DestroyTimeout(despawner));
            Assert.IsTrue(bottleObject == null, "The spent bottle was not destroyed after the despawn delay.");
        }

        PotionBottle SpawnBottle(GameObject prefab)
        {
            var instance = Object.Instantiate(prefab, s_BottleSpawnPosition, Quaternion.identity);
            Assert.IsTrue(instance.TryGetComponent<PotionBottle>(out var bottle), $"'{prefab.name}' has no PotionBottle.");
            return bottle;
        }

        /// <summary>The minimum a drinkable bottle needs, added in RequireComponent order (the interactable is abstract there).</summary>
        PotionBottle BuildBottleInCode()
        {
            m_RuntimeEffect = ScriptableObject.CreateInstance<RestoreHealthEffect>();
            m_RuntimeEffect.Amount = k_RuntimeRestoreAmount;
            m_RuntimeDefinition = ScriptableObject.CreateInstance<PotionDefinition>();
            m_RuntimeDefinition.Configure("Test Health Potion", Color.red, m_RuntimeEffect);

            var bottleObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // renderer + collider to hide
            bottleObject.name = "Runtime Potion";
            bottleObject.transform.position = s_BottleSpawnPosition;

            var body = bottleObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            bottleObject.AddComponent<XRGrabInteractable>();

            var bottle = bottleObject.AddComponent<PotionBottle>();
            bottle.Definition = m_RuntimeDefinition;
            bottleObject.AddComponent<SpentPotionDespawner>();
            return bottle;
        }

        static void AssertHiddenAndUngrabbable(GameObject bottleObject)
        {
            foreach (var bottleRenderer in bottleObject.GetComponentsInChildren<Renderer>())
                Assert.IsFalse(bottleRenderer.enabled, $"Renderer '{bottleRenderer.name}' of the spent bottle is still visible.");

            foreach (var bottleCollider in bottleObject.GetComponentsInChildren<Collider>())
                Assert.IsFalse(bottleCollider.enabled, $"Collider '{bottleCollider.name}' of the spent bottle is still enabled.");

            Assert.IsTrue(bottleObject.TryGetComponent<XRBaseInteractable>(out var interactable));
            Assert.IsFalse(interactable.enabled, "The spent bottle can still be grabbed.");

            if (bottleObject.TryGetComponent<Rigidbody>(out var body))
                Assert.IsTrue(body.isKinematic, "The spent bottle's Rigidbody should be frozen.");
        }

        static float TotalHealthRestored(PotionDefinition definition) =>
            definition == null ? 0f : definition.Effects.OfType<RestoreHealthEffect>().Sum(effect => effect.Amount);

        static float TotalManaRestored(PotionDefinition definition) =>
            definition == null ? 0f : definition.Effects.OfType<RestoreManaEffect>().Sum(effect => effect.Amount);

        static float DestroyTimeout(SpentPotionDespawner despawner)
        {
#if UNITY_EDITOR
            // m_DestroyDelay is private; read it the way the Inspector does instead of hardcoding 0.5 s.
            var delay = new UnityEditor.SerializedObject(despawner).FindProperty("m_DestroyDelay");
            Assert.IsNotNull(delay, "SpentPotionDespawner.m_DestroyDelay was renamed; update this test.");
            return delay.floatValue + k_DestroyGraceSeconds;
#else
            return k_FallbackDestroyTimeoutSeconds;
#endif
        }
    }
}
