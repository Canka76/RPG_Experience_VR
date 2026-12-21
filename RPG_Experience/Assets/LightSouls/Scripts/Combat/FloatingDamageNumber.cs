using TMPro;
using UnityEngine;

namespace LightSouls.Combat
{
    /// <summary>A damage number that pops out of a hit enemy, rises, faces the player and fades away.</summary>
    [DisallowMultipleComponent]
    public sealed class FloatingDamageNumber : MonoBehaviour
    {
        const float k_Lifetime = 0.9f;
        const float k_Rise = 0.45f;
        const float k_PopTime = 0.12f;

        TextMeshPro m_Text;
        Vector3 m_Start;
        Vector3 m_Drift;
        Color m_Color;
        float m_Born;

        /// <summary>Spawns a number at a world point. A lethal hit shows larger and in a hotter colour.</summary>
        public static void Spawn(Vector3 position, float amount, bool lethal)
        {
            var go = new GameObject("Damage Number");
            var number = go.AddComponent<FloatingDamageNumber>();
            number.m_Text = go.AddComponent<TextMeshPro>();
            number.m_Text.text = Mathf.Max(1, Mathf.RoundToInt(amount)).ToString();
            number.m_Text.fontSize = lethal ? 3.2f : 2.4f;
            number.m_Text.fontStyle = FontStyles.Bold;
            number.m_Text.alignment = TextAlignmentOptions.Center;
            number.m_Text.rectTransform.sizeDelta = new Vector2(1.2f, 0.5f);
            number.m_Text.outlineWidth = 0.2f;
            number.m_Text.outlineColor = new Color32(40, 10, 5, 255);
            number.m_Color = lethal ? new Color(1f, 0.35f, 0.2f) : new Color(1f, 0.92f, 0.55f);
            number.m_Text.color = number.m_Color;

            var side = Random.insideUnitCircle * 0.12f;
            number.m_Start = position + new Vector3(side.x, 0f, side.y);
            number.m_Drift = new Vector3(side.x, 0f, side.y) * 0.8f;
            number.m_Born = Time.time;
            go.transform.position = number.m_Start;
        }

        void LateUpdate()
        {
            float age = Time.time - m_Born;
            if (age >= k_Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            float p = age / k_Lifetime;
            float rise = 1f - (1f - p) * (1f - p);
            transform.position = m_Start + Vector3.up * (k_Rise * rise) + m_Drift * p;

            float pop = age < k_PopTime ? Mathf.Lerp(1.6f, 1f, age / k_PopTime) : 1f;
            transform.localScale = Vector3.one * pop;

            var color = m_Color;
            color.a = p < 0.6f ? 1f : Mathf.InverseLerp(1f, 0.6f, p);
            m_Text.color = color;

            var camera = Camera.main;
            if (camera != null)
            {
                var away = transform.position - camera.transform.position;
                if (away.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            }
        }
    }
}
