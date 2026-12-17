using LightSouls.Player;
using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    [CustomEditor(typeof(PlayerStats))]
    sealed class WristStatusTestControls : Editor
    {
        const string k_TestScenePath = "Assets/LightSouls/Scenes/WristStatusTest.unity";
        float m_TestHealth = 75f;
        float m_TestMana = 50f;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var stats = (PlayerStats)target;
            if (!EditorApplication.isPlaying || stats.gameObject.scene.path != k_TestScenePath)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Wrist Status Test Controls", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Current Health", $"{stats.Health:0.##} / {stats.MaxHealth:0.##}");
            EditorGUILayout.LabelField("Current Mana", $"{stats.Mana:0.##} / {stats.MaxMana:0.##}");

            m_TestHealth = EditorGUILayout.FloatField("Health to Apply", m_TestHealth);
            if (GUILayout.Button("Apply Health"))
                stats.Configure(stats.MaxHealth, stats.MaxMana, m_TestHealth, stats.Mana);

            m_TestMana = EditorGUILayout.FloatField("Mana to Apply", m_TestMana);
            if (GUILayout.Button("Apply Mana"))
                stats.Configure(stats.MaxHealth, stats.MaxMana, stats.Health, m_TestMana);
        }
    }
}
