using LightSouls.Interaction;
using LightSouls.Quest;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K1.5 – Menu "LightSouls/Quest/Create Quest Scroll": creates the sample quest asset (if missing) and
    /// (re)builds the placeholder quest scroll prefab from primitives and world-space TextMeshPro texts. The sheet and
    /// handle use the ambientCG parchment / dark wood materials (<see cref="ThirdPartyArt"/>) when they have been generated.
    /// </summary>
    public static class QuestScrollMenu
    {
        const string k_MenuPath = "LightSouls/Quest/Create Quest Scroll";
        const string k_QuestPath = "Assets/LightSouls/Data/Quests/Quest_FirstTrial.asset";
        const string k_PrefabPath = "Assets/LightSouls/Prefabs/Quest/QuestScroll.prefab";

        // Sample quest text (game language is Turkish).
        const string k_SampleTitle = "İlk Sınav";
        const string k_SampleDescription =
            "Zindana inmeden önce atölyedeki hazırlığını tamamla. Asanı kuşan, gücünü topla ve karanlığa ışık taşı.";
        static readonly string[] s_SampleObjectives = { "Asayı al", "Can iksirini iç", "Zindana gir" };

        // Placeholder dimensions in metres, sized for reading at ~40 cm.
        const float k_HandleLength = 0.36f;
        const float k_HandleDiameter = 0.03f;
        const float k_PaperWidth = 0.30f;
        const float k_PaperHeight = 0.40f;
        const float k_PaperThickness = 0.002f;
        const float k_TextMargin = 0.02f;
        const float k_TextOffset = 0.0025f; // in front of the paper (toward -Z, the reader)
        const float k_TitleHeight = 0.065f;
        const float k_TitleFontSize = 0.31f; // TextMeshPro (3D): font size 1 ≈ 0.1 m em height
        const float k_TitleCharacterSpacing = 4f;
        const float k_TitleWordSpacing = 18f;
        const float k_BodyFontSize = 0.15f;
        const float k_BodyMinFontSize = 0.09f;
        const float k_ScrollMass = 0.2f;

        static readonly Color s_ParchmentColor = new Color(0.93f, 0.86f, 0.68f);
        static readonly Color s_WoodColor = new Color(0.36f, 0.22f, 0.12f);
        static readonly Color s_InkColor = new Color(0.18f, 0.11f, 0.05f);

        [MenuItem(k_MenuPath)]
        static void CreateQuestScroll()
        {
            var quest = GetOrCreateSampleQuest();
            var root = BuildScroll(quest);
            var prefab = EditorAssetUtility.SaveAsPrefab(root, k_PrefabPath);

            if (prefab != null)
                Debug.Log($"[LightSouls] Quest scroll prefab saved to '{k_PrefabPath}' (quest: '{k_QuestPath}'). Drag it into the workshop scene.", prefab);
        }

        static QuestDefinition GetOrCreateSampleQuest()
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestDefinition>(k_QuestPath);
            if (quest != null)
                return quest; // Never overwrite text a designer may have edited.

            EditorAssetUtility.EnsureFolder(k_QuestPath.Substring(0, k_QuestPath.LastIndexOf('/')));
            quest = ScriptableObject.CreateInstance<QuestDefinition>();
            AssetDatabase.CreateAsset(quest, k_QuestPath);

            var serialized = new SerializedObject(quest);
            serialized.FindProperty("m_Title").stringValue = k_SampleTitle;
            serialized.FindProperty("m_Description").stringValue = k_SampleDescription;

            var objectives = serialized.FindProperty("m_Objectives");
            objectives.arraySize = s_SampleObjectives.Length;
            for (var i = 0; i < s_SampleObjectives.Length; i++)
                objectives.GetArrayElementAtIndex(i).stringValue = s_SampleObjectives[i];

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(quest);
            AssetDatabase.SaveAssets();
            return quest;
        }

        static GameObject BuildScroll(QuestDefinition quest)
        {
            // ambientCG parchment / dark wood once their URP materials exist (LightSouls/Art menu), else flat placeholders.
            var parchment = ThirdPartyArt.MaterialOrPlaceholder(ThirdPartyArt.ParchmentMaterialPath, "Placeholder_Parchment", s_ParchmentColor);
            var wood = ThirdPartyArt.MaterialOrPlaceholder(ThirdPartyArt.DarkWoodMaterialPath, "Placeholder_ScrollWood", s_WoodColor);

            // Root: physics + grab. Local axes: X = along the handle, -Y = paper hangs down, -Z = reader side.
            var root = new GameObject("QuestScroll");
            var body = root.AddComponent<Rigidbody>();
            body.mass = k_ScrollMass;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            var grab = root.AddComponent<XRGrabInteractable>();
            var attach = EditorAssetUtility.CreateEmpty("Attach", root.transform, Vector3.zero);
            grab.attachTransform = attach;

            root.AddComponent<GrabHaptics>();
            root.AddComponent<RespawnWhenLost>();

            // Handle: a cylinder lying along X (primitive cylinder is 2 units tall along Y at scale 1).
            EditorAssetUtility.CreatePart("Handle", PrimitiveType.Cylinder, root.transform, Vector3.zero,
                new Vector3(k_HandleDiameter, k_HandleLength * 0.5f, k_HandleDiameter), wood, keepCollider: true,
                localRotation: Quaternion.Euler(0f, 0f, 90f));

            // Paper pivot sits just under the handle; scaling its Y unrolls the paper downward.
            var paper = EditorAssetUtility.CreateEmpty("Paper", root.transform, new Vector3(0f, -k_HandleDiameter * 0.5f, 0f));
            EditorAssetUtility.CreatePart("Sheet", PrimitiveType.Cube, paper, new Vector3(0f, -k_PaperHeight * 0.5f, 0f),
                new Vector3(k_PaperWidth, k_PaperHeight, k_PaperThickness), parchment, keepCollider: true);

            var titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetBuilder.TitleFontAssetPath);
            var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetBuilder.BodyFontAssetPath);
            var titleStyle = titleFont != null ? FontStyles.Normal : FontStyles.Bold;

            var textWidth = k_PaperWidth - 2f * k_TextMargin;
            var titleCenterY = -k_TextMargin - k_TitleHeight * 0.5f;
            var title = CreateText("Title", paper, new Vector3(0f, titleCenterY, -k_TextOffset),
                new Vector2(textWidth, k_TitleHeight), k_TitleFontSize, TextAlignmentOptions.Center, titleStyle, titleFont);
            title.enableAutoSizing = true;
            title.fontSizeMin = k_BodyFontSize;
            title.fontSizeMax = k_TitleFontSize;
            title.characterSpacing = k_TitleCharacterSpacing;
            title.wordSpacing = k_TitleWordSpacing;

            var bodyTop = -k_TextMargin - k_TitleHeight - k_TextMargin * 0.5f;
            var bodyHeight = k_PaperHeight + bodyTop - k_TextMargin;
            var bodyText = CreateText("Body", paper, new Vector3(0f, bodyTop - bodyHeight * 0.5f, -k_TextOffset),
                new Vector2(textWidth, bodyHeight), k_BodyFontSize, TextAlignmentOptions.TopLeft, FontStyles.Normal, bodyFont);
            bodyText.enableAutoSizing = true;
            bodyText.fontSizeMin = k_BodyMinFontSize;
            bodyText.fontSizeMax = k_BodyFontSize;

            var view = root.AddComponent<QuestScrollView>();
            var viewSerialized = new SerializedObject(view);
            viewSerialized.FindProperty("m_Quest").objectReferenceValue = quest;
            viewSerialized.FindProperty("m_Paper").objectReferenceValue = paper;
            viewSerialized.FindProperty("m_TitleText").objectReferenceValue = title;
            viewSerialized.FindProperty("m_BodyText").objectReferenceValue = bodyText;
            viewSerialized.ApplyModifiedPropertiesWithoutUndo();
            view.Refresh(); // bake the quest text into the prefab so it previews in the Editor

            var scroll = root.AddComponent<QuestScroll>();
            var scrollSerialized = new SerializedObject(scroll);
            scrollSerialized.FindProperty("m_View").objectReferenceValue = view;
            scrollSerialized.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        static TextMeshPro CreateText(string name, Transform parent, Vector3 localPosition, Vector2 size,
            float fontSize, TextAlignmentOptions alignment, FontStyles style, TMP_FontAsset fontAsset = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<TextMeshPro>();
            if (fontAsset != null)
                text.font = fontAsset;
            else if (TMP_Settings.defaultFontAsset != null)
                text.font = TMP_Settings.defaultFontAsset;

            // Set the rect after AddComponent: TextMeshPro may apply its default container size on creation.
            text.rectTransform.localPosition = localPosition;
            text.rectTransform.sizeDelta = size;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.fontStyle = style;
            text.color = s_InkColor;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            return text;
        }
    }
}
