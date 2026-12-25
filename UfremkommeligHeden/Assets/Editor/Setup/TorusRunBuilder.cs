// Bygger minispillet i RollMyBall. Kan koeres igen saa tit man vil: den fjerner
// sin egen gamle bane foerst. Aendringer man selv har lavet under
// "RollMyBall - torus" gaar tabt ved en ny bygning; alt andet i scenen beholdes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HKI.Setup
{
    public static class TorusRunBuilder
    {
        const string ScenePath = "Assets/Scenes/RollMyBall.unity";
        const string Folder = "Assets/Scenes/RollMyBall";
        const string RootName = "RollMyBall - torus";
        const string Synty = "Assets/Procedural Worlds/Gaia/Asset Samples/Synty Studios/";
        const float Ring = 60f, Tube = 15f;

        // De gamle proeveting fra foer torussen
        static readonly string[] OldRoots = { "Cube", "Cube (1)", "Cube (2)", "Cube (3)", "Plane", "Sphere" };

        [MenuItem("Tools/AI/RollMyBall/Byg torus-banen", false, 300)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("RollMyBall", "Stop Play foerst.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var log = new StringBuilder("RollMyBall  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                BuildIn(scene, log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                log.AppendLine("FAERDIG - scenen er gemt.");
                Debug.Log("[RollMyBall] Banen er bygget. Tryk Play.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("rollmyball.txt"), log.ToString());
            }
        }

        /// Tilfoejer kun portalen, saa egne justeringer af banen bliver bevaret.
        [MenuItem("Tools/AI/RollMyBall/Saet udgangsportalen ind", false, 301)]
        public static void AddExitOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("RollMyBall", "Stop Play foerst.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new StringBuilder("Udgangsportal  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var run = UnityEngine.Object.FindAnyObjectByType<TorusRun>();
                var holder = run != null ? run.transform.Find("Skabeloner") : null;
                if (holder == null) throw new Exception("Fandt ikke banen. Koer 'Byg torus-banen' foerst.");
                Exit(run, holder, log);
                EditorUtility.SetDirty(run);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("FAERDIG - scenen er gemt.");
                Debug.Log("[RollMyBall] Udgangsportalen er sat ind.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.AppendAllText(HKI.AiBridge.AiBridge.PathFor("rollmyball.txt"), log.ToString());
            }
        }

        /// Tilfoejer verdenerne der laases op undervejs, uden at roere resten af banen.
        [MenuItem("Tools/AI/RollMyBall/Tilfoej verdener med elevernes modeller", false, 302)]
        public static void AddWorldsOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("RollMyBall", "Stop Play foerst.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new StringBuilder("Verdener  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var run = UnityEngine.Object.FindAnyObjectByType<TorusRun>();
                var holder = run != null ? run.transform.Find("Skabeloner") : null;
                if (holder == null) throw new Exception("Fandt ikke banen. Koer 'Byg torus-banen' foerst.");
                Worlds(run, holder, log);
                EditorUtility.SetDirty(run);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                log.AppendLine("FAERDIG - scenen er gemt.");
                Debug.Log("[RollMyBall] Verdenerne er tilfoejet. Se .ai/rollmyball.txt for hvad der blev sprunget over.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.AppendAllText(HKI.AiBridge.AiBridge.PathFor("rollmyball.txt"), log.ToString());
            }
        }

        // Alt over disse graenser springes over. Tunge elevmodeller fik galleriet til at fryse i VR.
        const int MaxRenderers = 12, MaxTriangles = 12000;

        static void Worlds(TorusRun run, Transform holder, StringBuilder log)
        {
            var old = holder.Find("Verdener");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            run.obstacleTypes.RemoveAll(o => o.from > 0f || o.template == null);
            var h = Child(holder, "Verdener", Vector3.zero);
            const string M = "Assets/Models/";

            // sti, hoejde, stoerste bredde, fra sekund, verden
            const string a = "Landsbyen";
            Model(run, h, Synty + "SM_POLYGON_Bld_Village_01_A.prefab", 6f, 7f, 30f, a, log);
            Model(run, h, Synty + "SM_POLYGON_Bld_Village_01_B.prefab", 6f, 7f, 30f, a, log);
            Model(run, h, M + "low poly cow2.fbx", 1.9f, 3f, 30f, a, log);
            Model(run, h, M + "alexander t\u00f8nde.fbx", 1.4f, 1.5f, 30f, a, log);
            Model(run, h, M + "Mohammed bil5.fbx", 2.2f, 5f, 30f, a, log);
            Model(run, h, M + "Joseph-modeller/Diorama/diorama bil 1 .fbx", 2.2f, 5f, 30f, a, log);
            Model(run, h, M + "Rasmus/foxRasmus.fbx", 2.2f, 3.5f, 30f, a, log);
            Model(run, h, M + "Hede-modeller/Svamp/Svamp.fbx", 4f, 4f, 30f, a, log);

            const string b = "Galleriet";
            Model(run, h, M + "Amogus.fbx", 3f, 3f, 75f, b, log);
            Model(run, h, M + "OWL9export 1.fbx", 3f, 3f, 75f, b, log);
            Model(run, h, M + "flodhj\u00f8rning_Final2.fbx", 3f, 5f, 75f, b, log);
            Model(run, h, M + "Magnus the Low poly Dino2.fbx", 4f, 5f, 75f, b, log);
            Model(run, h, M + "Joseph kiste.fbx", 1.6f, 2.5f, 75f, b, log);
            Model(run, h, M + "Joseph-modeller/Fast Food/Fast food.fbx", 2.5f, 4f, 75f, b, log);
            Model(run, h, M + "Donut_002.fbx", 3f, 4f, 75f, b, log);
            Model(run, h, M + "Bow_pin-flat.fbx", 4f, 2f, 75f, b, log);
            Model(run, h, M + "tromme final nr3.fbx", 2.5f, 3.5f, 75f, b, log);
            Model(run, h, M + "inuk tronstol.fbx", 4f, 3.5f, 75f, b, log);
            Model(run, h, M + "safe2.fbx", 2.5f, 2.5f, 75f, b, log);

            const string c = "Rummet";
            Model(run, h, M + "Joseph-modeller/Raket bl\u00e5.fbx", 9f, 4f, 130f, c, log);
            Model(run, h, M + "Hede-modeller/LP Spaceship/ep1 spaceship.fbx", 4f, 7f, 130f, c, log);
            Model(run, h, M + "G-dash/Geometry Dash Ship fugl V3-roteret.fbx", 4f, 6f, 130f, c, log);
            Model(run, h, M + "Joseph-modeller/pirat skib/pirate ship.fbx", 8f, 7f, 130f, c, log);
            Model(run, h, M + "Low Poly MechAlexander .fbx", 8f, 6f, 130f, c, log);
            Model(run, h, M + "Patrik/obelisk.fbx", 9f, 4f, 130f, c, log);
            Model(run, h, M + "Patrik/teleport stone cirkel2.fbx", 4f, 7f, 130f, c, log);
            Model(run, h, M + "Jonas K/bacteriophagefbx.fbx", 6f, 5f, 130f, c, log);

            const string d = "Kaempernes by";
            Model(run, h, M + "Rasmus/sky high nyc building lowpoly.fbx", 22f, 7f, 200f, d, log);
            Model(run, h, M + "Low Poly s\u00f8jler.fbx", 10f, 6f, 200f, d, log);
            Model(run, h, M + "OliverB/PS5/ps5-dominos-v3.3.fbx", 10f, 5f, 200f, d, log);
            Model(run, h, M + "Mathilde/Mathilde - Ruin Dims2.fbx", 7f, 7f, 200f, d, log);
            Model(run, h, M + "Hammer oscar001.fbx", 8f, 5f, 200f, d, log);
            Model(run, h, M + "Hede-modeller/MV101/MV101sword.fbx", 10f, 4f, 200f, d, log);
            Model(run, h, M + "Sv\u00e6rd Camilla.M.fbx", 9f, 3f, 200f, d, log);
        }

        static void Model(TorusRun run, Transform holder, string path, float height, float maxWidth,
                          float from, string world, StringBuilder log)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            Transform pivot = null;
            try
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { log.AppendLine("  sprunget over " + name + ": findes ikke her"); return; }

                // Indlejrede materialer fra foer URP er pink. En genimport laver dem til URP.
                if (HasOldMaterial(asset))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }

                int renderers = 0; long triangles = 0;
                foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    renderers++;
                    for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) triangles += mf.sharedMesh.GetIndexCount(i) / 3;
                }
                if (renderers == 0 || renderers > MaxRenderers || triangles > MaxTriangles)
                {
                    log.AppendLine("  sprunget over " + name + ": " + renderers + " dele, " + triangles + " trekanter");
                    return;
                }

                pivot = Child(holder, name, Vector3.zero);
                var model = UnityEngine.Object.Instantiate(asset, pivot);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;

                // Kun det der skal ses. To omgange, fordi nogle komponenter kraever hinanden.
                for (int pass = 0; pass < 2; pass++)
                    foreach (var c in model.GetComponentsInChildren<Component>(true))
                        if (c != null && !(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer))
                            UnityEngine.Object.DestroyImmediate(c);

                var b = Measure(model);
                int thin = (b.size.x < 0.0001f ? 1 : 0) + (b.size.y < 0.0001f ? 1 : 0) + (b.size.z < 0.0001f ? 1 : 0);
                if (thin > 0) throw new Exception("oedelagte maal " + b.size);
                model.transform.localScale *= Mathf.Min(height / b.size.y, maxWidth / Mathf.Max(b.size.x, b.size.z));
                b = Measure(model);
                var o = pivot.position;
                model.transform.position += new Vector3(o.x - b.center.x, o.y - b.min.y - 0.12f, o.z - b.center.z);

                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        if (IsOld(mats[i])) mats[i] = Replacement(name + " " + i, mats[i]);
                    r.sharedMaterials = mats;
                }
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

                run.obstacleTypes.Add(new TorusRun.ObstacleType
                {
                    template = pivot.gameObject,
                    radius = Mathf.Max(0.4f, (b.size.x + b.size.z) * 0.25f * 0.9f),
                    height = b.size.y,
                    weight = 1.5f,
                    from = from,
                    world = world
                });
                log.AppendLine("  " + world + ": " + name + "  " + b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") +
                               " x " + b.size.z.ToString("0.0") + " m, " + renderers + " dele, " + triangles + " trekanter");
            }
            catch (Exception e)
            {
                // En daarlig model maa ikke stoppe resten
                if (pivot != null) UnityEngine.Object.DestroyImmediate(pivot.gameObject);
                log.AppendLine("  sprunget over " + name + ": " + e.Message);
            }
        }

        static bool IsOld(Material m)
        {
            if (m == null || m.shader == null) return true;
            var n = m.shader.name;
            return n == "Standard" || n.StartsWith("Standard (", StringComparison.Ordinal) || n.StartsWith("Autodesk", StringComparison.Ordinal)
                || n.StartsWith("Legacy Shaders/", StringComparison.Ordinal) || n == "Hidden/InternalErrorShader";
        }

        static bool HasOldMaterial(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (IsOld(m)) return true;
            return false;
        }

        static Material Replacement(string name, Material old)
        {
            foreach (var bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '_');
            var color = old != null && old.HasProperty("_Color") ? old.GetColor("_Color") : new Color(0.7f, 0.7f, 0.7f);
            var tex = old != null && old.HasProperty("_MainTex") ? old.GetTexture("_MainTex") as Texture2D : null;
            return MakeMaterial(name, tex, color, 0.2f, 0f);
        }

        /// Samme portal som i TutorialScenen, men uden trigger og sceneskifter:
        /// TorusRun afgoer selv hvornaar kuglen triller igennem.
        static void Exit(TorusRun run, Transform holder, StringBuilder log)
        {
            var old = holder.Find("Udgang");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Portal 2021 plus.prefab");
            if (prefab == null) { log.AppendLine("  MANGLER Portal 2021 plus.prefab - ingen udgang"); return; }

            var pivot = Child(holder, "Udgang", Vector3.zero);
            var model = UnityEngine.Object.Instantiate(prefab, pivot);
            model.name = "Portal";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // skiltet vender mod spilleren
            foreach (var s in model.GetComponentsInChildren<Portal2021SceneSwitcher>(true)) UnityEngine.Object.DestroyImmediate(s);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            // Det stoerste skilt er navnet, resten er beskrivelsen
            TMP_Text title = null;
            foreach (var t in model.GetComponentsInChildren<TMP_Text>(true))
                if (title == null || t.fontSize > title.fontSize) title = t;
            foreach (var t in model.GetComponentsInChildren<TMP_Text>(true)) t.text = t == title ? "Hjem" : "";

            var b = Measure(model);
            if (b.size.y < 0.001f) throw new Exception("Portalen har ingen maal");
            model.transform.localScale *= 5f / b.size.y;
            b = Measure(model);
            var o = pivot.position;
            model.transform.position += new Vector3(o.x - b.center.x, o.y - b.min.y - 0.1f, o.z - b.center.z);

            run.exitTemplate = pivot.gameObject;
            run.exitRadius = Mathf.Max(1.2f, b.size.x * 0.4f);
            log.AppendLine("  udgang: " + b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0") + " m");
        }

        static void BuildIn(Scene scene, StringBuilder log)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                bool old = go.name == RootName || go.name.StartsWith("XR Rig Rigidbody", StringComparison.Ordinal)
                           || Array.IndexOf(OldRoots, go.name) >= 0;
                if (!old) continue;
                log.AppendLine("  fjernet " + go.name);
                UnityEngine.Object.DestroyImmediate(go);
            }

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scenes", "RollMyBall");

            var torusMat = MakeMaterial("Torus", MakeTexture("Torus", 256, 1024, TorusPixel), Color.white, 0.1f, 0f);
            var ballMat = MakeMaterial("Kugle", MakeTexture("Kugle", 256, 128, BallPixel), Color.white, 0.7f, 0f);
            var coinMat = MakeMaterial("Moent", null, new Color(1f, 0.78f, 0.15f), 0.8f, 0.6f);
            var plateMat = MakeMaterial("Platform", null, new Color(0.16f, 0.18f, 0.24f), 0.4f, 0f);

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            var run = root.AddComponent<TorusRun>();
            run.ringRadius = Ring;
            run.tubeRadius = Tube;

            // Torussen. "Rul" sidder i roerets midte lige under kuglen, "Drej" i ringens centrum.
            run.roll = Child(root.transform, "Rul (rundt om roeret)", new Vector3(0f, -Tube, 0f));
            run.spin = Child(run.roll, "Drej (rundt om aksen)", new Vector3(0f, Ring, 0f));
            var torus = new GameObject("Torus", typeof(MeshFilter), typeof(MeshRenderer));
            torus.transform.SetParent(run.spin, false);
            torus.GetComponent<MeshFilter>().sharedMesh = TorusMesh();
            var tr = torus.GetComponent<MeshRenderer>();
            tr.sharedMaterial = torusMat;
            tr.shadowCastingMode = ShadowCastingMode.Off;

            // Kuglen
            var ball = Primitive(PrimitiveType.Sphere, "Kugle", root.transform, ballMat);
            ball.transform.localPosition = new Vector3(0f, run.ballRadius, 0f);
            ball.transform.localScale = Vector3.one * run.ballRadius * 2f;
            run.ball = ball.transform;

            // Spillerens plads: en lille plade bag kuglen, med et stort usynligt gulv
            run.standPoint = Child(root.transform, "Spillerplads", new Vector3(0f, 1.5f, -7f));
            var plate = Primitive(PrimitiveType.Cylinder, "Plade", run.standPoint, plateMat);
            plate.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            plate.transform.localScale = new Vector3(2.2f, 0.05f, 2.2f);
            var floor = Child(run.standPoint, "Usynligt gulv", new Vector3(0f, -0.5f, 0f));
            floor.gameObject.AddComponent<BoxCollider>().size = new Vector3(12f, 1f, 12f);

            // Testkamera, kun naar scenen koeres alene
            var testRig = Child(run.standPoint, "Testkamera (kun naar scenen koeres alene)", Vector3.zero);
            var camGo = new GameObject("Kamera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(testRig, false);
            camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            camGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            var cam = camGo.GetComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 2500f;
            testRig.gameObject.SetActive(false);
            run.testCamera = testRig.gameObject;

            // Tekst. Staar bag det sted hvor forhindringer er sunket i jorden.
            run.hud = MakeText(root.transform, "Point og liv", new Vector3(0f, 4.35f, -3f), 1.6f);
            run.message = MakeText(root.transform, "Besked", new Vector3(0f, 3.4f, -3f), 3.2f);

            Templates(run, root.transform, coinMat, log);
            SceneStuff(scene, run.standPoint.position, log);

            EditorUtility.SetDirty(run);
        }

        // ---------------------------------------------------------------
        // Skabeloner

        static void Templates(TorusRun run, Transform root, Material coinMat, StringBuilder log)
        {
            var holder = Child(root, "Skabeloner", Vector3.zero);
            holder.gameObject.SetActive(false);

            // sti, hoejde, stoerste bredde, ramme-radius (0 = maal den), vaegt
            Add(run, holder, Synty + "SM_POLYGON_Tree_01_A.prefab", 6f, 5f, 0.7f, 2f, log);
            Add(run, holder, Synty + "SM_POLYGON_Tree_01_B.prefab", 6.5f, 5f, 0.7f, 2f, log);
            Add(run, holder, Synty + "SM_POLYGON_Tree_02_A.prefab", 5.5f, 5f, 0.7f, 2f, log);
            Add(run, holder, Synty + "SM_POLYGON_Tree_02_B.prefab", 7f, 5f, 0.7f, 2f, log);
            Add(run, holder, Synty + "SM_POLYGON_Bld_House_01_A.prefab", 5.5f, 6f, 0f, 1.2f, log);
            Add(run, holder, Synty + "SM_POLYGON_Bld_House_01_B.prefab", 5.5f, 6f, 0f, 1.2f, log);
            Add(run, holder, Synty + "SM_POLYGON_Rock_01_A.prefab", 1.5f, 3f, 0f, 1.5f, log);
            Add(run, holder, Synty + "SM_POLYGON_Rock_02_A.prefab", 1.5f, 3f, 0f, 1.5f, log);
            Add(run, holder, Synty + "SM_POLYGON_Bush_01_A.prefab", 1.3f, 2.4f, 0f, 1f, log);
            Add(run, holder, Synty + "SM_POLYGON_Bush_01_B.prefab", 1.3f, 2.4f, 0f, 1f, log);

            // Moent: en flad cylinder paa hoejkant
            var coin = Child(holder, "Moent", Vector3.zero);
            var disc = Primitive(PrimitiveType.Cylinder, "Skive", coin, coinMat);
            disc.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = new Vector3(0.9f, 0.06f, 0.9f);
            disc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            run.coinTemplate = coin.gameObject;

            Exit(run, holder, log);
            Worlds(run, holder, log);
        }

        static void Add(TorusRun run, Transform holder, string path, float height, float maxWidth,
                        float radius, float weight, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var name = Path.GetFileNameWithoutExtension(path);
            var pivot = Child(holder, name, Vector3.zero);
            GameObject model;
            if (prefab != null)
            {
                model = UnityEngine.Object.Instantiate(prefab, pivot);
            }
            else
            {
                // Gaias eksempler ligger ikke paa alle maskiner - saa hellere en kasse end ingenting
                log.AppendLine("  MANGLER " + path + " - bruger en kasse");
                model = GameObject.CreatePrimitive(PrimitiveType.Cube);
                model.transform.SetParent(pivot, false);
                model.GetComponent<Renderer>().sharedMaterial =
                    MakeMaterial("Kasse", null, new Color(0.7f, 0.35f, 0.25f), 0.2f, 0f);
            }
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var b = Measure(model);
            float width = Mathf.Max(b.size.x, b.size.z);
            if (b.size.y < 0.001f || width < 0.001f)
            {
                log.AppendLine("  SPRUNGET OVER " + name + ": modellen har ingen maal");
                UnityEngine.Object.DestroyImmediate(pivot.gameObject);
                return;
            }
            float k = Mathf.Min(height / b.size.y, maxWidth / width);
            model.transform.localScale *= k;

            // Saet bunden i nulpunktet, lidt ned i jorden fordi overfladen buer
            b = Measure(model);
            var origin = pivot.position;
            model.transform.position += new Vector3(origin.x - b.center.x, origin.y - b.min.y - 0.12f, origin.z - b.center.z);

            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

            run.obstacleTypes.Add(new TorusRun.ObstacleType
            {
                template = pivot.gameObject,
                radius = radius > 0f ? radius : (b.size.x + b.size.z) * 0.25f * 0.9f,
                height = b.size.y,
                weight = weight
            });
            log.AppendLine("  " + name + ": " + b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0") + " m");
        }

        internal static Bounds Measure(GameObject go)
        {
            // Skabelonerne er slaaet fra, og saa er renderer.bounds ikke til at
            // stole paa. Regn fra meshene i stedet.
            bool any = false;
            var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = mf.transform.TransformPoint(corner);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                    else b.Encapsulate(w);
                }
            }
            return b;
        }

        // ---------------------------------------------------------------
        // Resten af scenen

        static void SceneStuff(Scene scene, Vector3 stand, StringBuilder log)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name.StartsWith("SceneStuff", StringComparison.Ordinal))
                {
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                        if (t.name == "EnterSceneTPLocation")
                        {
                            t.position = stand + Vector3.up * 1.2f;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                            log.AppendLine("  spilleren lander nu paa pladen");
                        }

                    // Leder alle objekter i spillet igennem hver frame. Her kan intet falde vaek.
                    var remove = go.GetComponent<RemoveByDistance>();
                    if (remove != null)
                    {
                        remove.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(remove);
                        log.AppendLine("  RemoveByDistance slaaet fra i denne scene");
                    }
                }
                else if (go.name.StartsWith("Musik Tablet", StringComparison.Ordinal))
                {
                    go.transform.position = stand + new Vector3(0.8f, 0.4f, 0.3f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                }
            }

            // Fast omgivelseslys, saa scenen ikke afhaenger af de slettede lysdata
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.60f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.28f, 0.30f);
        }

        // ---------------------------------------------------------------
        // Assets

        static Mesh TorusMesh()
        {
            const int A = 192, B = 48;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i <= A; i++)
                for (int j = 0; j <= B; j++)
                {
                    float phi = 360f * i / A, theta = 360f * j / B;
                    var p = TorusRun.Point(Ring, Tube, phi, theta);
                    v.Add(p);
                    n.Add((p - TorusRun.Point(Ring, 0f, phi, theta)).normalized);
                    uv.Add(new Vector2(24f * i / A, (float)j / B));
                }
            int w = B + 1;
            for (int i = 0; i < A; i++)
                for (int j = 0; j < B; j++)
                {
                    int a = i * w + j, ph = a + w, th = a + 1, both = ph + 1;
                    tri.Add(a); tri.Add(ph); tri.Add(th);
                    tri.Add(th); tri.Add(ph); tri.Add(both);
                }

            var path = Folder + "/Torus.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "Torus";
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // u = frem (gentages 24 gange), v = rundt om roeret (0 = indersiden, 0.5 = ydersiden)
        static Color TorusPixel(float u, float v)
        {
            float outside = 0.5f - 0.5f * Mathf.Cos(v * 2f * Mathf.PI);
            var c = Color.Lerp(new Color(0.33f, 0.60f, 0.30f), new Color(0.86f, 0.52f, 0.24f),
                               Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, outside)));
            // Skakfelter giver fornemmelse af fart
            bool dark = (Mathf.FloorToInt(u * 2f) + Mathf.FloorToInt(v * 24f)) % 2 == 0;
            c *= dark ? 0.88f : 1.04f;
            // Stiplet midterlinje paa inderside og yderside
            float line = Mathf.Min(Mathf.Min(v, 1f - v), Mathf.Abs(v - 0.5f));
            if (line < 0.0025f && u < 0.5f) c = new Color(0.95f, 0.95f, 0.9f);
            c.a = 1f;
            return c;
        }

        static Color BallPixel(float u, float v)
        {
            int stripe = Mathf.FloorToInt(u * 6f) % 3;
            if (v < 0.08f || v > 0.92f) return Color.white;
            return stripe == 0 ? new Color(0.90f, 0.20f, 0.25f)
                 : stripe == 1 ? new Color(0.97f, 0.97f, 0.95f)
                 : new Color(0.15f, 0.45f, 0.90f);
        }

        static Texture2D MakeTexture(string name, int w, int h, Func<float, float, Color> pixel)
        {
            var path = Folder + "/" + name + ".png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels(px);
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material MakeMaterial(string name, Texture2D tex, Color color, float smooth, float glow)
        {
            var path = Folder + "/" + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new Exception("Fandt ikke URP Lit. Er URP aktiv?");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", color * glow);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------

        static Transform Child(Transform parent, string name, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static TMP_Text MakeText(Transform parent, string name, Vector3 pos, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(8f, 2f);
            go.transform.localPosition = pos;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.text = "";
            return t;
        }
    }
}
