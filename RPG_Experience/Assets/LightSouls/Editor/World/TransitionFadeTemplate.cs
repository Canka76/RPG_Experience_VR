using UnityEditor;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 – The project's standard scene-change fade lives on the TransitionDoor prefab. Copies it into the
    /// <c>m_Fade</c> FadeSettings of another component (menu, ending), optionally with its own durations.
    /// </summary>
    public static class TransitionFadeTemplate
    {
        public const string DoorPrefab = "Assets/LightSouls/Prefabs/World/TransitionDoor.prefab";
        const string k_Property = "m_Fade";

        /// <summary>Copies the door's fade into <paramref name="target"/>'s <c>m_Fade</c>; durations below 0 keep the door's.</summary>
        public static void CopyInto(SerializedObject target, float fadeOutSeconds = -1f, float fadeInSeconds = -1f)
        {
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(DoorPrefab);
            var door = template != null ? template.GetComponent<LightSouls.World.SceneTransitionDoor>() : null;
            if (door != null)
                target.CopyFromSerializedProperty(new SerializedObject(door).FindProperty(k_Property));
            else
                Debug.LogWarning($"[Story] {DoorPrefab} missing: the default fade is used.");

            if (fadeOutSeconds >= 0f)
                target.FindProperty(k_Property + ".m_FadeOutDuration").floatValue = fadeOutSeconds;
            if (fadeInSeconds >= 0f)
                target.FindProperty(k_Property + ".m_FadeInDuration").floatValue = fadeInSeconds;
            target.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
