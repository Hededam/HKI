// Goer elevens parkourbane i JumpingScene spilbar med VR-riget. Tilfoejer kun eet
// objekt, "Parkour (VR)", og roerer ikke elevens bane. Kan koeres igen.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HKI.Setup
{
    public static class ParkourBuilder
    {
        const string ScenePath = "Assets/Scenes/JumpingScene.unity";
        const string RootName = "Parkour (VR)";

        // Platforme direkte under "Level" der bliver til checkpoints
        static readonly string[] Checkpoints =
        {
            "Cube (6)", "Cube (2)", "Cube (14)", "Cube (17)", "Cube (20)", "Cube (22)", "Cube (24)",
            "Cube (26)", "Cube (29)", "Cube (46)", "Cube (60)", "Cube (62)", "Cube (67)", "Cube (78)", "Cube (79)"
        };

        [MenuItem("Tools/AI/JumpingScene/Goer banen spilbar", false, 310)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("JumpingScene", "Stop Play foerst.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var log = new StringBuilder("JumpingScene  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                BuildIn(scene, log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("FAERDIG - scenen er gemt.");
                Debug.Log("[Parkour] Banen er klar. Start fra TheBackgroundScene.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("parkour.txt"), log.ToString());
            }
        }

        static void BuildIn(Scene scene, StringBuilder log)
        {
            Transform level = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) UnityEngine.Object.DestroyImmediate(go);
                else if (go.name == "Level") level = go.transform;
            }
            if (level == null) throw new Exception("Fandt ikke objektet Level");

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var run = root.AddComponent<ParkourRun>();

            run.startPlatform = Direct(level, "Cube");
            if (run.startPlatform == null) throw new Exception("Fandt ikke startplatformen");
            foreach (var name in Checkpoints)
            {
                var t = Direct(level, name);
                if (t == null || t.GetComponent<Collider>() == null || t.CompareTag("Kill"))
                {
                    log.AppendLine("  MANGLER checkpoint " + name);
                    continue;
                }
                run.checkpoints.Add(t);
                log.AppendLine("  checkpoint " + name + " ved " + t.position);
            }

            AddGoal(run, Direct(level, "Goal"), "Det nederste m\u00e5l", 40, log);
            AddGoal(run, Direct(level, "Cube (97)"), "Toppen", 100, log);

            // Portaler hjem. Hver faar sin egen lille platform, saa elevens klodser er i fred.
            Portal(root.transform, run.startPlatform, Vector3.back, log);
            foreach (var g in run.goals)
                Portal(root.transform, g.transform, g.name == "Goal" ? Vector3.right : Vector3.back, log);

            EditorUtility.SetDirty(run);
        }

        static Transform Direct(Transform parent, string name)
        {
            foreach (Transform t in parent) if (t.name == name) return t;
            return null;
        }

        static void AddGoal(ParkourRun run, Transform t, string name, int xp, StringBuilder log)
        {
            var goal = t != null ? t.GetComponent<Goal>() : null;
            if (goal == null) { log.AppendLine("  MANGLER maal: " + name); return; }
            run.goals.Add(goal);
            run.goalNames.Add(name);
            run.goalXp.Add(xp);
            log.AppendLine("  maal " + t.name + " ved " + t.position);
        }

        static void Portal(Transform root, Transform beside, Vector3 way, StringBuilder log)
        {
            var b = beside.GetComponent<Collider>().bounds;
            float reach = Mathf.Abs(Vector3.Dot(b.extents, way)) + 1.5f;
            var top = new Vector3(b.center.x, b.max.y, b.center.z) + way * reach;

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Portal-platform";
            plate.transform.SetParent(root, false);
            plate.transform.position = top + Vector3.down * 0.25f;
            plate.transform.localScale = new Vector3(3f, 0.5f, 3f);
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/RollMyBall/Platform.mat");
            if (mat != null) plate.GetComponent<Renderer>().sharedMaterial = mat;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Portal 2021 plus.prefab");
            if (prefab == null) { log.AppendLine("  MANGLER Portal 2021 plus.prefab"); return; }
            var portal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            portal.name = "Portal hjem";
            portal.transform.rotation = Quaternion.LookRotation(-way);   // skiltet vender ind mod banen
            portal.transform.position = top + way * 0.8f;
            var m = TorusRunBuilder.Measure(portal);
            portal.transform.position += Vector3.up * (top.y - m.min.y);

            var switcher = portal.GetComponentInChildren<Portal2021SceneSwitcher>(true);
            if (switcher == null) throw new Exception("Portalen har ingen Portal2021SceneSwitcher");
            switcher.sceneToUnload = "JumpingScene";
            switcher.sceneToLoad = "TutorialScenen";
            PrefabUtility.RecordPrefabInstancePropertyModifications(switcher);

            TMP_Text title = null;
            foreach (var t in portal.GetComponentsInChildren<TMP_Text>(true))
                if (title == null || t.fontSize > title.fontSize) title = t;
            foreach (var t in portal.GetComponentsInChildren<TMP_Text>(true))
            {
                t.text = t == title ? "Hjem" : "";
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
            bool trigger = false;
            foreach (var c in switcher.GetComponentsInChildren<Collider>(true)) trigger |= c.isTrigger;
            log.AppendLine("  portal ved " + portal.transform.position + (trigger ? "" : "  ADVARSEL: ingen trigger"));
        }
    }
}
