using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LightSouls.Spells
{

/// <summary>A desktop-only drawing surface for trying the same recognizer used by the wand.</summary>
public sealed class RuneDrawingSandbox : MonoBehaviour
{
    private static readonly Rect DrawingArea = new Rect(30, 145, 710, 495);
    private readonly List<Vector2> stroke = new List<Vector2>();
    private UnistrokeRuneRecognizer recognizer;
    private bool drawing;
    private bool hasResult;
    private bool hasScore;
    private bool accepted;
    private float score;
    private string message = "Sol fare tuşunu basılı tutarak çiz.";
    private GUIStyle titleStyle, textStyle, resultStyle, smallStyle, buttonStyle;
    private Vector2 captureScreenSize;
    private bool questRestarted;
    private Texture2D smokeTexture;
    private Vector2 smokeOrigin;
    private float smokeStart = float.NegativeInfinity;
    [Tooltip("Logs each submitted, ignored, or cancelled desktop stroke with score, reason, point count, and attempt state.")]
    [SerializeField] private bool logDebugDetails = true;

    private void Awake()
    {
        var cameraObject = new GameObject("Sandbox Camera");
        cameraObject.transform.SetParent(transform, false);
        var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.035f, 0.05f, 0.085f);
        camera.cullingMask = 0;
        camera.stereoTargetEye = StereoTargetEyeMask.None;
    }

    private void OnEnable()
    {
        if (!TryGetComponent(out recognizer))
            recognizer = gameObject.AddComponent<UnistrokeRuneRecognizer>();
        recognizer.Attempts.OnMistake.AddListener(ShowSmoke);
        recognizer.Attempts.OnQuestReset.AddListener(RestartQuest);
        Clear();
    }

    private void OnDisable()
    {
        if (recognizer != null)
        {
            recognizer.Attempts.OnMistake.RemoveListener(ShowSmoke);
            recognizer.Attempts.OnQuestReset.RemoveListener(RestartQuest);
        }
        if (smokeTexture != null) Destroy(smokeTexture);
    }

    private float Scale => Mathf.Min(Screen.width / 1100f, Screen.height / 700f);
    private Vector2 Offset => new Vector2((Screen.width - 1100 * Scale) / 2, (Screen.height - 700 * Scale) / 2);

    private void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Clear();
            return;
        }

        Vector2 screen = mouse.position.ReadValue();
        Vector2 point = (new Vector2(screen.x, Screen.height - screen.y) - Offset) / Scale;
        if (mouse.leftButton.wasPressedThisFrame && DrawingArea.Contains(point))
        {
            Clear();
            drawing = true;
            captureScreenSize = new Vector2(Screen.width, Screen.height);
            message = "Çiziliyor… Bitirmek için fareyi bırak.";
        }

        if (!drawing) return;
        if (!DrawingArea.Contains(point) || captureScreenSize != new Vector2(Screen.width, Screen.height))
        {
            Cancel("drawing left the area or the window size changed");
            return;
        }

        Vector2 local = new Vector2(point.x - DrawingArea.x, DrawingArea.yMax - point.y);
        if (stroke.Count == 0 || Vector2.Distance(stroke[stroke.Count - 1], local) >= 2f)
            stroke.Add(local);
        if (stroke.Count >= 4096)
        {
            Cancel("stroke exceeded the point limit");
            return;
        }
        if (mouse.leftButton.wasReleasedThisFrame)
            Evaluate();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && drawing) Cancel("application focus was lost");
    }

    private void Cancel(string reason)
    {
        drawing = false;
        hasResult = false;
        message = "Çizim kesildi. Alanın içinde yeniden çiz.";
        LogDebug($"stroke cancelled: reason={reason}; attempts unchanged={recognizer.Attempts.ConsecutiveMistakes}/{RuneAttempts.Limit}");
    }

    private void Clear()
    {
        stroke.Clear();
        drawing = false;
        hasResult = false;
        questRestarted = false;
        smokeStart = float.NegativeInfinity;
        message = "Sol fare tuşunu basılı tutarak çiz.";
    }

    private void RestartQuest()
    {
        questRestarted = true;
        stroke.Clear();
        message = "Art arda 3 hata yaptın. Görev sıfırlandı. Yeniden çiz.";
    }

    private void Evaluate()
    {
        drawing = false;
        // A stationary click is not a gesture, just like a trigger tap on the wand.
        if (stroke.Count < 2)
        {
            LogDebug($"stroke ignored: points={stroke.Count}; stationary clicks do not count as attempts");
            Clear();
            return;
        }
        int submittedPointCount = stroke.Count;
        accepted = recognizer.Submit2D(stroke, out score, out var reason);
        LogDebug($"stroke evaluated: accepted={accepted}; score={score:P1}; threshold={recognizer.RequiredSimilarity:P1}; reason={reason}; points={submittedPointCount}; attempts={recognizer.Attempts.ConsecutiveMistakes}/{RuneAttempts.Limit}; questReset={questRestarted}");
        if (questRestarted) return;
        hasResult = true;
        hasScore = accepted || reason == UnistrokeRuneRecognizer.Rejection.ShapeMismatch;
        message = reason switch
        {
            UnistrokeRuneRecognizer.Rejection.TooShort => "Çok az nokta kaydedildi. Biraz daha yavaş çiz.",
            UnistrokeRuneRecognizer.Rejection.OpenStroke => "Uçlar çok uzak. Beyaz noktaya yaklaşarak bitir.",
            UnistrokeRuneRecognizer.Rejection.ShapeMismatch => "Üst kenarı yataya yakın çiz. Alt köşeyi ortaya getir.",
            _ => "Ters üçgen tanındı. Yeniden çizebilirsin."
        };
    }

    private void LoadExample(int kind)
    {
        Clear();
        foreach (Vector2 point in RuneExampleStrokes.Create(kind))
            stroke.Add(point * 360f + new Vector2(DrawingArea.width / 2, DrawingArea.height / 2));
        Evaluate();
    }

    private void ShowSmoke()
    {
        if (stroke.Count == 0) return;
        smokeOrigin = ToCanvas(stroke[stroke.Count - 1]) - DrawingArea.position;
        smokeStart = Time.unscaledTime;
    }

    private void DrawSmoke()
    {
        float elapsed = Time.unscaledTime - smokeStart;
        if (elapsed >= 1.5f || Event.current.type != EventType.Repaint) return;

        if (smokeTexture == null)
        {
            const int size = 64;
            smokeTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            smokeTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f;
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, radius);
                smokeTexture.SetPixel(x, y, new Color(1, 1, 1, alpha * alpha));
            }
            smokeTexture.Apply(false, true);
        }

        // Keep drifting puffs inside the grid, even for strokes along an edge.
        GUI.BeginGroup(DrawingArea);
        Color previous = GUI.color;
        for (int i = 0; i < 12; i++)
        {
            float t = (elapsed - i * .035f) / 1.1f;
            if (t < 0 || t >= 1) continue;
            float size = 30 + 90 * t;
            float drift = Mathf.Sin(i * 2.4f + t * 2) * (10 + 38 * t);
            float rise = t * (75 + 15 * (i % 4));
            float shade = .56f + .09f * (i % 4);
            GUI.color = new Color(shade, shade, shade, .7f * (1 - t));
            GUI.DrawTexture(new Rect(smokeOrigin.x + drift - size / 2,
                smokeOrigin.y - rise - size / 2, size, size), smokeTexture);
        }
        GUI.color = previous;
        GUI.EndGroup();
    }

    private void OnGUI()
    {
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true };
            smallStyle = new GUIStyle(textStyle) { fontSize = 16 };
            resultStyle = new GUIStyle(titleStyle) { fontSize = 28 };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17 };
            titleStyle.normal.textColor = textStyle.normal.textColor = smallStyle.normal.textColor = Color.white;
        }

        Matrix4x4 previous = GUI.matrix;
        Color previousColor = GUI.color;
        Vector2 offset = Offset;
        GUI.matrix = Matrix4x4.TRS(new Vector3(offset.x, offset.y), Quaternion.identity, Vector3.one * Scale);
        GUI.Label(new Rect(30, 25, 1000, 45), "RÜN ÇİZİM DENEMESİ", titleStyle);
        GUI.Label(new Rect(30, 78, 1010, 55), "Tek harekette ucu aşağı bakan bir üçgen çiz. İstediğin yönde çizip başlangıç noktasına yakın bitir.", textStyle);

        Fill(DrawingArea, new Color(0.075f, 0.10f, 0.16f));
        for (float x = DrawingArea.x + 30; x < DrawingArea.xMax; x += 30)
            Fill(new Rect(x, DrawingArea.y, 1, DrawingArea.height), new Color(0.12f, 0.15f, 0.21f));
        for (float y = DrawingArea.y + 30; y < DrawingArea.yMax; y += 30)
            Fill(new Rect(DrawingArea.x, y, DrawingArea.width, 1), new Color(0.12f, 0.15f, 0.21f));

        Color lineColor = !hasResult ? new Color(0.35f, 0.8f, 1f) : accepted ? Color.green : new Color(1f, 0.45f, 0.4f);
        for (int i = 1; i < stroke.Count; i++)
            Line(ToCanvas(stroke[i - 1]), ToCanvas(stroke[i]), lineColor, 4);
        if (stroke.Count > 0)
        {
            Vector2 start = ToCanvas(stroke[0]);
            Fill(new Rect(start.x - 4, start.y - 4, 8, 8), Color.white);
        }

        DrawSmoke();
        resultStyle.normal.textColor = questRestarted ? new Color(1f, .7f, .3f) : lineColor;
        string status = questRestarted ? "SIFIRLANDI" : drawing ? "ÇİZİLİYOR" : !hasResult ? "HAZIR" : accepted ? "KABUL" : "RED";
        GUI.Label(new Rect(775, 145, 300, 43), status, resultStyle);
        GUI.Label(new Rect(775, 188, 300, 32), hasResult && hasScore ? $"Benzerlik: %{score * 100f:0.0}" : "Benzerlik: —", textStyle);
        GUI.Label(new Rect(775, 220, 285, 30), $"Kabul eşiği: %{recognizer.RequiredSimilarity * 100f:0.#}", smallStyle);
        int mistakes = recognizer.Attempts.ConsecutiveMistakes;
        GUI.Label(new Rect(775, 254, 290, 32), $"Art arda hata: {mistakes} / {RuneAttempts.Limit}", textStyle);
        for (int i = 0; i < RuneAttempts.Limit; i++)
            Fill(new Rect(778 + i * 94, 288, 86, 5), i < mistakes ? new Color(1f, .45f, .4f) : new Color(.23f, .29f, .37f));
        GUI.Label(new Rect(775, 305, 285, 85), message, textStyle);
        GUI.Label(new Rect(775, 395, 280, 30), "Hedef rün ters üçgen", smallStyle);
        if (GUI.Button(new Rect(775, 430, 280, 38), "Ters üçgen", buttonStyle)) LoadExample(0);
        if (GUI.Button(new Rect(775, 478, 135, 38), "Daire", buttonStyle)) LoadExample(1);
        if (GUI.Button(new Rect(920, 478, 135, 38), "Kare", buttonStyle)) LoadExample(2);
        if (GUI.Button(new Rect(775, 526, 280, 38), "Düz üçgen", buttonStyle)) LoadExample(3);
        if (GUI.Button(new Rect(775, 598, 280, 42), "Temizle (Esc)", buttonStyle)) Clear();
        GUI.Label(new Rect(30, 653, 1040, 30), "Doğru rün hata sayısını temizler. Art arda 3 hata görevi sıfırlar. Esc yalnızca çizimi siler.", smallStyle);
        GUI.matrix = previous;
        GUI.color = previousColor;
    }

    private Vector2 ToCanvas(Vector2 p) => new Vector2(DrawingArea.x + p.x, DrawingArea.yMax - p.y);

    private static void Fill(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private static void Line(Vector2 start, Vector2 end, Color color, float width)
    {
        Matrix4x4 previous = GUI.matrix;
        try
        {
            GUI.matrix = BuildLineMatrix(previous, start, end);
            Fill(new Rect(0, -width / 2, Vector2.Distance(start, end), width), color);
        }
        finally { GUI.matrix = previous; }
    }

    private void LogDebug(string message)
    {
        if (logDebugDetails)
            Debug.Log($"[RuneSandbox] {message}", this);
    }

    private static Matrix4x4 BuildLineMatrix(Matrix4x4 canvasMatrix, Vector2 start, Vector2 end)
    {
        // Rotate in canvas-local coordinates, then apply the canvas scale and offset.
        // RotateAroundPivot mixes the pivot with the already scaled GUI coordinate frame.
        float angle = Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg;
        return canvasMatrix * Matrix4x4.TRS(new Vector3(start.x, start.y, 0),
            Quaternion.Euler(0, 0, angle), Vector3.one);
    }
}
}
