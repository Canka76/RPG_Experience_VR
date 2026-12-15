using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LightSouls.Spells;

namespace LightSouls.EditorTools
{

public static class RuneSandboxTools
{
    public const string ScenePath = "Assets/_Project/Scenes/RuneDrawingSandbox.unity";

    [MenuItem("RPG Experience/Rün çizim sahnesini aç")]
    public static void Open()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(ScenePath)) CreateScene();
        else EditorSceneManager.OpenScene(ScenePath);
    }

    private static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Rune Drawing Sandbox").AddComponent<RuneDrawingSandbox>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
    }

    // Entry point for a real Unity compile, scene import and recognition smoke check.
    public static void CreateAndValidate()
    {
        ValidateLineGeometry();
        if (!File.Exists(ScenePath)) CreateScene();
        else EditorSceneManager.OpenScene(ScenePath);
        if (UnityEngine.Object.FindFirstObjectByType<RuneDrawingSandbox>() == null)
            throw new Exception("Sandbox scene has no drawing component.");

        var temporary = new GameObject("Recognition validation");
        try
        {
            var recognizer = temporary.AddComponent<UnistrokeRuneRecognizer>();
            Check(recognizer, "triangle", RuneExampleStrokes.Create(0), true);
            var reverse = RuneExampleStrokes.Create(0);
            reverse.Reverse();
            Check(recognizer, "reverse triangle", reverse, true);
            var shifted = RuneExampleStrokes.Create(0);
            for (int i = 0; i < shifted.Count; i++) shifted[i] = shifted[i] * 180 + new Vector2(310, -95);
            Check(recognizer, "translated and scaled triangle", shifted, true);
            var alternate = RuneExampleStrokes.Create(0);
            alternate.RemoveAt(alternate.Count - 1);
            var reordered = new List<Vector2>();
            for (int i = 0; i < alternate.Count; i++) reordered.Add(alternate[(i + 17) % alternate.Count]);
            reordered.Add(reordered[0]);
            Check(recognizer, "different start point", reordered, true);
            var noisy = RuneExampleStrokes.Create(0);
            for (int i = 0; i < noisy.Count; i++) noisy[i] += new Vector2(Mathf.Sin(i * 3) * .012f, Mathf.Cos(i * 2) * .012f);
            Check(recognizer, "slightly noisy triangle", noisy, true);
            Check(recognizer, "circle", RuneExampleStrokes.Create(1), false);
            Check(recognizer, "square", RuneExampleStrokes.Create(2), false);
            Check(recognizer, "upright triangle", RuneExampleStrokes.Create(3), false);
            Check(recognizer, "empty stroke", new List<Vector2>(), false);
            var line = new List<Vector2>();
            for (int i = 0; i < 30; i++) line.Add(new Vector2(i / 30f, 0));
            Check(recognizer, "open straight line", line, false);
            var partial = RuneExampleStrokes.Create(0).GetRange(0, 35);
            Check(recognizer, "incomplete triangle", partial, false);
            Check(recognizer, "tall", RuneExampleStrokes.Create(0).ConvertAll(p => new Vector2(p.x, p.y * 1.7f)), true);
            Check(recognizer, "wide", RuneExampleStrokes.Create(0).ConvertAll(p => new Vector2(p.x, p.y * .6f)), true);
            Check(recognizer, "tilted", RuneExampleStrokes.Create(0).ConvertAll(p => (Vector2)(Quaternion.Euler(0, 0, 15) * p)), true);
            var uneven = new List<Vector2>
            {
                new(0, 0), new(25, 2), new(80, -5), new(100, 0), new(97, -10), new(70, -50),
                new(40, -113), new(36, -112), new(10, -69), new(-9, -12)
            };
            Check(recognizer, "uneven with gap", uneven, true);
            var spatial = uneven.ConvertAll(p => Quaternion.Euler(0, 65, 0) * new Vector3(p.x, p.y, 0) * .003f);
            if (!recognizer.TryRecognize(spatial, out _)) throw new Exception("3D gesture with gap was rejected.");
            Check(recognizer, "sideways", RuneExampleStrokes.Create(0).ConvertAll(p => new Vector2(p.y, p.x)), false);
            Check(recognizer, "flattened line", RuneExampleStrokes.Create(0).ConvertAll(p => new Vector2(p.x, p.y * .09f)), false);
            Check(recognizer, "open V", RuneExampleStrokes.Create(0).GetRange(32, 65), false);
            if (recognizer.TryRecognize2D(line, out _, out var reason) || reason != UnistrokeRuneRecognizer.Rejection.OpenStroke)
                throw new Exception("An open line should prompt the player to close the shape.");
            ValidateAttempts(recognizer);
            Debug.Log("RUNE_SANDBOX_VALIDATION_OK: recognition, feedback and scene checks passed.");
        }
        finally { UnityEngine.Object.DestroyImmediate(temporary); }
    }

    private static void ValidateAttempts(UnistrokeRuneRecognizer recognizer)
    {
        var attempts = recognizer.Attempts;
        int mistakes = 0, restarts = 0;
        attempts.OnMistake.AddListener(() => mistakes++);
        attempts.OnQuestReset.AddListener(() => restarts++);
        if (attempts.ConsecutiveMistakes != 0)
            throw new Exception("Preview checks changed the player's streak.");

        // Two errors, a success, then two full failed rounds followed by a new attempt.
        int[] shapes = { 1, 2, 0, 3, 1, 2, 2, 3, 1, 2 };
        int[] expectedStreak = { 1, 2, 0, 1, 2, 0, 1, 2, 0, 1 };
        for (int i = 0; i < shapes.Length; i++)
        {
            recognizer.Submit2D(RuneExampleStrokes.Create(shapes[i]), out _, out _);
            int expectedRestarts = i < 5 ? 0 : i < 8 ? 1 : 2;
            if (attempts.ConsecutiveMistakes != expectedStreak[i] || restarts != expectedRestarts ||
                mistakes != (i < 2 ? i + 1 : i))
                throw new Exception($"Unexpected rune feedback after submission {i + 1}.");
        }
        recognizer.ResetAttempts();
        if (attempts.ConsecutiveMistakes != 0 || restarts != 2)
            throw new Exception("Manual reset must clear the streak without another failure.");
        Debug.Log("RUNE_ATTEMPTS_OK: 10 submissions, 9 mistakes, 2 quest resets.");
    }

    private static void ValidateLineGeometry()
    {
        var buildMatrix = typeof(RuneDrawingSandbox).GetMethod("BuildLineMatrix",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (buildMatrix == null) throw new Exception("Line transform is missing.");
        Vector2 start = new Vector2(180, 225);
        Vector2[] ends = { new Vector2(520, 225), new Vector2(350, 530),
            new Vector2(90, 460), new Vector2(180, 100), start };
        int cases = 0;
        foreach (float scale in new[] { .5f, .75f, 1f, 1.5f })
        {
            Matrix4x4 canvas = Matrix4x4.TRS(new Vector3(185, 27, 0), Quaternion.identity, Vector3.one * scale);
            foreach (Vector2 end in ends)
            {
                var matrix = (Matrix4x4)buildMatrix.Invoke(null, new object[] { canvas, start, end });
                Vector3 drawnStart = matrix.MultiplyPoint3x4(Vector3.zero);
                Vector3 drawnEnd = matrix.MultiplyPoint3x4(new Vector3(Vector2.Distance(start, end), 0, 0));
                if (Vector3.Distance(drawnStart, canvas.MultiplyPoint3x4(start)) > .001f ||
                    Vector3.Distance(drawnEnd, canvas.MultiplyPoint3x4(end)) > .001f)
                    throw new Exception($"Line endpoint mismatch at scale {scale}, end {end}.");
                cases++;
            }
        }
        Debug.Log($"RUNE_LINE_GEOMETRY_OK: {cases} scaled and offset segment endpoint checks passed.");
    }

    private static void Check(UnistrokeRuneRecognizer recognizer, string name, List<Vector2> points, bool expected)
    {
        bool actual = recognizer.TryRecognize2D(points, out float score);
        Debug.Log($"RUNE_CHECK {name}: accepted={actual}, score={score:F3}");
        if (actual != expected) throw new Exception($"Recognition check failed: {name}. Expected {expected}, got {actual} ({score:F3}).");
    }
}
}
