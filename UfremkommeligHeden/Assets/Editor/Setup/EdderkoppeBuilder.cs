// Goer EdderkoppeLand faerdig: seks niveauer, edderkopper der kravler, og et panel
// man styrer det med. Laver kun objektet "EdderkoppeLand - ny" og slaar det gamle
// forsoeg fra (Niveau 1-6 og klipbordet). Stuen er uroert. Kan koeres igen.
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
using Object = UnityEngine.Object;

namespace HKI.Setup
{
    public static class EdderkoppeBuilder
    {
        const string ScenePath = "Assets/Scenes/EdderkoppeLand.unity";
        const string Folder = "Assets/Scenes/EdderkoppeLand";
        const string RootName = "EdderkoppeLand - ny";
        const string Pack = "Assets/InfinityPBR/_InfinityPBR - Spiders/";

        static readonly string[] Old =
        {
            "Niveau 1", "Niveau 2", "Niveau 3", "Niveau 4", "Niveau 5", "Niveau 6",
            "Clipbord_medpapir", "Cube (4)", "DemoScript"
        };

        static StringBuilder log;

        [MenuItem("Tools/AI/EdderkoppeLand/Byg stuen", false, 330)]
        public static void Build()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            log = new StringBuilder("EdderkoppeLand  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                BuildIn(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                log.AppendLine("FAERDIG - scenen er gemt.");
                Debug.Log("[EdderkoppeLand] Stuen er klar. Koer Tools -> AI -> EdderkoppeLand -> Proev nu.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("edderkoppeland.txt"), log.ToString());
            }
        }

        [MenuItem("Tools/AI/EdderkoppeLand/Proev nu", false, 331)]
        public static void Try() { SwarmQuickStart.Go("EdderkoppeLand"); }

        [MenuItem("Tools/AI/EdderkoppeLand/Aabn knappen paa klipbordet", false, 332)]
        public static void OpenButton()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/TheBackgroundScene.unity", OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var s in root.GetComponentsInChildren<SceneLoaderHede>(true))
                {
                    if (s.newSceneName != "EdderkoppeLand") continue;
                    s.gameObject.SetActive(true);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(s.gameObject);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log("[EdderkoppeLand] Knappen '" + s.name + "' paa klipbordet er slaaet til.");
                    return;
                }
            Debug.LogError("[EdderkoppeLand] Fandt ikke knappen paa klipbordet.");
        }

        static bool Playing()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return false;
            EditorUtility.DisplayDialog("EdderkoppeLand", "Stop Play foerst.", "OK");
            return true;
        }

        static void BuildIn(Scene scene)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scenes", "EdderkoppeLand");
            var furniture = new List<GameObject>();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) { Object.DestroyImmediate(go); continue; }
                if (Array.IndexOf(Old, go.name) >= 0 && go.activeSelf)
                {
                    go.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                    log.AppendLine("  slaaet fra: " + go.name);
                }
                if (go.name == "tel edderkobbe spillet" || go.name.StartsWith("Kontor reol", StringComparison.Ordinal)) furniture.Add(go);
            }

            var rootGo = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            var root = rootGo.transform;
            var room = rootGo.AddComponent<EdderkoppeRum>();
            Vector3 lo = room.roomMin, hi = room.roomMax, mid = (lo + hi) * 0.5f;
            const float Top = 4f;

            // Stuen manglede to vaegge ud mod haven
            var wall = Mat("Vaeg", new Color(0.86f, 0.83f, 0.76f), 0.05f, 0f);
            Box("Vaeg mod haven", root, new Vector3(lo.x - 0.1f, lo.y + Top * 0.5f, mid.z), new Vector3(0.12f, Top, hi.z - lo.z + 0.5f), wall);
            Box("Vaeg bagved", root, new Vector3(mid.x, lo.y + Top * 0.5f, lo.z - 0.1f), new Vector3(hi.x - lo.x + 0.4f, Top, 0.12f), wall);

            // Usynlige flader som kun edderkopperne maerker
            var skin = Child(root, "Flader edderkopperne gaar paa (usynlige)", Vector3.zero);
            Surface(skin, new Vector3(mid.x, lo.y - 0.25f, mid.z), new Vector3(hi.x - lo.x + 1f, 0.5f, hi.z - lo.z + 1f));
            Surface(skin, new Vector3(lo.x - 0.29f, lo.y + Top * 0.5f, mid.z), new Vector3(0.5f, Top, hi.z - lo.z + 1f));
            Surface(skin, new Vector3(mid.x, lo.y + Top * 0.5f, lo.z - 0.29f), new Vector3(hi.x - lo.x + 1f, Top, 0.5f));
            Surface(skin, new Vector3(3.73f + 0.25f, lo.y + Top * 0.5f, mid.z), new Vector3(0.5f, Top, hi.z - lo.z + 1f));
            Surface(skin, new Vector3(mid.x, lo.y + Top * 0.5f, 4.53f + 0.25f), new Vector3(hi.x - lo.x + 1f, Top, 0.5f));
            int pieces = 0;
            foreach (var f in furniture)
                foreach (var mf in f.GetComponentsInChildren<MeshFilter>(false))
                    if (Furniture(skin, mf, room)) pieces++;
            log.AppendLine("  moebler man kan kravle paa: " + pieces);

            // Samme sted som spilleren altid er landet, med front mod bordet
            room.standPoint = Child(root, "Spillerplads", new Vector3(-1.2f, lo.y, -0.95f));

            // Glasset paa bordet til niveau 1
            float table = -0.30f;
            RaycastDown(skin, new Vector3(-1.41f, 0.4f, 0.12f), ref table);
            var glass = Child(root, "Glas", new Vector3(-1.41f, table + 0.002f, 0.10f));
            var clear = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/RollMyBall/Spoegelse.mat");
            var dome = Mat("Glas", new Color(0.8f, 0.95f, 1f, 0.18f), 0.95f, 0f, clear);
            var cup = Shape(PrimitiveType.Cylinder, "Glas", glass, new Vector3(0f, 0.05f, 0f), new Vector3(0.12f, 0.05f, 0.12f), dome);
            cup.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            room.glass = glass;

            Levels(room);
            Spiders(room, root);
            Panel(room, root);

            var sounds = rootGo.AddComponent<SwarmSounds>();
            sounds.near = 0.5f;
            sounds.voices = 12;
            room.sounds = sounds;
            var clips = new List<AudioClip>();
            foreach (var id in AssetDatabase.FindAssets("t:AudioClip", new[] { Pack + "Sound Effects/spider_footsteps/Small" }))
                clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id)));
            room.step = new SwarmSound { clips = clips.ToArray(), volume = 0.5f, pitch = 1.5f };

            Portal(root, new Vector3(lo.x + 0.55f, lo.y, 1.9f), Quaternion.Euler(0f, 90f, 0f));
            EditorUtility.SetDirty(room);
        }

        /// Trappen. Hvert trin aendrer kun lidt, saa man kan stoppe hvor som helst.
        static void Levels(EdderkoppeRum room)
        {
            room.levels = new List<EdderkoppeRum.Level>
            {
                new EdderkoppeRum.Level { text = "\u00c9n lille under et glas p\u00e5 bordet", count = 1, smallest = 0.03f, largest = 0.03f, keepAway = 0f, underGlass = true },
                new EdderkoppeRum.Level { text = "\u00c9n lille p\u00e5 gulvet", count = 1, smallest = 0.04f, largest = 0.04f, keepAway = 2.5f },
                new EdderkoppeRum.Level { text = "Tre sm\u00e5 p\u00e5 gulvet", count = 3, smallest = 0.04f, largest = 0.07f, keepAway = 1.8f },
                new EdderkoppeRum.Level { text = "Otte, ogs\u00e5 p\u00e5 v\u00e6ggene", count = 8, smallest = 0.05f, largest = 0.11f, keepAway = 1.2f, climb = true },
                new EdderkoppeRum.Level { text = "Tyve, nogle s\u00e5 store som en h\u00e5nd", count = 20, smallest = 0.06f, largest = 0.2f, keepAway = 0.8f, climb = true },
                new EdderkoppeRum.Level { text = "Tredive, og \u00e9n stor som en hund", count = 30, smallest = 0.06f, largest = 0.26f, keepAway = 0.5f, climb = true, giant = 0.95f }
            };
        }

        static void Spiders(EdderkoppeRum room, Transform root)
        {
            var holder = Child(root, "Skabeloner", Vector3.zero);
            holder.gameObject.SetActive(false);
            for (int i = 1; i <= 2; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + "Prefabs/Spider " + i + ".prefab");
                var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Pack + "Models/Spider " + i + ".controller");
                if (prefab == null || controller == null) { log.AppendLine("  MANGLER Spider " + i); continue; }
                var t = Child(holder, "Edderkop " + i, Vector3.zero);
                var pivot = Child(t, "Drej", Vector3.zero);
                var model = Object.Instantiate(prefab, pivot);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                for (int pass = 0; pass < 2; pass++)
                    foreach (var c in model.GetComponentsInChildren<Component>(true))
                        if (c != null && !(c is Transform) && !(c is SkinnedMeshRenderer) && !(c is MeshFilter) && !(c is MeshRenderer) && !(c is Animator))
                            Object.DestroyImmediate(c);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

                var spider = t.gameObject.AddComponent<EdderkoppeKryb>();
                spider.pivot = pivot;
                spider.animator = model.GetComponentInChildren<Animator>(true);
                if (spider.animator != null)
                {
                    spider.animator.runtimeAnimatorController = controller;
                    spider.animator.applyRootMotion = false;
                }
                foreach (var b in model.GetComponentsInChildren<Transform>(true))
                {
                    if (spider.head == null && b.name.EndsWith("bn_Head_01", StringComparison.Ordinal)) spider.head = b;
                    if (spider.tail == null && b.name.EndsWith("bn_gaster_F01", StringComparison.Ordinal)) spider.tail = b;
                }
                room.templates.Add(spider);
                log.AppendLine("  edderkop " + i + (spider.head == null || spider.tail == null ? "  ADVARSEL: fandt ikke hoved/hale" : ""));
            }
            if (room.templates.Count == 0) throw new Exception("InfinityPBR-edderkopperne findes ikke paa denne maskine");
        }

        static void Panel(EdderkoppeRum room, Transform root)
        {
            var panel = Child(root, "Panel", room.standPoint.localPosition + new Vector3(-0.4f, 1.2f, 0.5f));
            room.panel = panel;
            var back = Mat("Panel", new Color(0.12f, 0.13f, 0.18f), 0.3f, 0f);
            var blue = Mat("Knap", new Color(0.20f, 0.55f, 0.95f), 0.4f, 0.35f);
            var red = Mat("Stop", new Color(0.95f, 0.15f, 0.12f), 0.4f, 0.7f);
            var grey = Mat("Lydknap", new Color(0.38f, 0.40f, 0.48f), 0.4f, 0f);
            Shape(PrimitiveType.Cube, "Plade", panel, new Vector3(0f, 0f, 0.02f), new Vector3(0.50f, 0.40f, 0.012f), back);

            room.title = Text(panel, "Niveau", new Vector3(0f, 0.160f, 0.010f), 0.32f, 0.48f, "");
            room.info = Text(panel, "Forklaring", new Vector3(0f, 0.095f, 0.010f), 0.21f, 0.47f, "");
            room.down = Button(panel, "Ned", new Vector3(-0.13f, 0.005f, 0f), new Vector3(0.19f, 0.07f, 0.03f), blue, "\u2013 F\u00e6rre");
            room.up = Button(panel, "Op", new Vector3(0.13f, 0.005f, 0f), new Vector3(0.19f, 0.07f, 0.03f), blue, "+ Flere");
            room.stop = Button(panel, "Stop", new Vector3(-0.06f, -0.12f, 0f), new Vector3(0.32f, 0.10f, 0.03f), red, "STOP");
            room.soundButton = Button(panel, "Lyd", new Vector3(0.18f, -0.12f, 0f), new Vector3(0.11f, 0.06f, 0.03f), grey, "");
            room.soundText = room.soundButton.GetComponentInChildren<TMP_Text>(true);
            room.soundText.fontSize = 0.17f;
        }

        static SwarmButton Button(Transform panel, string name, Vector3 at, Vector3 size, Material mat, string label)
        {
            var t = Child(panel, "Knap " + name, at);
            var reach = t.gameObject.AddComponent<BoxCollider>();
            reach.isTrigger = true;
            reach.size = size * 0.8f;
            var body = t.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var button = t.gameObject.AddComponent<SwarmButton>();
            var plate = Shape(PrimitiveType.Cube, "Plade", t, Vector3.zero, size, mat);
            button.plate = plate.transform;
            button.pushDepth = 0.012f;
            button.clickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/BNG Framework/Sounds/click2.wav");
            Text(t, "Tekst", new Vector3(0f, 0f, -size.z * 0.5f - 0.002f), 0.26f, size.x, label);
            return button;
        }

        // ---------------------------------------------------------------

        static bool Furniture(Transform skin, MeshFilter mf, EdderkoppeRum room)
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (mf.sharedMesh == null || r == null || !r.enabled) return false;
            var b = r.bounds;
            // Kun det der staar i stuen, og som er stort nok til at kravle paa
            if (b.max.x < room.roomMin.x || b.min.x > room.roomMax.x || b.max.z < room.roomMin.z || b.min.z > room.roomMax.z) return false;
            if (b.size.magnitude < 0.25f || b.size.y < 0.02f || b.size.magnitude > 12f) return false;
            long triangles = 0;
            for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) triangles += mf.sharedMesh.GetIndexCount(i) / 3;
            var go = new GameObject("Flade: " + mf.name);
            go.layer = SwarmPlayer.EnemyLayer;
            go.transform.SetParent(skin, false);
            if (triangles > 30000)
            {
                go.transform.position = b.center;
                go.AddComponent<BoxCollider>().size = b.size;
                return true;
            }
            go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
            go.transform.localScale = mf.transform.lossyScale;
            go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            return true;
        }

        static void RaycastDown(Transform skin, Vector3 from, ref float y)
        {
            Physics.SyncTransforms();
            RaycastHit hit;
            float best = float.MinValue;
            foreach (var c in skin.GetComponentsInChildren<Collider>())
                if (c.Raycast(new Ray(from, Vector3.down), out hit, 1.2f) && hit.point.y > best) best = hit.point.y;
            // Bordet staar cirka 70 cm over gulvet. Alt andet er en fejlmaaling
            if (best > -0.6f && best < 0.1f) y = best;
            log.AppendLine("  bordets hoejde: " + y.ToString("0.00"));
        }

        static void Surface(Transform skin, Vector3 at, Vector3 size)
        {
            var t = Child(skin, "Flade", at);
            t.gameObject.layer = SwarmPlayer.EnemyLayer;
            t.gameObject.AddComponent<BoxCollider>().size = size;
        }

        static void Portal(Transform root, Vector3 at, Quaternion turn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Portal 2021 plus.prefab");
            if (prefab == null) { log.AppendLine("  MANGLER Portal 2021 plus.prefab - ingen vej hjem"); return; }
            var portal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            portal.name = "Portal hjem";
            portal.transform.localRotation = turn;
            portal.transform.localPosition = at;
            var m = TorusRunBuilder.Measure(portal);
            // Den er bygget til store baner. Her skal den passe ind i en stue
            float k = Mathf.Min(1f, 2.5f / Mathf.Max(0.1f, m.size.y));
            portal.transform.localScale *= k;
            m = TorusRunBuilder.Measure(portal);
            portal.transform.position += Vector3.up * (at.y - m.min.y);

            var switcher = portal.GetComponentInChildren<Portal2021SceneSwitcher>(true);
            if (switcher == null) throw new Exception("Portalen har ingen Portal2021SceneSwitcher");
            switcher.sceneToUnload = "EdderkoppeLand";
            switcher.sceneToLoad = "TutorialScenen";
            PrefabUtility.RecordPrefabInstancePropertyModifications(switcher);
            PrefabUtility.RecordPrefabInstancePropertyModifications(portal.transform);
            TMP_Text title = null;
            foreach (var t in portal.GetComponentsInChildren<TMP_Text>(true))
                if (title == null || t.fontSize > title.fontSize) title = t;
            foreach (var t in portal.GetComponentsInChildren<TMP_Text>(true))
            {
                t.text = t == title ? "Hjem" : "";
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }
        }

        static Transform Child(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        static void Box(string name, Transform parent, Vector3 at, Vector3 size, Material mat)
        {
            Shape(PrimitiveType.Cube, name, parent, at, size, mat).AddComponent<BoxCollider>();
        }

        static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static TMP_Text Text(Transform parent, string name, Vector3 at, float size, float width, string text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(width, 0.08f);
            go.transform.localPosition = at;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.text = text;
            return t;
        }

        static Material Mat(string name, Color color, float smooth, float glow, Material from = null)
        {
            var path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new Exception("Fandt ikke URP Lit. Er URP aktiv?");
                m = from != null ? new Material(from) : new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            m.SetColor("_EmissionColor", color * glow);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
