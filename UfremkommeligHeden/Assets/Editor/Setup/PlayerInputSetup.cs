// PlayerInputSetup - saetter hop, loeb og klipbord-toggle paa spillerens rig.
//
// Alt gaar gennem SerializedObject og typenavne frem for direkte referencer
// til BNG, saa denne fil ikke kan give compile-fejl hvis frameworket skiftes.
//
// Hovedrig: Assets/Prefabs/PlayerRIG.prefab, instantieret i TheBackgroundScene.
// Himlen.unity har sit eget rig bygget direkte i scenen - brug kommando 4 der.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HKI.Setup
{
    public static class PlayerInputSetup
    {
        const string RigPath = "Assets/Prefabs/PlayerRIG.prefab";

        // ControllerBinding i BNG: 0 None, 1 AButton, 2 AButtonDown,
        // 3 BButton, 4 BButtonDown ... 23 BackButton, 24 BackButtonDown
        const int AButton = 1;
        const int BButtonDown = 4;
        const int BackButtonDown = 24;   // venstre controllers menu-knap

        const string ToggleTypeName = "ToggleObjectOnControllerButton";
        const string OldToggleTypeName = "ToggleActiveOnInputAction";

        [MenuItem("Tools/AI/Spiller/Hop paa B, loeb paa A", false, 100)]
        public static void SetupJumpSprint()
        {
            var log = new StringBuilder();
            var root = PrefabUtility.LoadPrefabContents(RigPath);
            if (root == null) { Debug.LogError("[Setup] kunne ikke aabne " + RigPath); return; }
            try
            {
                int n = ApplyJumpSprint(root, log);
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, RigPath); AssetDatabase.SaveAssets(); log.Append("  gemt i ").Append(RigPath).Append('\n'); }
                else log.Append("  fandt ingen SmoothLocomotion\n");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Report("Hop og loeb", log);
        }

        [MenuItem("Tools/AI/Spiller/Klipbord til og fra med menu-knappen", false, 101)]
        public static void SetupMenuToggle()
        {
            var log = new StringBuilder();
            var root = PrefabUtility.LoadPrefabContents(RigPath);
            if (root == null) { Debug.LogError("[Setup] kunne ikke aabne " + RigPath); return; }
            try
            {
                int n = ApplyMenuToggle(root, log);
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, RigPath); AssetDatabase.SaveAssets(); log.Append("  gemt i ").Append(RigPath).Append('\n'); }
                else log.Append("  fandt intet objekt ved navn DebugMenu\n");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            log.Append("\n  Hvis klipbordet stadig er fremme i scenen, staar der en\n");
            log.Append("  m_IsActive-override. Hoejreklik DebugMenu -> Prefab -> Revert.\n");
            Report("Klipbord-toggle", log);
        }

        [MenuItem("Tools/AI/Spiller/Begge dele paa én gang", false, 102)]
        public static void SetupAll() { SetupJumpSprint(); SetupMenuToggle(); }

        [MenuItem("Tools/AI/Spiller/Saet op i den aabne scene", false, 120)]
        public static void SetupOpenScene()
        {
            var log = new StringBuilder();
            int rigs = 0, menus = 0;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!sc.isLoaded) continue;
                bool touched = false;
                foreach (var go in sc.GetRootGameObjects())
                {
                    int a = ApplyJumpSprint(go, log);
                    int b = ApplyMenuToggle(go, log);
                    rigs += a; menus += b;
                    if (a + b > 0) touched = true;
                }
                if (touched) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
            }
            log.Append('\n').Append("  ").Append(rigs).Append(" rig(s) og ").Append(menus).Append(" klipbord(er).\n");
            log.Append("  Scenen er markeret aendret - gem selv med Ctrl+S.\n");
            Report("Aaben scene", log);
        }

        // ---------------------------------------------------------------

        static int ApplyJumpSprint(GameObject root, StringBuilder log)
        {
            int n = 0;
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "SmoothLocomotion") continue;
                var so = new SerializedObject(mb);
                SetSingleEnum(so, "JumpInput", BButtonDown, log, "hop");
                SetSingleEnum(so, "SprintInput", AButton, log, "loeb");
                so.ApplyModifiedPropertiesWithoutUndo();
                log.Append("    paa ").Append(PathOf(mb.transform)).Append('\n');
                n++;
            }
            return n;
        }

        static int ApplyMenuToggle(GameObject root, StringBuilder log)
        {
            var newType = Type.GetType(ToggleTypeName + ", Assembly-CSharp");
            if (newType == null) { log.Append("  FEJL: ").Append(ToggleTypeName).Append(" findes ikke - er den kompileret?\n"); return 0; }
            var oldType = Type.GetType("BNG." + OldToggleTypeName + ", Assembly-CSharp");

            int n = 0;
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name != "DebugMenu") continue;
                var holder = tr.parent != null ? tr.parent : tr;

                // fjern den gamle InputAction-baserede toggle vi proevede foerst
                if (oldType != null)
                {
                    var stale = holder.GetComponent(oldType);
                    if (stale != null) { UnityEngine.Object.DestroyImmediate(stale, true); log.Append("    fjernede ").Append(OldToggleTypeName).Append('\n'); }
                }

                var comp = holder.GetComponent(newType);
                if (comp == null) comp = holder.gameObject.AddComponent(newType);

                var so = new SerializedObject(comp);
                var btn = so.FindProperty("Button");
                var obj = so.FindProperty("ToggleObject");
                if (btn != null) { if (btn.propertyType == SerializedPropertyType.Enum) btn.enumValueIndex = BackButtonDown; else btn.intValue = BackButtonDown; }
                if (obj != null) obj.objectReferenceValue = tr.gameObject;
                so.ApplyModifiedPropertiesWithoutUndo();

                if (tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
                log.Append("    klipbord ").Append(PathOf(tr)).Append("   knap: BackButtonDown (venstre menu)\n");
                n++;
            }
            return n;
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

        static bool SetSingleEnum(SerializedObject so, string field, int value, StringBuilder log, string label)
        {
            var p = so.FindProperty(field);
            if (p == null || !p.isArray) { log.Append("  FEJL: ").Append(field).Append(" mangler eller er ikke en liste\n"); return false; }
            p.arraySize = 1;
            var e = p.GetArrayElementAtIndex(0);
            if (e.propertyType == SerializedPropertyType.Enum) e.enumValueIndex = value; else e.intValue = value;
            string shown = (e.propertyType == SerializedPropertyType.Enum && value < e.enumDisplayNames.Length) ? e.enumDisplayNames[value] : value.ToString();
            log.Append("  ").Append(label).Append(": ").Append(field).Append(" = ").Append(shown).Append('\n');
            return true;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Insert(0, t.name); t = t.parent; }
            return string.Join("/", parts.ToArray());
        }
    }
}
