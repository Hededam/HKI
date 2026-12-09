// SpiderWanderSetup - giver NavMeshAgents i de aabne scener liv.
//
// Baggrund fra diagnosen 9. dec 2026: EdderkoppeLand har en bagt NavMesh
// (3,4 MB), 26 agenter og matchende agent-typer - men ingen scripts, og
// ingen af edderkopperne har en Animator. De ni Animatorer i scenen hoerer
// til spillerens haender (BNG). Derfor stod de stille, og derefter gled de.
//
// Komponenter slaas op paa typenavn, saa denne fil ikke faar compile-fejl
// hvis scripts omdoebes eller fjernes.
using System;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HKI.Setup
{
    public static class SpiderWanderSetup
    {
        const string WanderTypeName = "EdderkoppeWander";
        const string AnimTypeName = "EdderkoppeAnimation";
        const string ControllerFolder = "Assets/InfinityPBR/_InfinityPBR - Spiders/Models";
        const string FallbackController = "Spider 1";

        [MenuItem("Tools/AI/Opsaetning/5 - Lad agenterne vandre (aaben scene)")]
        public static void AddWanderToAgents()
        {
            var type = Type.GetType(WanderTypeName + ", Assembly-CSharp");
            if (type == null) { Debug.LogError("[Setup] " + WanderTypeName + " findes ikke - er den kompileret?"); return; }

            var log = new StringBuilder();
            int added = 0, already = 0;
            ForEachAgent((agent, sc) =>
            {
                if (agent.GetComponent(type) != null) { already++; return false; }
                Undo.AddComponent(agent.gameObject, type);
                added++; return true;
            }, log);

            log.Append("  tilfoejet: ").Append(added).Append("   havde den i forvejen: ").Append(already).Append('\n');
            Report("Vandrende agenter", log);
        }

        [MenuItem("Tools/AI/Opsaetning/6 - Giv agenterne animation (aaben scene)")]
        public static void AddAnimationToAgents()
        {
            var animType = Type.GetType(AnimTypeName + ", Assembly-CSharp");
            if (animType == null) { Debug.LogError("[Setup] " + AnimTypeName + " findes ikke - er den kompileret?"); return; }

            var log = new StringBuilder();
            int animators = 0, controllers = 0, scripts = 0, noController = 0;

            ForEachAgent((agent, sc) =>
            {
                bool touched = false;
                var go = agent.gameObject;

                var anim = go.GetComponentInChildren<Animator>();
                if (anim == null) { anim = Undo.AddComponent<Animator>(go); animators++; touched = true; }

                if (anim.runtimeAnimatorController == null)
                {
                    var ctrl = FindController(go.name);
                    if (ctrl != null)
                    {
                        Undo.RecordObject(anim, "saet controller");
                        anim.runtimeAnimatorController = ctrl;
                        var av = FindAvatar(go);
                        if (av != null) anim.avatar = av;
                        EditorUtility.SetDirty(anim);
                        controllers++; touched = true;
                    }
                    else { noController++; log.Append("    ingen controller fundet til ").Append(go.name).Append('\n'); }
                }

                if (go.GetComponent(animType) == null) { Undo.AddComponent(go, animType); scripts++; touched = true; }
                return touched;
            }, log);

            log.Append("  Animatorer tilfoejet: ").Append(animators).Append('\n');
            log.Append("  controllere sat:      ").Append(controllers).Append('\n');
            log.Append("  koblinger tilfoejet:  ").Append(scripts).Append('\n');
            if (noController > 0) log.Append("  uden controller:      ").Append(noController).Append('\n');
            Report("Animerede agenter", log);
        }

        // ---------------------------------------------------------------

        static void ForEachAgent(Func<NavMeshAgent, UnityEngine.SceneManagement.Scene, bool> action, StringBuilder log)
        {
            int scenes = 0;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!sc.isLoaded) continue;
                bool touched = false;
                foreach (var root in sc.GetRootGameObjects())
                    foreach (var agent in root.GetComponentsInChildren<NavMeshAgent>(true))
                        if (action(agent, sc)) touched = true;

                if (touched)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
                    scenes++;
                    log.Append("    scene: ").Append(sc.name).Append('\n');
                }
            }
            if (scenes > 0) log.Append("  Gem selv med Ctrl+S.\n");
            else log.Append("  Ingen aendringer.\n");
        }

        // "Spider 1 (3)" -> "Spider 1"
        static RuntimeAnimatorController FindController(string objectName)
        {
            var baseName = objectName;
            int p = baseName.IndexOf(" (");
            if (p > 0) baseName = baseName.Substring(0, p);
            baseName = baseName.Trim();

            var c = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerFolder + "/" + baseName + ".controller");
            if (c != null) return c;
            return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerFolder + "/" + FallbackController + ".controller");
        }

        static Avatar FindAvatar(GameObject instance)
        {
            try
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(instance);
                if (src == null) return null;
                var path = AssetDatabase.GetAssetPath(src);
                if (string.IsNullOrEmpty(path)) return null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    var av = o as Avatar;
                    if (av != null) return av;
                }
            }
            catch { }
            return null;
        }

        static void Report(string title, StringBuilder log)
        {
            var text = "[Setup] " + title + ":\n" + log;
            Debug.Log(text);
            try
            {
                System.IO.File.AppendAllText(HKI.AiBridge.AiBridge.PathFor("setup.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text + "\n");
            }
            catch (Exception e) { Debug.LogWarning("[Setup] kunne ikke skrive setup.log: " + e.Message); }
        }
    }
}
