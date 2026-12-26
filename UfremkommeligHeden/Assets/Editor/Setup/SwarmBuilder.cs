// Bygger Swarm: lobbyen (scenen Swarm) og banen (scenen SwarmRuntime). Kan
// koeres igen saa tit man vil. Den laver kun om paa objekterne "Swarm - lobby" og
// "Swarm - bane"; alt gammelt i de to scener bliver slaaet fra, ikke slettet.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HKI.Setup
{
    public static class SwarmBuilder
    {
        const string LobbyPath = "Assets/Scenes/Swarm.unity";
        const string ArenaPath = "Assets/Scenes/SwarmRuntime.unity";
        const string Folder = "Assets/Scenes/SwarmRuntime/Nyt";
        const string GrenadePath = "Assets/Prefabs/Swarm/Granat.prefab";
        const string LobbyRoot = "Swarm - lobby";
        const string ArenaRoot = "Swarm - bane";
        const string Spiders = "Assets/InfinityPBR/_InfinityPBR - Spiders/";
        const string Battle = "Assets/Legendary Creature_Battle Spider/";
        const string Bng = "Assets/BNG Framework/Prefabs/";
        const string Models = "Assets/Models/";
        const float Radius = 25f;
        const int MaxRenderers = 12, MaxTriangles = 12000;

        static StringBuilder log;

        [MenuItem("Tools/AI/Swarm/Byg lobby og bane", false, 320)]
        public static void Build()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            log = new StringBuilder("Swarm  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                Folders();
                var grenade = Grenade();
                SwarmSoundSetup.Grenade(grenade, log);

                var arena = EditorSceneManager.OpenScene(ArenaPath, OpenSceneMode.Single);
                log.AppendLine("BANE");
                BuildArena(arena, grenade);
                EditorSceneManager.MarkSceneDirty(arena);
                EditorSceneManager.SaveScene(arena);

                var lobby = EditorSceneManager.OpenScene(LobbyPath, OpenSceneMode.Single);
                log.AppendLine("LOBBY");
                BuildLobby(lobby, grenade);
                EditorSceneManager.MarkSceneDirty(lobby);
                EditorSceneManager.SaveScene(lobby);
                AssetDatabase.SaveAssets();
                log.AppendLine("FAERDIG - begge scener er gemt.");
                Debug.Log("[Swarm] Lobby og bane er bygget. Koer Tools -> AI -> Swarm -> Proev Swarm nu.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("swarm.txt"), log.ToString());
            }
        }

        [MenuItem("Tools/AI/Swarm/Aabn portalen i TutorialScenen", false, 322)]
        public static void OpenPortal()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/TutorialScenen.unity", OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var s in root.GetComponentsInChildren<Portal2021SceneSwitcher>(true))
                {
                    if (s.sceneToLoad != "Swarm") continue;
                    for (var t = s.transform; t != null; t = t.parent)
                    {
                        t.gameObject.SetActive(true);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Selection.activeGameObject = s.transform.root.gameObject;
                    Debug.Log("[Swarm] Portalen '" + s.transform.root.name + "' er slaaet til ved " + s.transform.root.position);
                    return;
                }
            Debug.LogError("[Swarm] Fandt ingen portal til Swarm i TutorialScenen.");
        }

        static bool Playing()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return false;
            EditorUtility.DisplayDialog("Swarm", "Stop Play foerst.", "OK");
            return true;
        }

        static void Folders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes/SwarmRuntime")) AssetDatabase.CreateFolder("Assets/Scenes", "SwarmRuntime");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scenes/SwarmRuntime", "Nyt");
        }

        // ---------------------------------------------------------------
        // Banen

        static void BuildArena(Scene scene, GameObject grenade)
        {
            Clear(scene, ArenaRoot);
            var root = Root(scene, ArenaRoot);
            var game = root.gameObject.AddComponent<SwarmGame>();
            game.arenaRadius = Radius;

            var floorMat = Mat("Gulv", new Color(0.62f, 0.60f, 0.66f), 0.15f, 0f, Tiles());
            floorMat.SetTextureScale("_BaseMap", new Vector2(14f, 14f));
            var wallMat = Mat("Mur", new Color(0.30f, 0.29f, 0.36f), 0.1f, 0f, null);
            var pillarMat = Mat("Soejle", new Color(0.42f, 0.40f, 0.48f), 0.2f, 0f, null);
            var gateMat = Mat("Port", new Color(0.55f, 0.08f, 0.75f), 0.3f, 1.6f, null);
            var fireMat = Mat("Ild", new Color(1f, 0.50f, 0.12f), 0.3f, 2.5f, null);

            Box("Gulv", root, new Vector3(0f, -0.5f, 0f), new Vector3(Radius * 2.6f, 1f, Radius * 2.6f), Vector3.zero, floorMat);

            // Muren er 24 stykker. Hvert tredje er en port, hvor fjenderne kommer ud
            const int Pieces = 24;
            float wide = 2f * Mathf.PI * Radius / Pieces + 0.35f;
            for (int i = 0; i < Pieces; i++)
            {
                float angle = i * 360f / Pieces;
                var turn = Quaternion.Euler(0f, angle, 0f);
                var at = turn * Vector3.forward * (Radius + 0.4f);
                bool gate = i % 3 == 0;
                Box(gate ? "Port" : "Mur", root, at + Vector3.up * (gate ? 2.2f : 1.75f),
                    new Vector3(wide, gate ? 4.4f : 3.5f, 0.8f), turn.eulerAngles, wallMat);
                if (!gate) continue;
                var glow = Box("Skaer", root, turn * Vector3.forward * (Radius - 0.02f) + Vector3.up * 1.4f,
                               new Vector3(3f, 2.8f, 0.06f), turn.eulerAngles, gateMat);
                Object.DestroyImmediate(glow.GetComponent<Collider>());
                var mouth = Child(root, "Fjender ud her", turn * Vector3.forward * (Radius - 1.8f));
                mouth.localRotation = turn;
                game.gates.Add(mouth);
            }

            // Soejler som daekning, for begge parter
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f + 22.5f, far = i % 2 == 0 ? 11f : 16f;
                var at = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * far;
                var p = Shape(PrimitiveType.Cylinder, "Soejle", root, at + Vector3.up * 2.5f, new Vector3(2f, 2.5f, 2f), pillarMat, true);
                game.pillars.Add(p.transform);
                if (i % 2 != 0) continue;
                var fire = Shape(PrimitiveType.Sphere, "Ild", root, at + Vector3.up * 5.3f, Vector3.one * 0.9f, fireMat, false);
                fire.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var lamp = new GameObject("Lys").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = at * 0.8f + Vector3.up * 5.5f;
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.66f, 0.36f);
                lamp.range = 22f;
                lamp.intensity = 14f;
                lamp.shadows = LightShadows.None;
                game.torches.Add(lamp);
            }

            game.standPoint = Child(root, "Spillerplads", new Vector3(0f, 0f, -2.2f));

            // Bordet i midten, hvis man kom uden vaaben. Og det er her granaterne kommer.
            Table(root, new Vector3(0f, 0f, 0f), 2.4f);
            Rack(root, new Vector3(-0.8f, 1.1f, 0f), "Pistol", "Assets/Prefabs/PistolInfinite (hede).prefab", 25f, 0.12f, 0);
            for (int i = 0; i < 2; i++)
            {
                var rack = Rack(root, new Vector3(0.2f + i * 0.6f, 1.15f, 0f), "Granat", null, 0f, 0f, 0);
                rack.prefab = grenade;
                rack.stock = 1;
                rack.maxOut = 4;
                game.grenadeRacks.Add(rack);
            }

            // Kaempestore elevmodeller, der kigger ind over muren
            var statues = Child(root, "Statuer (elevernes modeller)", Vector3.zero);
            Statue(statues, "Hammer oscar001.fbx", 11f, 15f);
            Statue(statues, "Joseph-modeller/pirat skib/pirate ship.fbx", 12f, 60f);
            Statue(statues, "Joseph-modeller/Raket bl\u00e5.fbx", 14f, 105f);
            Statue(statues, "Hede-modeller/MV101/MV101sword.fbx", 14f, 150f);
            Statue(statues, "Donut_002.fbx", 9f, 195f);
            Statue(statues, "inuk tronstol.fbx", 11f, 240f);
            Statue(statues, "Bow_pin-flat.fbx", 12f, 285f);
            Statue(statues, "Hede-modeller/LP Spaceship/ep1 spaceship.fbx", 8f, 330f);

            // Skabeloner. Holderen er slaaet fra, saa de ikke selv deltager
            var holder = Child(root, "Skabeloner", Vector3.zero);
            holder.gameObject.SetActive(false);
            Kinds(game, holder);
            SwarmSoundSetup.Arena(game, log);

            var shot = Shape(PrimitiveType.Sphere, "Skud", holder, Vector3.zero, Vector3.one * 0.32f,
                             Mat("Skud", new Color(0.45f, 1f, 0.25f), 0.4f, 2f, null), true);
            Living(shot);
            game.shotTemplate = shot;

            var gift = Child(holder, "Liv", Vector3.zero);
            var green = Mat("Liv", new Color(0.20f, 1f, 0.40f), 0.5f, 1.2f, null);
            NoShadow(Shape(PrimitiveType.Cube, "a", gift, Vector3.zero, new Vector3(0.7f, 0.22f, 0.22f), green, false));
            NoShadow(Shape(PrimitiveType.Cube, "b", gift, Vector3.zero, new Vector3(0.22f, 0.7f, 0.22f), green, false));
            game.healthTemplate = gift.gameObject;

            SceneStuff(scene, game.standPoint.position);
            EditorUtility.SetDirty(game);
        }

        // ---------------------------------------------------------------
        // Fjenderne. Tallene her er de rigtige steder at skrue.

        static void Kinds(SwarmGame game, Transform holder)
        {
            var spider = Animated(holder, "Edderkop", Spiders + "Prefabs/Spider 1.prefab", Spiders + "Models/Spider 1.controller",
                                  0.27f, 0.6f, 0.30f, "bn_Head_01", "bn_gaster_F01");
            Add(game, spider, new SwarmKind {
                name = "Edderkop", spider = true, health = 25f, speed = 3.4f, damage = 7f, reach = 1.3f, size = 0.6f,
                points = 10, xp = 4, seconds = 2f, cost = 1f, fromWave = 1,
                runState = "Locomotion", attackState = "Attack 1", dieState = "Death 1", attackSeconds = 0.9f });

            var battle = Animated(holder, "Kampedderkop", Battle + "Prefabs/BattleSpider01.prefab", BattleController(),
                                  1.3f, 0.75f, 0.45f, "HP_mouth", "Bip01");
            Add(game, battle, new SwarmKind {
                name = "Kampedderkop", spider = true, health = 75f, speed = 2.7f, damage = 14f, reach = 1.7f, size = 0.8f,
                points = 25, xp = 8, seconds = 4f, cost = 2f, fromWave = 3,
                runState = "Run", attackState = "Attack", dieState = "Die", attackSeconds = 1f });

            // Uglens naeb peger til siden i filen, derfor -90
            var owl = Static(holder, "Ugle", Models + "OWL9export 1.fbx", 1.1f, 1.4f, -90f, true);
            Add(game, owl, new SwarmKind {
                name = "Ugle", flying = true, health = 40f, speed = 3f, damage = 8f, size = 0.7f, shootEvery = 3.5f,
                points = 20, xp = 6, seconds = 3f, cost = 1.6f, fromWave = 2 });

            var egg = Static(holder, "Hjerne-aeg", Models + "EggBrain PORT1.fbx", 1f, 1.2f, 0f, true,
                             "Assets/Prefabs/EggBrain PORT1.prefab");
            Add(game, egg, new SwarmKind {
                name = "Hjerne-\u00e6g", flying = true, health = 60f, speed = 4f, damage = 11f, size = 0.7f, shootEvery = 2.6f,
                points = 30, xp = 9, seconds = 4f, cost = 2.2f, fromWave = 4 });

            var dino = Static(holder, "Dino", Models + "Magnus the Low poly Dino2.fbx", 1.5f, 3.2f, 0f, false);
            Add(game, dino, new SwarmKind {
                name = "Dino", health = 90f, speed = 2.5f, damage = 16f, reach = 2.1f, size = 1f,
                points = 30, xp = 10, seconds = 5f, cost = 2.4f, fromWave = 1, attackSeconds = 0.8f });

            var queen = Animated(holder, "Edderkoppedronningen", Spiders + "Prefabs/Spider 3.prefab", Spiders + "Models/Spider 3.controller",
                                 0.95f, 1.8f, 1.1f, "bn_Head_01", "bn_gaster_F01");
            Add(game, queen, new SwarmKind {
                name = "Edderkoppedronningen", spider = true, boss = true, health = 1100f, speed = 1.9f, damage = 26f, reach = 3.4f,
                size = 2f, shootEvery = 4f, points = 400, xp = 80, seconds = 45f, cost = 1f,
                runState = "Locomotion", attackState = "Attack 1", dieState = "Death 1", attackSeconds = 1.2f });

            var hippo = Static(holder, "Flodhjoerningen", Models + "flodhj\u00f8rning_Final2.fbx", 3.4f, 6.2f, 0f, false);
            Add(game, hippo, new SwarmKind {
                name = "Flodhj\u00f8rningen", boss = true, health = 1300f, speed = 3.1f, damage = 30f, reach = 3.6f, size = 2f,
                points = 400, xp = 80, seconds = 45f, cost = 1f, attackSeconds = 1f });

            if (game.kinds.Count == 0) throw new Exception("Ingen af fjendernes modeller findes paa denne maskine");
        }

        static void Add(SwarmGame game, GameObject template, SwarmKind kind)
        {
            if (template == null) return;
            kind.template = template;
            game.kinds.Add(kind);
        }

        /// En model med knogler og animationer fra en asset-pakke.
        static GameObject Animated(Transform holder, string name, string path, string controllerPath, float scale,
                                   float hitRadius, float hitHeight, string headName, string tailName)
        {
            Transform root = null;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                if (prefab == null || controller == null)
                {
                    log.AppendLine("  sprunget over " + name + ": " + (prefab == null ? "modellen" : "animationen") + " findes ikke her");
                    return null;
                }
                root = Child(holder, name, Vector3.zero);
                var pivot = Child(root, "Drej", Vector3.zero);
                var model = Object.Instantiate(prefab, pivot);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one * scale;
                Strip(model, true);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

                var animator = model.GetComponentInChildren<Animator>(true);
                if (animator == null) throw new Exception("ingen Animator");
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;

                var ball = root.gameObject.AddComponent<SphereCollider>();
                ball.radius = hitRadius;
                ball.center = Vector3.up * Mathf.Max(hitHeight, hitRadius * 0.6f);
                Living(root.gameObject);
                var enemy = root.gameObject.AddComponent<SwarmEnemy>();
                enemy.pivot = pivot;
                enemy.animator = animator;
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                {
                    if (enemy.head == null && t.name.EndsWith(headName, StringComparison.Ordinal)) enemy.head = t;
                    if (enemy.tail == null && t.name.EndsWith(tailName, StringComparison.Ordinal)) enemy.tail = t;
                }
                log.AppendLine("  fjende: " + name + (enemy.head == null || enemy.tail == null ? "  ADVARSEL: fandt ikke hoved/hale" : ""));
                return root.gameObject;
            }
            catch (Exception e)
            {
                if (root != null) Object.DestroyImmediate(root.gameObject);
                log.AppendLine("  sprunget over " + name + ": " + e.Message);
                return null;
            }
        }

        /// En elevmodel uden animationer. Den hopper eller svaever i stedet.
        static GameObject Static(Transform holder, string name, string path, float height, float maxWidth, float yaw,
                                 bool flying, string instead = null)
        {
            var root = Child(holder, name, Vector3.zero);
            var pivot = Child(root, "Drej", Vector3.zero);
            Bounds b = new Bounds();
            if ((instead == null || !Model(pivot, instead, height, maxWidth, yaw, flying, out b))
                && !Model(pivot, path, height, maxWidth, yaw, flying, out b))
            {
                Object.DestroyImmediate(root.gameObject);
                return null;
            }
            if (flying)
            {
                var ball = root.gameObject.AddComponent<SphereCollider>();
                ball.radius = Mathf.Max(b.extents.x, b.extents.y, b.extents.z) * 0.95f;
            }
            else
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, b.size.y * 0.5f, 0f);
                box.size = Vector3.Scale(b.size, new Vector3(1f, 0.95f, 0.9f));
            }
            Living(root.gameObject);
            root.gameObject.AddComponent<SwarmEnemy>().pivot = pivot;
            log.AppendLine("  fjende: " + name + "  " + Size(b));
            return root.gameObject;
        }

        static void Statue(Transform holder, string file, float height, float angle)
        {
            var pivot = Child(holder, Path.GetFileNameWithoutExtension(file),
                              Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (Radius + 8f));
            pivot.localRotation = Quaternion.Euler(0f, angle + 180f, 0f);
            Bounds b;
            if (Model(pivot, Models + file, height, 10f, 0f, false, out b)) log.AppendLine("  statue: " + pivot.name + "  " + Size(b));
            else Object.DestroyImmediate(pivot.gameObject);
        }

        static string Size(Bounds b)
        {
            return b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0") + " m";
        }

        /// Saetter en model ind, skaleret og med bunden (eller midten) i nulpunktet.
        static bool Model(Transform pivot, string path, float height, float maxWidth, float yaw, bool centered, out Bounds b)
        {
            b = new Bounds();
            GameObject model = null;
            var name = Path.GetFileNameWithoutExtension(path);
            try
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { log.AppendLine("  sprunget over " + name + ": findes ikke her"); return false; }
                int parts = 0;
                long triangles = 0;
                foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    parts++;
                    for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) triangles += mf.sharedMesh.GetIndexCount(i) / 3;
                }
                if (parts == 0 || parts > MaxRenderers || triangles > MaxTriangles)
                {
                    log.AppendLine("  sprunget over " + name + ": " + parts + " dele, " + triangles + " trekanter");
                    return false;
                }

                var frame = Child(pivot, "Vend", Vector3.zero);
                model = frame.gameObject;
                var copy = Object.Instantiate(asset, frame);
                copy.name = "Model";
                copy.transform.localPosition = Vector3.zero;
                Strip(copy, false);
                frame.localRotation = Quaternion.Euler(0f, yaw, 0f);

                b = Measure(pivot, copy);
                if (b.size.y < 0.0001f || Mathf.Max(b.size.x, b.size.z) < 0.0001f) throw new Exception("oedelagte maal " + b.size);
                copy.transform.localScale *= Mathf.Min(height / b.size.y, maxWidth / Mathf.Max(b.size.x, b.size.z));
                b = Measure(pivot, copy);
                frame.localPosition = new Vector3(-b.center.x, centered ? -b.center.y : -b.min.y, -b.center.z);
                b = Measure(pivot, copy);

                foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        if (Old(mats[i])) mats[i] = Mat(name + " " + i, mats[i] != null && mats[i].HasProperty("_Color")
                                                        ? mats[i].GetColor("_Color") : Color.gray, 0.2f, 0f, null);
                    r.sharedMaterials = mats;
                }
                return true;
            }
            catch (Exception e)
            {
                if (model != null) Object.DestroyImmediate(model);
                log.AppendLine("  sprunget over " + name + ": " + e.Message);
                return false;
            }
        }

        static bool Old(Material m)
        {
            if (m == null || m.shader == null) return true;
            var n = m.shader.name;
            return n == "Standard" || n.StartsWith("Standard (", StringComparison.Ordinal) || n.StartsWith("Autodesk", StringComparison.Ordinal)
                || n.StartsWith("Legacy Shaders/", StringComparison.Ordinal) || n == "Hidden/InternalErrorShader";
        }

        /// Maal set fra 'space'. Bruger punkterne selv, hvis de kan laeses: en drejet
        /// kasse om en drejet model bliver ellers alt for stor.
        static Bounds Measure(Transform space, GameObject go)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                Vector3[] points;
                if (mesh.isReadable) points = mesh.vertices;
                else
                {
                    points = new Vector3[8];
                    for (int i = 0; i < 8; i++)
                        points[i] = mesh.bounds.center + Vector3.Scale(mesh.bounds.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                }
                foreach (var p in points)
                {
                    var q = space.InverseTransformPoint(mf.transform.TransformPoint(p));
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; }
                    else b.Encapsulate(q);
                }
            }
            return b;
        }

        static void Strip(GameObject model, bool keepAnimator)
        {
            // To omgange, fordi nogle komponenter kraever hinanden
            for (int pass = 0; pass < 2; pass++)
                foreach (var c in model.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer) continue;
                    if (keepAnimator && c is Animator) continue;
                    Object.DestroyImmediate(c);
                }
        }

        /// Det alt skal have, for at BNG's vaaben kan ramme det.
        static void Living(GameObject go)
        {
            go.layer = SwarmPlayer.EnemyLayer;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            go.AddComponent<SwarmTarget>();
        }

        /// Pakkens egen controller har ingen doed, saa vi samler vores egen.
        static string BattleController()
        {
            var path = Folder + "/Kampedderkop.controller";
            var run = Clip("BattleSpider_run01");
            var attack = Clip("BattleSpider_attack01");
            var die = Clip("BattleSpider_die01");
            if (run == null || attack == null || die == null) return path;
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = c.layers[0].stateMachine;
            var first = machine.AddState("Run");
            first.motion = run;
            machine.defaultState = first;
            machine.AddState("Attack").motion = attack;
            machine.AddState("Die").motion = die;
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return path;
        }

        static AnimationClip Clip(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Battle + "Fbx/" + name + ".FBX"))
            {
                var clip = o as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview", StringComparison.Ordinal)) return clip;
            }
            return null;
        }

        // ---------------------------------------------------------------
        // Lobbyen

        static void BuildLobby(Scene scene, GameObject grenade)
        {
            Clear(scene, LobbyRoot);
            var root = Root(scene, LobbyRoot);
            var lobby = root.gameObject.AddComponent<SwarmLobby>();

            var floorMat = Mat("Gulv lobby", new Color(0.50f, 0.50f, 0.58f), 0.25f, 0f, Tiles());
            floorMat.SetTextureScale("_BaseMap", new Vector2(6f, 6f));
            var wallMat = Mat("Mur", new Color(0.30f, 0.29f, 0.36f), 0.1f, 0f, null);
            var boardMat = Mat("Tavle", new Color(0.12f, 0.12f, 0.17f), 0.3f, 0f, null);
            var buttonMat = Mat("Knap", new Color(0.20f, 0.55f, 0.95f), 0.4f, 0.4f, null);
            var startMat = Mat("Start", new Color(0.95f, 0.18f, 0.15f), 0.4f, 0.8f, null);
            var discMat = Mat("Skive", new Color(0.95f, 0.90f, 0.85f), 0.2f, 0f, null);
            var bullMat = Mat("Plet", new Color(0.90f, 0.15f, 0.12f), 0.2f, 0.2f, null);

            // Et rum paa 16 x 16 meter uden loft
            Box("Gulv", root, new Vector3(0f, -0.5f, 0f), new Vector3(17f, 1f, 17f), Vector3.zero, floorMat);
            Box("Mur", root, new Vector3(0f, 1.75f, 8.4f), new Vector3(17f, 3.5f, 0.6f), Vector3.zero, wallMat);
            Box("Mur", root, new Vector3(0f, 1.75f, -8.4f), new Vector3(17f, 3.5f, 0.6f), Vector3.zero, wallMat);
            Box("Mur", root, new Vector3(8.4f, 1.75f, 0f), new Vector3(0.6f, 3.5f, 17f), Vector3.zero, wallMat);
            Box("Mur", root, new Vector3(-8.4f, 1.75f, 0f), new Vector3(0.6f, 3.5f, 17f), Vector3.zero, wallMat);

            lobby.standPoint = Child(root, "Spillerplads", new Vector3(0f, 0f, -3f));

            // Vaabenbordet til venstre
            Text(root, "Skilt vaaben", new Vector3(-7.95f, 2.6f, 0f), -90f, 3f,
                 "Tag det du vil have med\n<size=55%>To i h\u00e6nderne, resten i hylstrene p\u00e5 hofterne</size>");
            var side = Child(root, "Vaabenbord", new Vector3(-6.2f, 0f, 0f));
            side.localRotation = Quaternion.Euler(0f, -90f, 0f);
            Table(side, Vector3.zero, 7.4f);
            Rack(side, new Vector3(-3.1f, 1.1f, 0f), "Pistol", "Assets/Prefabs/PistolInfinite (hede).prefab", 25f, 0.12f, 0);
            Rack(side, new Vector3(-2.1f, 1.1f, 0f), "Maskinpistol", Bng + "Weapons/PistolAutomatic Variant.prefab", 14f, 0.1f, 0);
            Rack(side, new Vector3(-0.9f, 1.15f, 0f), "Riffel", Bng + "Weapons/Rifle.prefab", 20f, 0.11f, 0);
            Rack(side, new Vector3(0.4f, 1.15f, 0f), "Haglgevaer", Bng + "Weapons/Shotgun.prefab", 14f, 0.75f, 7);
            Rack(side, new Vector3(1.5f, 1.1f, 0f), "Lyssvaerd", Bng + "LaserSword.prefab", 0f, 0f, 0);
            Rack(side, new Vector3(2.5f, 1.25f, 0f), "Oskars oekse", "Assets/Prefabs/AXE-Oskar.prefab", 60f, 0f, 0).maxOut = 2;
            var bombs = Rack(side, new Vector3(3.4f, 1.15f, 0f), "Granat", null, 0f, 0f, 0);
            bombs.prefab = grenade;
            bombs.maxOut = 5;

            // Tavlen foran
            Box("Tavle", root, new Vector3(0f, 1.9f, 7.95f), new Vector3(8.4f, 2.6f, 0.2f), Vector3.zero, boardMat);
            Text(root, "Overskrift", new Vector3(0f, 3.0f, 7.8f), 0f, 4.5f, "SWARM");
            Text(root, "Hjaelp", new Vector3(0f, 2.6f, 7.8f), 0f, 1.3f, "Tryk p\u00e5 knapperne med h\u00e5nden, eller skyd p\u00e5 dem");
            lobby.difficulty = Button(root, new Vector3(-3.1f, 1.35f, 7.7f), new Vector3(0.9f, 0.5f, 0.12f), buttonMat);
            lobby.length = Button(root, new Vector3(-1.05f, 1.35f, 7.7f), new Vector3(0.9f, 0.5f, 0.12f), buttonMat);
            lobby.creatures = Button(root, new Vector3(1.05f, 1.35f, 7.7f), new Vector3(0.9f, 0.5f, 0.12f), buttonMat);
            lobby.lightButton = Button(root, new Vector3(3.1f, 1.35f, 7.7f), new Vector3(0.9f, 0.5f, 0.12f), buttonMat);
            lobby.difficultyText = Text(root, "Svaerhedsgrad", new Vector3(-3.1f, 2.0f, 7.8f), 0f, 1.8f, "");
            lobby.lengthText = Text(root, "Laengde", new Vector3(-1.05f, 2.0f, 7.8f), 0f, 1.8f, "");
            lobby.creaturesText = Text(root, "Fjender", new Vector3(1.05f, 2.0f, 7.8f), 0f, 1.8f, "");
            lobby.lightText = Text(root, "Lys", new Vector3(3.1f, 2.0f, 7.8f), 0f, 1.8f, "");

            // START staar paa sin egen stander, taettere paa
            Shape(PrimitiveType.Cylinder, "Stander", root, new Vector3(0f, 0.45f, 3.4f), new Vector3(0.35f, 0.45f, 0.35f), boardMat, true);
            lobby.start = Button(root, new Vector3(0f, 1.15f, 3.4f), new Vector3(0.9f, 0.45f, 0.14f), startMat);
            Text(root, "Start", new Vector3(0f, 1.15f, 3.25f), 0f, 2.6f, "START");
            lobby.resultText = Text(root, "Resultat", new Vector3(0f, 1.75f, 3.4f), 0f, 1.6f, "");

            // Skydeskiver til hoejre
            Text(root, "Skilt skiver", new Vector3(7.95f, 2.9f, 0f), 90f, 2.2f, "Pr\u00f8v v\u00e5bnene her");
            for (int i = 0; i < 4; i++)
            {
                var hinge = Child(root, "Skydeskive", new Vector3(7.6f, 0.9f + (i % 2) * 0.5f, -3f + i * 2f));
                hinge.localRotation = Quaternion.Euler(0f, 90f, 0f);
                var swing = Child(hinge, "Vipper", Vector3.zero);
                var disc = Box("Skive", swing, new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.8f, 0.08f), Vector3.zero, discMat);
                disc.layer = SwarmPlayer.EnemyLayer;
                lobby.targets.Add(disc.AddComponent<SwarmTarget>());
                Shape(PrimitiveType.Cylinder, "Plet", swing, new Vector3(0f, 0.45f, -0.05f), new Vector3(0.35f, 0.01f, 0.35f), bullMat, false)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            Portal(root, new Vector3(0f, 0f, -7.2f));
            SwarmSoundSetup.Lobby(lobby, log);
            SceneStuff(scene, lobby.standPoint.position);
            EditorUtility.SetDirty(lobby);
        }

        static SwarmButton Button(Transform root, Vector3 at, Vector3 size, Material mat)
        {
            var t = Child(root, "Knap", at);
            var reach = t.gameObject.AddComponent<BoxCollider>();
            reach.isTrigger = true;
            reach.size = size + new Vector3(0f, 0f, 0.12f);
            var body = t.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var button = t.gameObject.AddComponent<SwarmButton>();
            var plate = Box("Plade", t, Vector3.zero, size, Vector3.zero, mat);
            plate.AddComponent<SwarmTarget>();
            button.plate = plate.transform;
            return button;
        }

        static void Portal(Transform root, Vector3 at)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Portal 2021 plus.prefab");
            if (prefab == null) { log.AppendLine("  MANGLER Portal 2021 plus.prefab - ingen vej hjem"); return; }
            var portal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            portal.name = "Portal hjem";
            portal.transform.localRotation = Quaternion.LookRotation(Vector3.forward);   // skiltet vender ind i rummet
            portal.transform.localPosition = at;
            var m = TorusRunBuilder.Measure(portal);
            portal.transform.position += Vector3.up * (at.y - m.min.y);

            var switcher = portal.GetComponentInChildren<Portal2021SceneSwitcher>(true);
            if (switcher == null) throw new Exception("Portalen har ingen Portal2021SceneSwitcher");
            switcher.sceneToUnload = "Swarm";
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
        }

        // ---------------------------------------------------------------
        // Faelles

        static GameObject Grenade()
        {
            var root = new GameObject("Granat");
            try
            {
                root.layer = Mathf.Max(0, LayerMask.NameToLayer("Grabbable"));
                var pivot = Child(root.transform, "Drej", Vector3.zero);
                Bounds b;
                if (!Model(pivot, Models + "inuk/Smoke grenat inukfb.fbx", 0.17f, 0.12f, 0f, true, out b))
                {
                    Shape(PrimitiveType.Sphere, "Model", pivot, Vector3.zero, Vector3.one * 0.12f,
                          Mat("Granat", new Color(0.18f, 0.35f, 0.18f), 0.4f, 0f, null), false);
                    b = new Bounds(Vector3.zero, Vector3.one * 0.12f);
                }
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;

                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.height = Mathf.Max(0.12f, b.size.y);
                capsule.radius = Mathf.Max(0.035f, Mathf.Min(b.extents.x, b.extents.z));
                var body = root.AddComponent<Rigidbody>();
                body.mass = 0.5f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var grab = root.AddComponent<BNG.Grabbable>();
                grab.GrabButton = BNG.GrabButton.Grip;
                grab.Grabtype = BNG.HoldType.HoldDown;
                grab.GrabMechanic = BNG.GrabType.Snap;
                grab.ParentToHands = true;
                grab.RemoteGrabbable = true;
                grab.RemoteGrabDistance = 2.5f;
                grab.ThrowForceMultiplier = 2.4f;
                grab.GrabPoints = new List<Transform>();
                var grenade = root.AddComponent<SwarmGrenade>();
                grenade.flash = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/RollMyBall/Spoegelse.mat");
                if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Swarm")) AssetDatabase.CreateFolder("Assets/Prefabs", "Swarm");
                var saved = PrefabUtility.SaveAsPrefabAsset(root, GrenadePath);
                log.AppendLine("granat: " + Size(b));
                return saved;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static SwarmRack Rack(Transform parent, Vector3 at, string name, string path, float damage, float rate, int pellets)
        {
            var rack = Child(parent, "Plads: " + name, at).gameObject.AddComponent<SwarmRack>();
            rack.damage = damage;
            rack.fireRate = rate;
            rack.pellets = pellets;
            if (path != null)
            {
                rack.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (rack.prefab == null) log.AppendLine("  MANGLER vaaben " + path);
            }
            return rack;
        }

        static void Table(Transform parent, Vector3 at, float length)
        {
            var mat = Mat("Bord", new Color(0.36f, 0.24f, 0.16f), 0.3f, 0f, null);
            Box("Bordplade", parent, at + Vector3.up * 0.92f, new Vector3(length, 0.08f, 0.9f), Vector3.zero, mat);
            Box("Bordben", parent, at + new Vector3(-length * 0.5f + 0.15f, 0.44f, 0f), new Vector3(0.14f, 0.88f, 0.7f), Vector3.zero, mat);
            Box("Bordben", parent, at + new Vector3(length * 0.5f - 0.15f, 0.44f, 0f), new Vector3(0.14f, 0.88f, 0.7f), Vector3.zero, mat);
        }

        static void Clear(Scene scene, string mine)
        {
            int off = 0;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == mine) { Object.DestroyImmediate(go); continue; }
                if (go.name.StartsWith("SceneStuff", StringComparison.Ordinal) || go.name.StartsWith("SceanStoff", StringComparison.Ordinal)) continue;
                if (!go.activeSelf) continue;
                go.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                off++;
            }
            if (off > 0) log.AppendLine("  " + off + " gamle objekter slaaet fra (ikke slettet)");
        }

        static void SceneStuff(Scene scene, Vector3 stand)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                if (!go.name.StartsWith("SceneStuff", StringComparison.Ordinal) && !go.name.StartsWith("SceanStoff", StringComparison.Ordinal)) continue;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (t.name == "EnterSceneTPLocation")
                    {
                        t.position = stand + Vector3.up * 1.2f;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    }
                // Leder alle objekter i spillet igennem hver frame. Her kan intet falde vaek.
                var remove = go.GetComponent<RemoveByDistance>();
                if (remove != null)
                {
                    remove.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(remove);
                }
            }
        }

        static Transform Root(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        static Transform Child(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        static GameObject Box(string name, Transform parent, Vector3 at, Vector3 size, Vector3 turn, Material mat)
        {
            var go = Shape(PrimitiveType.Cube, name, parent, at, size, mat, true);
            go.transform.localRotation = Quaternion.Euler(turn);
            return go;
        }

        static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size, Material mat, bool solid)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void NoShadow(GameObject go) { go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; }

        static TMP_Text Text(Transform parent, string name, Vector3 at, float yaw, float size, string text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(size > 2.1f || size < 1.7f ? 7f : 2f, 1f);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.text = text;
            return t;
        }

        static Material Mat(string name, Color color, float smooth, float glow, Texture2D tex)
        {
            foreach (var bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '_');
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

        /// Fliser med fuger, saa man kan se hvor hurtigt noget kommer imod en.
        static Texture2D Tiles()
        {
            var path = Folder + "/Fliser.png";
            var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (old != null) return old;
            const int N = 512;
            var rnd = new System.Random(3);
            var shade = new float[16];
            for (int i = 0; i < 16; i++) shade[i] = 0.78f + 0.22f * (float)rnd.NextDouble();
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int cell = N / 4, cx = x / cell, cy = y / cell;
                    int ex = Mathf.Min(x % cell, cell - 1 - x % cell), ey = Mathf.Min(y % cell, cell - 1 - y % cell);
                    float v = shade[cy * 4 + cx] * (0.94f + 0.06f * (float)rnd.NextDouble());
                    if (Mathf.Min(ex, ey) < 3) v = 0.42f;
                    px[y * N + x] = new Color(v, v, v, 1f);
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }

    /// <summary>
    /// "Proev Swarm nu": starter spillet fra TheBackgroundScene som normalt, og
    /// rejser videre til lobbyen, saa snart TutorialScenen er klar.
    /// </summary>
    [InitializeOnLoad]
    static class SwarmQuickStart
    {
        const string Key = "HKI.SwarmQuickStart", Target = "HKI.SwarmQuickStart.Scene";

        static double began = EditorApplication.timeSinceStartup;

        static SwarmQuickStart()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Wait;
        }

        [MenuItem("Tools/AI/Swarm/Proev Swarm nu", false, 321)]
        static void GoSwarm() { Go("Swarm"); }

        internal static void Go(string scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/TheBackgroundScene.unity", OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            SessionState.SetString(Target, scene);
            began = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Wait;
            EditorApplication.update += Wait;
            EditorApplication.EnterPlaymode();
        }

        static void Wait()
        {
            if (!EditorApplication.isPlaying)
            {
                // Play blev stoppet igen, foer vi naaede frem
                if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorApplication.timeSinceStartup - began > 15.0) Stop();
                return;
            }
            var start = SceneManager.GetSceneByName("TutorialScenen");
            if (!start.IsValid() || !start.isLoaded || Time.timeSinceLevelLoad < 1f) return;
            Stop();
            SwarmPlayer.Travel(start, SessionState.GetString(Target, "Swarm"));
        }

        static void Stop()
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Wait;
        }
    }
}
