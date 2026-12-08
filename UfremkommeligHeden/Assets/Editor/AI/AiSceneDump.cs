// AiSceneDump - skriver scenehierarkier ud som laesbar tekst.
// Dine scener er op til 14 MB YAML; det er ulaeseligt for baade
// mennesker og AI. Dette giver et traediagram med komponenter,
// og markerer MANGLENDE SCRIPTS - det klassiske brud efter en
// pakkeopgradering.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HKI.AiBridge
{
    [InitializeOnLoad]
    public static class AiSceneDump
    {
        static AiSceneDump()
        {
            try { EditorSceneManager.sceneSaved += OnSceneSaved; } catch { }
        }

        static void OnSceneSaved(Scene s)
        {
            try { DumpScene(s); } catch { }
        }

        [MenuItem("Tools/AI/Dump aabne scener")]
        public static void DumpOpenScenes()
        {
            int n = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                try { DumpScene(s); n++; } catch (Exception e) { Debug.LogWarning("[AiSceneDump] " + s.name + ": " + e.Message); }
            }
            AiBridge.WriteStatus("scene-dump koert");
            Debug.Log("[AiSceneDump] skrev " + n + " scene(r) til .ai/");
        }

        [MenuItem("Tools/AI/Dump valgte objekt")]
        public static void DumpSelection()
        {
            var go = Selection.activeGameObject;
            if (go == null) { Debug.LogWarning("[AiSceneDump] intet GameObject valgt"); return; }
            var sb = new StringBuilder();
            sb.Append("Objekt-dump: ").Append(go.name).Append("   ")
              .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("\n\n");
            var missing = new List<string>();
            Walk(go.transform, 0, sb, missing);
            AppendMissing(sb, missing);
            var path = AiBridge.PathFor("object-" + Safe(go.name) + ".txt");
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[AiSceneDump] skrev " + path);
        }

        public static void DumpScene(Scene s)
        {
            var sb = new StringBuilder();
            sb.Append("Scene:     ").Append(s.path).Append('\n');
            sb.Append("Tidspunkt: ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
            sb.Append("Rodobjekter: ").Append(s.rootCount).Append('\n');
            sb.Append("Samtidigt aabne scener:\n");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                sb.Append("  - ").Append(SceneManager.GetSceneAt(i).path).Append('\n');
            sb.Append('\n');

            var missing = new List<string>();
            foreach (var root in s.GetRootGameObjects())
                Walk(root.transform, 0, sb, missing);

            AppendMissing(sb, missing);
            File.WriteAllText(AiBridge.PathFor("scene-" + Safe(s.name) + ".txt"), sb.ToString());
        }

        static void Walk(Transform t, int depth, StringBuilder sb, List<string> missing)
        {
            var pad = new string(' ', depth * 2);
            sb.Append(pad).Append("- ").Append(t.name);
            if (!t.gameObject.activeSelf) sb.Append("  [inaktiv]");
            if (t.gameObject.tag != "Untagged") sb.Append("  tag:").Append(t.gameObject.tag);
            var layer = LayerMask.LayerToName(t.gameObject.layer);
            if (t.gameObject.layer != 0 && !string.IsNullOrEmpty(layer)) sb.Append("  layer:").Append(layer);
            sb.Append('\n');

            var comps = t.gameObject.GetComponents<Component>();
            foreach (var c in comps)
            {
                if (c is Transform) continue;
                if (c == null)
                {
                    sb.Append(pad).Append("    * MANGLENDE SCRIPT *\n");
                    missing.Add(PathOf(t));
                    continue;
                }
                sb.Append(pad).Append("    . ").Append(c.GetType().Name);
                var ns = c.GetType().Namespace;
                if (!string.IsNullOrEmpty(ns) && !ns.StartsWith("UnityEngine"))
                    sb.Append("   (").Append(ns).Append(')');
                sb.Append('\n');
            }

            for (int i = 0; i < t.childCount; i++)
                Walk(t.GetChild(i), depth + 1, sb, missing);
        }

        static void AppendMissing(StringBuilder sb, List<string> missing)
        {
            sb.Append('\n');
            if (missing.Count == 0)
            {
                sb.Append("== Ingen manglende scripts ==\n");
                return;
            }
            sb.Append("== ").Append(missing.Count).Append(" MANGLENDE SCRIPT(S) ==\n");
            foreach (var m in missing) sb.Append("  ").Append(m).Append('\n');
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts.ToArray());
        }

        static string Safe(string s)
        {
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }
    }
}
