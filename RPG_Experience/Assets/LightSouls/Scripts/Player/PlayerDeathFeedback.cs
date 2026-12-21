using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.Player
{
    /// <summary>
    /// Makes the player's death unmistakable: the view washes red and darkens, and "Öldün" appears in front of the eyes
    /// while the level restarts (the arena and the mine reload the scene). Nothing moves the camera, so it stays
    /// comfortable in VR. Added to every PlayerStats when a scene loads.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDeathFeedback : MonoBehaviour
    {
        const float k_FadeSeconds = 1.6f;
        const float k_OverlayDistance = 0.2f;
        const float k_TextDistance = 1.4f;

        PlayerStats m_Stats;
        Material m_OverlayMaterial;
        Transform m_Overlay;
        TextMeshPro m_Text;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AddToAll();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToAll();

        static void AddToAll()
        {
            foreach (var stats in FindObjectsByType<PlayerStats>(FindObjectsSortMode.None))
                if (stats.GetComponent<PlayerDeathFeedback>() == null)
                    stats.gameObject.AddComponent<PlayerDeathFeedback>();
        }

        void Awake() => m_Stats = GetComponent<PlayerStats>();

        void OnEnable()
        {
            if (m_Stats != null)
                m_Stats.Died.AddListener(OnDied);
        }

        void OnDisable()
        {
            if (m_Stats != null)
                m_Stats.Died.RemoveListener(OnDied);
        }

        void OnDestroy() => Clear();

        // Revived in place (no scene reload): take the overlay away again.
        void Update()
        {
            if (m_Overlay != null && m_Stats != null && !m_Stats.IsDead)
            {
                StopAllCoroutines();
                Clear();
            }
        }

        void Clear()
        {
            if (m_Overlay != null)
                Destroy(m_Overlay.gameObject);
            if (m_Text != null)
                Destroy(m_Text.gameObject);
            if (m_OverlayMaterial != null)
                Destroy(m_OverlayMaterial);
            m_Overlay = null;
            m_Text = null;
            m_OverlayMaterial = null;
        }

        void OnDied()
        {
            var camera = Camera.main;
            if (camera != null && m_Overlay == null)
                StartCoroutine(Play(camera.transform));
        }

        IEnumerator Play(Transform head)
        {
            // A big quad just in front of the eyes, tinted over time (unlit, drawn after the world).
            m_Overlay = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            m_Overlay.name = "Death Overlay";
            Destroy(m_Overlay.GetComponent<Collider>());
            m_Overlay.SetParent(head, false);
            m_Overlay.localPosition = new Vector3(0f, 0f, k_OverlayDistance);
            m_Overlay.localScale = new Vector3(2f, 2f, 1f);
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            m_OverlayMaterial = new Material(shader) { renderQueue = 3990, color = Color.clear };
            var overlayRenderer = m_Overlay.GetComponent<MeshRenderer>();
            overlayRenderer.sharedMaterial = m_OverlayMaterial;
            overlayRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var text = new GameObject("Death Text").AddComponent<TextMeshPro>();
            text.transform.SetParent(head, false);
            text.transform.localPosition = new Vector3(0f, 0.05f, k_TextDistance);
            text.text = "ÖLDÜN";   // then PlayerRescue fades to black and tells how Usta saved the player
            text.fontSize = 2.2f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(2.4f, 1f);
            text.color = new Color(1f, 0.85f, 0.8f, 0f);
            text.outlineWidth = 0.15f;
            text.outlineColor = new Color32(30, 0, 0, 255);
            var textRenderer = text.GetComponent<MeshRenderer>();
            textRenderer.sortingOrder = 10;
            text.fontMaterial.renderQueue = 4000;   // over the overlay
            m_Text = text;

            var red = new Color(0.55f, 0.02f, 0.02f, 0.55f);
            var dark = new Color(0.08f, 0f, 0f, 0.88f);
            for (float t = 0f; t < k_FadeSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / k_FadeSeconds;
                m_OverlayMaterial.color = k < 0.25f
                    ? Color.Lerp(Color.clear, red, k / 0.25f)
                    : Color.Lerp(red, dark, (k - 0.25f) / 0.75f);
                var c = text.color;
                c.a = Mathf.Clamp01((k - 0.2f) / 0.4f);
                text.color = c;
                yield return null;
            }
            m_OverlayMaterial.color = dark;
            text.color = new Color(1f, 0.85f, 0.8f, 1f);
        }
    }
}
