// DesktopModeSetup - styrer om spillet kan spilles UDEN headset i et build.
//
// Begge rigs (PlayerRIG.prefab og riget i Himlen.unity) har allerede BNG's
// VREmulator paa, fuldt konfigureret med "VRIF Emulator Actions". Den slaar
// kun til naar InputBridge.HMDActive er falsk, saa VR-spillet er uroert naar
// der ER et headset. Men den staar paa EditorOnly = true, og saa springer
// VREmulator.CheckPlayerControls() bevaegelsen over i et build (man kan se
// sig om, men ikke gaa). Det er det ene flag denne fil vender.
//
// Samme stil som PlayerInputSetup: typenavne + SerializedObject, ingen
// direkte reference til BNG, saa filen ikke kan braekke kompileringen.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HKI.Setup
{
    public static class DesktopModeSetup
    {
        const string RigPath = "Assets/Prefabs/PlayerRIG.prefab";
        const string HimlenPath = "Assets/Scenes/Himlen.unity";
        const string EmulatorTypeName = "VREmulator";

        [MenuItem("Tools/AI/Spiller/Desktop-tilstand/Tillad i builds (spil uden headset)", false, 200)]
        public static void EnableInBuilds() { Apply(false, "Desktop-tilstand tilladt i builds"); }

        [MenuItem("Tools/AI/Spiller/Desktop-tilstand/Kun i editoren (som foer)", false, 201)]
        public static void EditorOnlyAgain() { Apply(true, "Desktop-tilstand kun i editoren"); }

        [MenuItem("Tools/AI/Spiller/Desktop-tilstand/Vis status", false, 220)]
        public static void ShowStatus()
        {
            var log = new StringBuilder();
            var root = PrefabUtility.LoadPrefabContents(RigPath);
            if (root != null)
            {
                try { Describe(root, "PlayerRIG.prefab", log); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            WithHimlen(scene => { foreach (var go in scene.GetRootGameObjects()) Describe(go, "Himlen", log); return false; }, log);
            Report("Status", log);
        }

        // ---------------------------------------------------------------

        static void Apply(bool editorOnly, string title)
        {
            var log = new StringBuilder();

            var root = PrefabUtility.LoadPrefabContents(RigPath);
            if (root == null) { Debug.LogError("[Setup] kunne ikke aabne " + RigPath); return; }
            try
            {
                int n = SetEditorOnly(root, editorOnly, "PlayerRIG.prefab", log);
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, RigPath); AssetDatabase.SaveAssets(); log.Append("  gemt i ").Append(RigPath).Append('\n'); }
                else log.Append("  FEJL: ingen ").Append(EmulatorTypeName).Append(" i ").Append(RigPath).Append('\n');
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            WithHimlen(scene =>
            {
                int n = 0;
                foreach (var go in scene.GetRootGameObjects()) n += SetEditorOnly(go, editorOnly, "Himlen", log);
                if (n == 0) log.Append("  Himlen: ingen ").Append(EmulatorTypeName).Append(" fundet\n");
                return n > 0;
            }, log);

            log.Append('\n');
            log.Append(editorOnly
                ? "  Builds er nu VR-only igen. I editoren virker desktop-tilstand stadig.\n"
                : "  Et build uden headset kan nu spilles med tastatur og mus.\n" +
                  "  Med headset er intet aendret - emulatoren slaar kun til uden.\n");
            Report(title, log);
        }

        /// Koerer action paa Himlen. Er scenen allerede aaben, markeres den
        /// som aendret (gem selv). Ellers aabnes den additivt, gemmes og lukkes.
        static void WithHimlen(Func<Scene, bool> action, StringBuilder log)
        {
            var scene = SceneManager.GetSceneByPath(HimlenPath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen)
            {
                try { scene = EditorSceneManager.OpenScene(HimlenPath, OpenSceneMode.Additive); }
                catch (Exception e) { log.Append("  FEJL: kunne ikke aabne Himlen: ").Append(e.Message).Append('\n'); return; }
            }
            try
            {
                bool changed = action(scene);
                if (!changed) return;
                if (wasOpen)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    log.Append("  Himlen er aaben - markeret aendret, gem selv med Ctrl+S\n");
                }
                else
                {
                    EditorSceneManager.SaveScene(scene);
                    log.Append("  gemt i ").Append(HimlenPath).Append('\n');
                }
            }
            finally
            {
                if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static int SetEditorOnly(GameObject root, bool value, string where, StringBuilder log)
        {
            int n = 0;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != EmulatorTypeName) continue;
                var so = new SerializedObject(mb);
                var p = so.FindProperty("EditorOnly");
                if (p == null) { log.Append("  FEJL: EditorOnly-feltet findes ikke paa ").Append(PathOf(mb.transform)).Append('\n'); continue; }
                bool before = p.boolValue;
                p.boolValue = value;
                var en = so.FindProperty("EmulatorEnabled");
                if (en != null && !en.boolValue) { en.boolValue = true; log.Append("    EmulatorEnabled var slaaet fra - slaaet til\n"); }
                so.ApplyModifiedPropertiesWithoutUndo();
                log.Append("  ").Append(where).Append(": ").Append(PathOf(mb.transform))
                   .Append("   EditorOnly ").Append(before).Append(" -> ").Append(value).Append('\n');
                n++;
            }
            return n;
        }

        static void Describe(GameObject root, string where, StringBuilder log)
        {
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != EmulatorTypeName) continue;
                var so = new SerializedObject(mb);
                var eo = so.FindProperty("EditorOnly");
                var en = so.FindProperty("EmulatorEnabled");
                log.Append("  ").Append(where).Append(": ").Append(PathOf(mb.transform))
                   .Append("   aktiv=").Append(en != null && en.boolValue)
                   .Append("   kunEditor=").Append(eo != null && eo.boolValue).Append('\n');
            }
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

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts.ToArray());
        }
    }
}
