// AiSceneDump - skriver scenehierarkier ud som laesbar tekst.
// Dine scener er op til 14 MB YAML; det er ulaeseligt for baade
// mennesker og AI. Dette giver et traediagram med komponenter,
// og markerer MANGLENDE SCRIPTS.
//
// "Dump aabne scener" giver overblik: objekter og komponentnavne.
// "Dump valgte objekt" giver detaljer: ogsaa Inspector-vaerdierne,
// saa en indstilling som JumpInput kan laeses uden at grave i YAML.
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
        const int MaxFieldsPerComponent = 60;
        const int MaxArrayInline = 12;

        static AiSceneDump()
        {
            try { EditorSceneManager.sceneSaved += OnSceneSaved; } catch { }
        }

        static void OnSceneSaved(Scene s) { try { DumpScene(s); } catch { } }

        [MenuItem("Tools/AI/Diagnostik/Dump aabne scener", false, 402)]
        public static void DumpOpenScenes()
        {
            int n = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                try { DumpScene(s); n++; }
                catch (Exception e) { Debug.LogWarning("[AiSceneDump] " + s.name + ": " + e.Message); }
            }
            AiBridge.WriteStatus("scene-dump koert");
            Debug.Log("[AiSceneDump] skrev " + n + " scene(r) til .ai/");
        }

        [MenuItem("Tools/AI/Diagnostik/Dump valgte objekt (med vaerdier)", false, 403)]
        public static void DumpSelection()
        {
            var go = Selection.activeGameObject;
            if (go == null) { Debug.LogWarning("[AiSceneDump] intet GameObject valgt"); return; }
            var sb = new StringBuilder();
            sb.Append("Objekt-dump: ").Append(go.name).Append("   ")
              .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
            sb.Append("Sti: ").Append(PathOf(go.transform)).Append('\n');
            sb.Append("Scene: ").Append(go.scene.path).Append("\n\n");
            var missing = new List<string>();
            Walk(go.transform, 0, sb, missing, true);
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
                Walk(root.transform, 0, sb, missing, false);

            AppendMissing(sb, missing);
            File.WriteAllText(AiBridge.PathFor("scene-" + Safe(s.name) + ".txt"), sb.ToString());
        }

        static void Walk(Transform t, int depth, StringBuilder sb, List<string> missing, bool withValues)
        {
            var pad = new string(' ', depth * 2);
            sb.Append(pad).Append("- ").Append(t.name);
            if (!t.gameObject.activeSelf) sb.Append("  [inaktiv]");
            if (t.gameObject.tag != "Untagged") sb.Append("  tag:").Append(t.gameObject.tag);
            var layer = LayerMask.LayerToName(t.gameObject.layer);
            if (t.gameObject.layer != 0 && !string.IsNullOrEmpty(layer)) sb.Append("  layer:").Append(layer);
            sb.Append('\n');

            foreach (var c in t.gameObject.GetComponents<Component>())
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
                if (withValues) AppendValues(c, pad, sb);
            }

            for (int i = 0; i < t.childCount; i++)
                Walk(t.GetChild(i), depth + 1, sb, missing, withValues);
        }

        // Inspector-vaerdier for egne komponenter. Built-in Unity-komponenter
        // springes over - deres felter er kendte og ville druknede rapporten.
        static void AppendValues(Component c, string pad, StringBuilder sb)
        {
            try
            {
                if (!(c is MonoBehaviour)) return;
                var so = new SerializedObject(c);
                var it = so.GetIterator();
                bool enterChildren = true;
                int printed = 0;
                while (it.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (it.name == "m_Script") continue;
                    if (printed >= MaxFieldsPerComponent)
                    {
                        sb.Append(pad).Append("        ... (flere felter udeladt)\n");
                        break;
                    }
                    printed++;
                    sb.Append(pad).Append("        ").Append(it.displayName)
                      .Append(" = ").Append(ValueOf(it)).Append('\n');
                }
            }
            catch { }
        }

        static string ValueOf(SerializedProperty p)
        {
            try
            {
                if (p.isArray && p.propertyType != SerializedPropertyType.String)
                {
                    if (p.arraySize == 0) return "[tom]";
                    if (p.arraySize <= MaxArrayInline)
                    {
                        var parts = new List<string>();
                        for (int i = 0; i < p.arraySize; i++) parts.Add(ValueOf(p.GetArrayElementAtIndex(i)));
                        return "[" + string.Join(", ", parts.ToArray()) + "]";
                    }
                    return "[" + p.arraySize + " elementer]";
                }

                switch (p.propertyType)
                {
                    case SerializedPropertyType.Integer: return p.intValue.ToString();
                    case SerializedPropertyType.Boolean: return p.boolValue ? "true" : "false";
                    case SerializedPropertyType.Float: return p.floatValue.ToString("0.###");
                    case SerializedPropertyType.String: return "\"" + p.stringValue + "\"";
                    case SerializedPropertyType.LayerMask: return "mask " + p.intValue;
                    case SerializedPropertyType.Enum:
                        var names = p.enumDisplayNames;
                        return (p.enumValueIndex >= 0 && p.enumValueIndex < names.Length)
                            ? names[p.enumValueIndex] : ("enum " + p.enumValueIndex);
                    case SerializedPropertyType.Vector2: return p.vector2Value.ToString("0.##");
                    case SerializedPropertyType.Vector3: return p.vector3Value.ToString("0.##");
                    case SerializedPropertyType.Vector4: return p.vector4Value.ToString("0.##");
                    case SerializedPropertyType.Quaternion: return p.quaternionValue.eulerAngles.ToString("0.##");
                    case SerializedPropertyType.Color: return "#" + ColorUtility.ToHtmlStringRGBA(p.colorValue);
                    case SerializedPropertyType.ObjectReference:
                        var o = p.objectReferenceValue;
                        return o == null ? "(ingen)" : "\"" + o.name + "\" <" + o.GetType().Name + ">";
                    case SerializedPropertyType.AnimationCurve: return "(kurve)";
                    case SerializedPropertyType.Bounds: return p.boundsValue.ToString();
                    case SerializedPropertyType.Rect: return p.rectValue.ToString();
                    case SerializedPropertyType.Generic: return "(sammensat)";
                    default: return p.propertyType.ToString();
                }
            }
            catch { return "(kunne ikke laeses)"; }
        }

        static void AppendMissing(StringBuilder sb, List<string> missing)
        {
            sb.Append('\n');
            if (missing.Count == 0) { sb.Append("== Ingen manglende scripts ==\n"); return; }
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
            foreach (var ch in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
            return s.Replace(' ', '_');
        }
    }
}
