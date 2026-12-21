// Assets/Editor/BaslangicKoyuImporter.cs
// 1) Baslangic_Koyu.fbx import / reimport edilirken otomatik calisir.
// 2) Ya da sahnedeki koyu secip:  Tools > Baslangic Koyu > Sahnedeki Koyu Kur
//  COL_*   -> MeshCollider, gorunmez (cit, duvar, cesme, agac govdesi...)
//  Ground  -> MeshCollider (zemin)
//  Exit_*  -> trigger BoxCollider (Orman / Zindan gecisi)
//  LIGHT_rrggbb_iX_rY -> Point Light
using UnityEngine;
using UnityEditor;
using System.Globalization;

public class BaslangicKoyuImporter : AssetPostprocessor
{
    bool IsVillage => assetPath.Contains("Baslangic_Koyu");

    void OnPreprocessModel()
    {
        if (!IsVillage) return;
        var mi = (ModelImporter)assetImporter;
        mi.importLights = false;
        mi.importCameras = false;
        mi.addCollider = false;
    }

    void OnPostprocessModel(GameObject root)
    {
        if (!IsVillage) return;
        Setup(root, true);
    }

    // Cam dallari: alpha clip + cift yuz. Fener/kor/kristal/iksir: emission.
    void OnPostprocessMaterial(Material m)
    {
        if (!IsVillage) return;
        LightSouls.EditorTools.VillageMaterialRules.ApplySpecialRules(m);
    }

    [MenuItem("Tools/Baslangic Koyu/Sahnedeki Koyu Kur")]
    static void SetupSelected()
    {
        var root = Selection.activeGameObject;
        if (root == null) { EditorUtility.DisplayDialog("Baslangic Koyu", "Hierarchy'de koyun kok objesini sec.", "Tamam"); return; }
        Undo.RegisterFullObjectHierarchyUndo(root, "Baslangic Koyu Kur");
        int n = Setup(root, false);
        Debug.Log($"Baslangic Koyu: {n} obje kuruldu.");
    }

    static int Setup(GameObject root, bool destroy)
    {
        int count = 0;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            var go = t.gameObject;
            if (n.StartsWith("COL_"))
            {
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null && go.GetComponent<MeshCollider>() == null)
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) { if (destroy) Object.DestroyImmediate(mr); else mr.enabled = false; }
                go.isStatic = true; count++;
            }
            else if (n == "Ground" || n.StartsWith("Ground."))
            {
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null && go.GetComponent<MeshCollider>() == null)
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                count++;
            }
            else if (n.StartsWith("Exit_"))
            {
                // Unity'nin "sahte null"u ?? ile calismaz; TryGetComponent kullan.
                if (!go.TryGetComponent<BoxCollider>(out var bc)) bc = go.AddComponent<BoxCollider>();
                bc.isTrigger = true; bc.size = new Vector3(3f, 3f, 2f); count++;
            }
            else if (n.StartsWith("LIGHT_"))
            {
                var p = n.Split('_');
                if (!go.TryGetComponent<Light>(out var l)) l = go.AddComponent<Light>();
                l.type = LightType.Point; l.shadows = LightShadows.None;
                if (p.Length > 1 && ColorUtility.TryParseHtmlString("#" + p[1], out var c)) l.color = c;
                if (p.Length > 2) l.intensity = Num(p[2], 1f);
                if (p.Length > 3) l.range = Num(p[3], 6f);
                count++;
            }
        }
        return count;
    }

    // "i2.78" / "r9.8" / "r9.8 1" -> sayi
    static float Num(string s, float d)
    {
        string digits = "";
        foreach (char ch in s.Substring(1)) { if (char.IsDigit(ch) || ch == '.') digits += ch; else break; }
        return float.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
    }
}
