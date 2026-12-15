// AiBridge - skriver Unitys tilstand ud i .ai/ så en AI-assistent kan læse den.
// Ligger i en Editor-mappe, så den kommer aldrig med i et build.
// Alt er pakket i try/catch: denne fil må under ingen omstændigheder
// kunne vælte din compile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace HKI.AiBridge
{
    [InitializeOnLoad]
    public static class AiBridge
    {
        const int MaxLines = 3000;
        static readonly List<string> _pending = new List<string>();
        static double _nextFlush;

        public static string Dir
        {
            get
            {
                var d = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".ai");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }

        public static string PathFor(string name) { return Path.Combine(Dir, name); }

        static AiBridge()
        {
            try
            {
                CompilationPipeline.compilationStarted += OnCompileStarted;
                CompilationPipeline.assemblyCompilationFinished += OnAssemblyFinished;
                Application.logMessageReceivedThreaded += OnLog;
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                EditorApplication.update += OnUpdate;
                WriteStatus("editor klar");
            }
            catch (Exception e) { Debug.LogWarning("[AiBridge] kunne ikke starte: " + e.Message); }
        }

        // ---------- compile ----------

        static void OnCompileStarted(object _)
        {
            try { File.WriteAllText(PathFor("compile.log"), Stamp() + "  compile startet\n"); }
            catch { }
        }

        static void OnAssemblyFinished(string assemblyPath, CompilerMessage[] messages)
        {
            try
            {
                if (messages == null || messages.Length == 0) return;
                var sb = new StringBuilder();
                var asm = Path.GetFileName(assemblyPath);
                foreach (var m in messages)
                {
                    if (m.type != CompilerMessageType.Error && m.type != CompilerMessageType.Warning) continue;
                    sb.Append(m.type == CompilerMessageType.Error ? "FEJL " : "advarsel ")
                      .Append(asm).Append("  ")
                      .Append(m.file).Append(':').Append(m.line).Append("  ")
                      .Append(m.message.Replace("\r", " ").Replace("\n", " "))
                      .Append('\n');
                }
                if (sb.Length > 0) File.AppendAllText(PathFor("compile.log"), sb.ToString());
            }
            catch { }
        }

        // ---------- console ----------

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            // Almindelige Debug.Log'er er for stoejende at gemme, men vores
            // EGNE vaerktoejer rapporterer netop med Debug.Log og praefiks i
            // kantede parenteser ("[Galleri]", "[AiXrReport]"). De blev
            // filtreret vaek, saa rapporter fra byggeren aldrig naaede mine
            // filer - kun Unitys konsol, som jeg ikke kan se.
            if (type == LogType.Log &&
                !(condition != null && condition.StartsWith("["))) return;
            lock (_pending)
            {
                if (_pending.Count > 200) return; // undgå at løbe løbsk
                _pending.Add(Stamp() + "  " + type + "  " + condition);
                if (type == LogType.Exception && !string.IsNullOrEmpty(stackTrace))
                {
                    var lines = stackTrace.Split('\n');
                    for (int i = 0; i < lines.Length && i < 6; i++)
                        if (lines[i].Trim().Length > 0) _pending.Add("        " + lines[i].TrimEnd());
                }
            }
        }

        static void OnUpdate()
        {
            if (EditorApplication.timeSinceStartup < _nextFlush) return;
            _nextFlush = EditorApplication.timeSinceStartup + 1.0;
            Flush();
        }

        static void Flush()
        {
            string[] batch;
            lock (_pending)
            {
                if (_pending.Count == 0) return;
                batch = _pending.ToArray();
                _pending.Clear();
            }
            try
            {
                var p = PathFor("console.log");
                File.AppendAllLines(p, batch);
                Trim(p);
            }
            catch { }
        }

        static void Trim(string path)
        {
            try
            {
                var all = File.ReadAllLines(path);
                if (all.Length <= MaxLines) return;
                var keep = new string[MaxLines];
                Array.Copy(all, all.Length - MaxLines, keep, 0, MaxLines);
                File.WriteAllLines(path, keep);
            }
            catch { }
        }

        // ---------- play mode ----------

        static void OnPlayModeChanged(PlayModeStateChange s)
        {
            try
            {
                WriteStatus("play mode: " + s);
                if (s == PlayModeStateChange.EnteredPlayMode)
                {
                    File.WriteAllText(PathFor("console.log"), Stamp() + "  --- play mode startet ---\n");
                    AiXrReport.ScheduleReport();
                }
            }
            catch { }
        }

        // ---------- status ----------

        public static void WriteStatus(string note)
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("tidspunkt:   ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
                sb.Append("note:        ").Append(note).Append('\n');
                sb.Append("unity:       ").Append(Application.unityVersion).Append('\n');
                sb.Append("build target:").Append(' ').Append(EditorUserBuildSettings.activeBuildTarget).Append('\n');
                sb.Append("play mode:   ").Append(EditorApplication.isPlaying ? "ja" : "nej").Append('\n');
                sb.Append("compilerer:  ").Append(EditorApplication.isCompiling ? "ja" : "nej").Append('\n');
                sb.Append("aabne scener:\n");
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                {
                    var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                    sb.Append("  - ").Append(sc.path).Append(sc.isLoaded ? "  (loaded)" : "  (ikke loaded)").Append('\n');
                }
                File.WriteAllText(PathFor("status.txt"), sb.ToString());
            }
            catch { }
        }

        static string Stamp() { return DateTime.Now.ToString("HH:mm:ss"); }

        [MenuItem("Tools/AI/Diagnostik/Skriv status nu", false, 400)]
        static void MenuStatus() { WriteStatus("manuelt"); Debug.Log("[AiBridge] status.txt opdateret"); }

        [MenuItem("Tools/AI/Diagnostik/Aabn .ai-mappen", false, 420)]
        static void MenuOpen() { EditorUtility.RevealInFinder(PathFor("status.txt")); }
    }
}
