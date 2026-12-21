using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// Editor-only automation bridge. Polls <c>Temp/AgentCommands/command.txt</c>, runs each line and writes the
    /// output to <c>result.txt</c> (and appends it to <c>results.log</c>). Lets tooling outside Unity capture
    /// screenshots, audit scenes, run menu items and call static editor methods while the editor stays open.
    /// <para>Commands (one per line, arguments may be "quoted"):</para>
    /// <list type="bullet">
    /// <item><c>ping</c> – editor state</item>
    /// <item><c>refresh</c> – AssetDatabase.Refresh</item>
    /// <item><c>menu "LightSouls/…"</c> – EditorApplication.ExecuteMenuItem</item>
    /// <item><c>open "Assets/…unity"</c> – open a scene (refuses while the open scene has unsaved changes, add <c>--save</c> to save it first)</item>
    /// <item><c>save</c> – save open scenes</item>
    /// <item><c>capture "scene" "out.png" [px py pz yaw pitch] [--quality Name] [--w 1920] [--h 1080] [--fov 90]</c></item>
    /// <item><c>audit "scene" ["out.md"]</c> – lights, probes, volumes, materials, geometry</item>
    /// <item><c>exec Namespace.Type.Method [args…]</c> – call a public/non-public static method with string args</item>
    /// <item><c>log [n]</c> – last n warnings/errors seen since the bridge loaded</item>
    /// <item><c>play</c> / <c>stop</c> – enter/exit Play mode</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    public static class AgentCommandBridge
    {
        const double k_PollSeconds = 0.5;
        const double k_HeartbeatSeconds = 2.0;
        const int k_LogCapacity = 400;

        static readonly string s_Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "AgentCommands"));
        static readonly Queue<string> s_Log = new Queue<string>();
        static double s_NextPoll;
        static double s_NextHeartbeat;

        static AgentCommandBridge()
        {
            Directory.CreateDirectory(s_Dir);
            EditorApplication.update += Tick;
            Application.logMessageReceivedThreaded += OnLog;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Log)
                return;

            var firstFrame = stackTrace?.Split('\n').FirstOrDefault(l => l.Contains("(at ")) ?? string.Empty;
            lock (s_Log)
            {
                s_Log.Enqueue($"[{DateTime.Now:HH:mm:ss}] {type}: {condition.Split('\n')[0]} {firstFrame.Trim()}");
                while (s_Log.Count > k_LogCapacity)
                    s_Log.Dequeue();
            }
        }

        static void Tick()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now >= s_NextHeartbeat)
            {
                s_NextHeartbeat = now + k_HeartbeatSeconds;
                TryWrite(Path.Combine(s_Dir, "heartbeat.txt"),
                    $"{DateTime.Now:O} playing={EditorApplication.isPlaying} compiling={EditorApplication.isCompiling} scene={SceneManager.GetActiveScene().path}");
            }

            if (now < s_NextPoll)
                return;
            s_NextPoll = now + k_PollSeconds;

            var commandPath = Path.Combine(s_Dir, "command.txt");
            if (!File.Exists(commandPath) || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(commandPath, Encoding.UTF8);
                File.Delete(commandPath);
            }
            catch (IOException)
            {
                return; // Writer still holds the file; try next poll.
            }

            var output = new StringBuilder();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                output.AppendLine($">>> {line}");
                try
                {
                    output.AppendLine(Run(Tokenize(line)));
                }
                catch (Exception e)
                {
                    var inner = e is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : e;
                    output.AppendLine($"ERROR {inner.GetType().Name}: {inner.Message}\n{inner.StackTrace}");
                }
            }

            output.AppendLine($"=== DONE {DateTime.Now:O}");
            TryWrite(Path.Combine(s_Dir, "result.txt"), output.ToString());
            try { File.AppendAllText(Path.Combine(s_Dir, "results.log"), output.ToString(), Encoding.UTF8); }
            catch (IOException) { }
        }

        static string Run(List<string> args)
        {
            var cmd = args[0].ToLowerInvariant();
            var rest = args.Skip(1).ToList();
            switch (cmd)
            {
                case "ping":
                    return $"OK unity={Application.unityVersion} playing={EditorApplication.isPlaying} scene={SceneManager.GetActiveScene().path} dirty={SceneManager.GetActiveScene().isDirty} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} pipeline={(QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline?.name)}";
                case "refresh":
                    AssetDatabase.Refresh();
                    return "refreshed";
                case "menu":
                    return EditorApplication.ExecuteMenuItem(rest[0]) ? $"ran {rest[0]}" : $"FAILED menu item not found or disabled: {rest[0]}";
                case "open":
                    return OpenScene(rest[0], rest.Contains("--save"));
                case "save":
                    return EditorSceneManager.SaveOpenScenes() ? "saved" : "save failed";
                case "capture":
                    return GraphicsCapture.Capture(rest);
                case "audit":
                {
                    var result = OpenScene(rest[0], false);
                    if (result.StartsWith("REFUSED", StringComparison.Ordinal))
                        return result;
                    var report = GraphicsAudit.AuditActiveScene();
                    if (rest.Count > 1)
                    {
                        File.WriteAllText(rest[1], report, new UTF8Encoding(false));
                        return $"audit written to {rest[1]} ({report.Length} chars)";
                    }
                    return report;
                }
                case "exec":
                    return Exec(rest);
                case "near":
                {
                    var c = new Vector3(float.Parse(rest[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(rest[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(rest[2], System.Globalization.CultureInfo.InvariantCulture));
                    var radius = float.Parse(rest[3], System.Globalization.CultureInfo.InvariantCulture);
                    var names = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                        .Where(r => r.enabled && r.gameObject.activeInHierarchy && Vector3.Distance(r.bounds.center, c) < radius)
                        .Select(r => GraphicsCapture.PathOf(r.transform)).Distinct().Take(40);
                    return string.Join("\n", names);
                }
                case "components":
                {
                    var go = GameObject.Find(rest[0]);
                    if (go == null) return $"not found: {rest[0]}";
                    var sb = new StringBuilder();
                    for (var t = go.transform; t != null; t = t.parent)
                        sb.AppendLine($"{t.name} active={t.gameObject.activeSelf}: " + string.Join(", ", t.GetComponents<Component>().Select(c => c == null ? "<missing>" : c.GetType().Name + (c is Behaviour b && !b.enabled ? "(off)" : "") + (c is Animator a ? $"[ctrl={(a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "none")}]" : ""))));
                    return sb.ToString();
                }
                case "inspect":
                    return GraphicsAudit.Inspect(rest[0], rest.Count > 1 ? int.Parse(rest[1]) : 10);
                case "log":
                {
                    var n = rest.Count > 0 ? int.Parse(rest[0]) : 60;
                    lock (s_Log)
                        return string.Join("\n", s_Log.Skip(Math.Max(0, s_Log.Count - n)));
                }
                case "clearlog":
                    lock (s_Log) s_Log.Clear();
                    return "cleared";
                case "play":
                    EditorApplication.isPlaying = true;
                    return "entering play mode";
                case "stop":
                    EditorApplication.isPlaying = false;
                    return "leaving play mode";
                default:
                    return $"unknown command '{cmd}'";
            }
        }

        /// <summary>Opens <paramref name="scenePath"/> unless it is already active. Never discards unsaved work.</summary>
        public static string OpenScene(string scenePath, bool saveDirty)
        {
            if (EditorApplication.isPlaying)
                return "REFUSED: editor is in Play mode";

            var active = SceneManager.GetActiveScene();
            if (active.path.Equals(scenePath, StringComparison.OrdinalIgnoreCase))
                return $"already open: {scenePath}";

            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isDirty)
                    continue;
                if (!saveDirty)
                    return $"REFUSED: '{s.path}' has unsaved changes (add --save to save it first)";
                EditorSceneManager.SaveScene(s);
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return $"opened {scenePath}";
        }

        static string Exec(List<string> args)
        {
            var full = args[0];
            var dot = full.LastIndexOf('.');
            var typeName = full.Substring(0, dot);
            var methodName = full.Substring(dot + 1);

            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(typeName, false))
                .FirstOrDefault(t => t != null);
            if (type == null)
                return $"type not found: {typeName}";

            var callArgs = args.Skip(1).ToArray();
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var method = type.GetMethods(flags)
                .FirstOrDefault(m => m.Name == methodName && m.GetParameters().Length == callArgs.Length);
            if (method == null)
                return $"method not found: {methodName} with {callArgs.Length} args";

            var parameters = method.GetParameters();
            var converted = new object[callArgs.Length];
            for (var i = 0; i < callArgs.Length; i++)
            {
                var pt = parameters[i].ParameterType;
                converted[i] = pt.IsEnum
                    ? Enum.Parse(pt, callArgs[i], true)
                    : Convert.ChangeType(callArgs[i], pt, System.Globalization.CultureInfo.InvariantCulture);
            }

            var result = method.Invoke(null, converted);
            return result?.ToString() ?? "ok (void)";
        }

        static List<string> Tokenize(string line)
        {
            var tokens = new List<string>();
            var sb = new StringBuilder();
            var quoted = false;
            foreach (var c in line)
            {
                if (c == '"') { quoted = !quoted; continue; }
                if (char.IsWhiteSpace(c) && !quoted)
                {
                    if (sb.Length > 0) { tokens.Add(sb.ToString()); sb.Clear(); }
                    continue;
                }
                sb.Append(c);
            }
            if (sb.Length > 0)
                tokens.Add(sb.ToString());
            return tokens;
        }

        static void TryWrite(string path, string text)
        {
            try { File.WriteAllText(path, text, new UTF8Encoding(false)); }
            catch (IOException) { }
        }
    }
}
