// Bygger TroldeHulen bag troldespejlet: en hule af Mads' egne svampe, en lysende aa med
// Aksels bro og podier til de store ting, eleverne laver. Kan koeres igen. Kun objektet
// "TroldeHulen" laves om. Det eleverne har faaet stillet op, ligger under "Elevernes ting".
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BNG;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static HKI.Setup.TroldeStudieBuilder;
using Object = UnityEngine.Object;

namespace HKI.Setup
{
    public static class TroldeHuleBuilder
    {
        const string SceneName = "TroldeHulen";
        const string ScenePath = "Assets/Scenes/TroldeHulen.unity";
        const string Folder = "Assets/Scenes/TroldeHulen";
        const string RootName = "TroldeHulen";
        const string Models = "Assets/Models/";
        const string Loft = "Assets/Models/TroldeStudiet/Skatte/";
        const string Menu = "Tools/AI/TroldeHulen/";
        const float A = 12f, B = 10f, H = 7.2f;     // hulens halve laengde og bredde, og hoejden

        static System.Random rnd;

        // Nord for aaen staar fem podier, syd for to
        static readonly Vector3[] Podiums =
        {
            new Vector3(-7.9f, 0f, 3.7f), new Vector3(-4.6f, 0f, 6.1f), new Vector3(0f, 0f, 7.0f),
            new Vector3(4.6f, 0f, 6.1f), new Vector3(7.9f, 0f, 3.7f),
            new Vector3(-6.9f, 0f, -4.6f), new Vector3(6.9f, 0f, -4.6f)
        };
        static readonly float[] SingerX = { -4.4f, -3.2f, -2.0f, 2.0f, 3.2f, 4.4f };

        // ---------------------------------------------------------------
        // Menu

        [MenuItem(Menu + "Byg hulen, og aabn spejlet", false, 350)]
        public static void Build()
        {
            if (Playing()) return;
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("TroldeHulen",
                "Hulen findes allerede. Bygger du den igen, forsvinder det, du selv har flyttet eller rettet i den - ogs\u00e5 svampene.\n\nKun det under \"Elevernes ting\" bliver bevaret.",
                "Byg den forfra", "Fortryd")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            log = new StringBuilder("TroldeHulen  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scenes", SceneName);
                var scene = File.Exists(ScenePath)
                    ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildIn(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("Scenen kunne ikke gemmes");
                InBuild(ScenePath);
                AssetDatabase.SaveAssets();
                log.AppendLine("  hulen er gemt");

                // Kun spejlet i studiet bliver roert
                log.AppendLine(OpenMirrorInStudio() ? "  spejlet i TroldeStudiet er aabnet" : "  ADVARSEL: fandt ikke Patriks spejl i TroldeStudiet");
                log.AppendLine("FAERDIG");
                Debug.Log("[TroldeHulen] Hulen er bygget. Koer Tools -> AI -> TroldeStudiet -> Proev nu, og gaa ind i spejlet.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("troldehulen.txt"), log.ToString());
            }
        }

        [MenuItem(Menu + "Proev nu", false, 351)]
        public static void Try()
        {
            if (!File.Exists(ScenePath)) { EditorUtility.DisplayDialog("TroldeHulen", "Byg hulen foerst.", "OK"); return; }
            SwarmQuickStart.Go(SceneName);
        }

        /// Laegger UV-map paa den klippe, der allerede staar der. Scenen og alt i den bliver ikke roert.
        [MenuItem(Menu + "Giv klippen UV-map", false, 353)]
        public static void GiveUV()
        {
            if (Playing()) return;
            log = new StringBuilder("TroldeHulen, UV-map  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            int done = 0;
            for (int part = 0; part < WallParts; part++)
            {
                var tri = new List<Vector3>(); var uv = new List<Vector2>();
                Wall(part, tri, uv);
                if (Dress("Vaeg " + (part + 1), tri, uv)) done++;
            }
            for (int part = 0; part < 4; part++)
            {
                var tri = new List<Vector3>();
                Floor(part, tri);
                if (Dress("Gulv " + (part + 1), tri, FloorUV(tri))) done++;
            }
            if (Dress("Drypsten", SpikeTri(7, 0f), SpikeUV(7, 0f))) done++;
            AssetDatabase.SaveAssets();
            log.AppendLine(done == 13 ? "FAERDIG" : "FEJL: kun " + done + " af 13");
            File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("troldehulen-uv.txt"), log.ToString());
            EditorUtility.DisplayDialog("TroldeHulen", done == 13
                ? "Klippen har f\u00e5et UV-map.\n\nL\u00e6g din tekstur i Base Map p\u00e5 materialet \"Hule klippe\", og s\u00e6t farven ved siden af til hvid."
                : "Kun " + done + " af 13 stykker fik UV-map. Se .ai/troldehulen-uv.txt", "OK");
        }

        // ---------------------------------------------------------------
        // Troldekrystallen: loeft den, og hulen bliver til traadnet

        const string CrystalRoot = "Krystalsokkel";
        const string WireSource = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/SpatialMappingWireframe.mat";

        /// Saetter soklen ind i den hule, der allerede staar. Alt andet bliver, som det er. Den ligger
        /// som sit eget rod-objekt, saa den overlever, hvis hulen bygges igen.
        [MenuItem(Menu + "Saet krystallen ind", false, 354)]
        public static void AddCrystal()
        {
            if (Playing()) return;
            if (!File.Exists(ScenePath)) { EditorUtility.DisplayDialog("TroldeHulen", "Byg hulen foerst.", "OK"); return; }
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            log = new StringBuilder("Troldekrystallen  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            string fault = null;
            try
            {
                var made = CrystalIn(scene);
                Undo.RegisterCreatedObjectUndo(made, "Saet krystallen ind");
                Selection.activeGameObject = made;
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                log.AppendLine("FAERDIG");
            }
            catch (Exception e)
            {
                fault = e.Message;
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("troldehulen-krystal.txt"), log.ToString());
            EditorUtility.DisplayDialog("TroldeHulen", fault == null
                ? "Krystallen st\u00e5r p\u00e5 sin sokkel til h\u00f8jre for stien. Flyt \"Krystalsokkel\", hvis den skal st\u00e5 et andet sted.\n\nHusk Ctrl+S."
                : "Det gik galt: " + fault, "OK");
        }

        static GameObject CrystalIn(Scene scene)
        {
            var at = new Vector3(1.15f, FloorY(1.15f, -4.35f), -4.35f);
            var turn = Quaternion.Euler(0f, 235f, 0f);      // forsiden mod der, hvor man ankommer
            Material rock = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == CrystalRoot)
                {
                    // Findes den allerede, bliver den staaende, hvor den er flyttet hen
                    at = go.transform.position; turn = go.transform.rotation;
                    Object.DestroyImmediate(go);
                    continue;
                }
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name == "Vaeg 1") rock = r.sharedMaterial;
            }
            var wire = Wire();
            var root = new GameObject(CrystalRoot);
            SceneManager.MoveGameObjectToScene(root, scene);
            var t = root.transform;
            t.SetPositionAndRotation(at, turn);

            var stone = Have("Hule podie");
            var ring = Have("Hule podiering");
            var body = Turned("Krystalsokkel", new[] { 0f, -0.1f, 0.30f, -0.1f, 0.30f, 0.06f, 0.19f, 0.16f, 0.16f, 0.80f, 0.25f, 0.92f, 0.25f, 1f, 0.10f, 1f, 0.07f, 0.9f, 0f, 0.9f });
            Solo(t, "Sokkel", body, rock != null ? rock : stone, Vector3.zero, Vector3.one);
            Solo(t, "Ring", Turned("Krystalring", new[] { 0.125f, 1f, 0.125f, 1.012f, 0.10f, 1.012f }), ring, Vector3.zero, Vector3.one);
            var hit = root.AddComponent<BoxCollider>();
            hit.center = new Vector3(0f, 0.44f, 0f);
            hit.size = new Vector3(0.4f, 0.88f, 0.4f);
            Deco("Plade", t, new Vector3(0f, 0.72f, 0.17f), new Vector3(0.36f, 0.15f, 0.05f), stone);
            Text(t, "Skilt", new Vector3(0f, 0.72f, 0.2f), 180f, 0.45f, new Vector2(0.33f, 0.13f), "L\u00f8ft krystallen,\nhvis du t\u00f8r");

            // Krystallen. Vaerten har skala 1, og spidsen forneden staar i hullet
            var zone = Zone(t, "Krystalplads", new Vector3(0f, 1.03f, 0f), 0.34f);
            var gem = Child(t, "Troldekrystal", new Vector3(0f, 1.03f, 0f));
            var gold = Mat("Troldekrystal", new Color(1f, 0.72f, 0.18f), 0.92f, 1.5f);
            Solo(gem, "Model", Turned("Troldekrystal", new[] { 0f, -0.12f, 0.055f, -0.03f, 0.062f, 0.16f, 0f, 0.28f }), gold, Vector3.zero, Vector3.one);
            // Den flytter sig, saa den maa ikke vaere statisk
            foreach (var r in gem.GetComponentsInChildren<Renderer>(true)) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
            int layer = LayerMask.NameToLayer("Grabbable");
            if (layer >= 0) gem.gameObject.layer = layer;
            var grip = gem.gameObject.AddComponent<CapsuleCollider>();
            grip.center = new Vector3(0f, 0.08f, 0f);
            grip.height = 0.38f;
            grip.radius = 0.055f;
            var weight = gem.gameObject.AddComponent<Rigidbody>();
            weight.mass = 0.5f;
            weight.interpolation = RigidbodyInterpolation.Interpolate;
            weight.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var grab = gem.gameObject.AddComponent<Grabbable>();
            zone.StartingItem = grab;
            zone.OnlyAllowNames = new List<string> { "Troldekrystal" };
            // Ryger den ud gennem gulvet, kommer den selv hjem
            var line = gem.gameObject.AddComponent<GalleriGenstand>();
            line.HomeZone = zone;
            line.HentHjemUnderY = -3f;

            var power = root.AddComponent<TroldeKrystal>();
            power.zone = zone;
            power.skjult = wire;
            power.beholder = new List<Material> { gold, ring };
            foreach (var name in new[] { "Krystal lilla", "Krystal cyan", "Krystal pink", "Hule vand", "Spejlglas" })
            {
                var m = Have(name);
                if (m != null) power.beholder.Add(m);
                else log.AppendLine("  ADVARSEL: fandt ikke " + name);
            }
            log.AppendLine("  sokkel: " + at + ", klippe: " + (rock != null ? rock.name : "fandt ikke Vaeg 1"));
            return root;
        }

        static Material Have(string name) { return AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/TroldeStudiet/" + name + ".mat"); }

        /// Vores egen kopi af Unitys materiale, saa stregernes tykkelse kan rettes.
        static Material Wire()
        {
            const string path = Folder + "/Traadnet.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var source = AssetDatabase.LoadAssetAtPath<Material>(WireSource);
            if (source == null) throw new Exception("Fandt ikke SpatialMappingWireframe i URP");
            m = new Material(source) { name = "Traadnet", enableInstancing = true };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// En sekskantet, drejet form. Profilen er radius og hoejde skiftevis, nedefra og op langs ydersiden.
        static Mesh Turned(string name, float[] profile)
        {
            const int Sides = 6;
            var tri = new List<Vector3>(); var uv = new List<Vector2>();
            float climb = 0f;
            for (int k = 0; k + 3 < profile.Length; k += 2)
            {
                float r0 = profile[k], y0 = profile[k + 1], r1 = profile[k + 2], y1 = profile[k + 3];
                float far = climb + new Vector2(r1 - r0, y1 - y0).magnitude / 2f;
                for (int i = 0; i < Sides; i++)
                {
                    float a = i * Mathf.PI * 2f / Sides, b = (i + 1) * Mathf.PI * 2f / Sides, mid = (a + b) * 0.5f;
                    Vector3 pa = Rim(a, r0, y0), pb = Rim(b, r0, y0), qa = Rim(a, r1, y1), qb = Rim(b, r1, y1);
                    var look = (pa + pb + qa + qb) * 0.25f + Rim(mid, y1 - y0, r0 - r1) * 20f;
                    Vector2 ta = new Vector2(-i * 0.14f, climb), tb = new Vector2(-(i + 1) * 0.14f, climb);
                    Vector2 sa = new Vector2(-i * 0.14f, far), sb = new Vector2(-(i + 1) * 0.14f, far);
                    if (r0 > 0f) FaceUV(tri, uv, pa, pb, qb, ta, tb, sb, look);
                    if (r1 > 0f) FaceUV(tri, uv, pa, qb, qa, ta, sb, sa, look);
                }
                climb = far;
            }
            return Keep(name, tri, uv);
        }

        static Vector3 Rim(float a, float r, float y) { return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }

        static bool Dress(string name, List<Vector3> tri, List<Vector2> uv)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/" + name + ".asset");
            if (mesh == null || mesh.vertexCount != uv.Count)
            {
                log.AppendLine("  " + name + (mesh == null ? ": findes ikke" : ": " + mesh.vertexCount + " punkter, ventede " + uv.Count));
                return false;
            }
            // Punkterne skal staa praecis, hvor vi regner med. Ellers passer UV'erne ikke til dem
            var now = mesh.vertices;
            float off = 0f;
            for (int i = 0; i < now.Length; i++) off = Mathf.Max(off, (now[i] - tri[i]).magnitude);
            if (off > 0.01f) { log.AppendLine("  " + name + ": formen er en anden, op til " + off + " m"); return false; }
            mesh.uv = uv.ToArray();
            mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            log.AppendLine("  " + name + ": ok");
            return true;
        }

        /// Elevernes vej ind for de store ting.
        [MenuItem(Menu + "Saet valgte modeller paa podierne", false, 352)]
        public static void AddPicked()
        {
            if (Playing()) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) { EditorUtility.DisplayDialog("TroldeHulen", "Aabn scenen TroldeHulen foerst.", "OK"); return; }
            var picked = Selection.GetFiltered<GameObject>(SelectionMode.Assets);
            if (picked.Length == 0) { EditorUtility.DisplayDialog("TroldeHulen", "Vaelg foerst en eller flere modeller i Project-vinduet.", "OK"); return; }
            log = new StringBuilder();
            var free = new List<TroldePodie>();
            foreach (var p in Object.FindObjectsByType<TroldePodie>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (p.ting == null) free.Add(p);
            free.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            var root = Students(scene);
            int done = 0;
            foreach (var o in picked)
            {
                var path = AssetDatabase.GetAssetPath(o);
                if (done >= free.Count) { log.AppendLine("Ikke plads til " + o.name); continue; }
                var folder = Path.GetFileName(Path.GetDirectoryName(path));
                var t = Big(root, free[done], path, 2.1f, 0f, o.name, folder == "Models" || folder == "Prefabs" ? "" : folder);
                if (t == null) continue;
                t.elevTing = true;
                Undo.RegisterCreatedObjectUndo(t.gameObject, "Saet paa podie");
                Selection.activeGameObject = t.gameObject;
                done++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorUtility.DisplayDialog("TroldeHulen", done + " sat paa en podie.\n\nRet navn og elev under TroldeTing i Inspector, og gem med Ctrl+S.\n\n" + log, "OK");
        }

        // ---------------------------------------------------------------

        static void BuildIn(Scene scene)
        {
            rnd = new System.Random(1989);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == RootName) Object.DestroyImmediate(go);
            var rootGo = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            var root = rootGo.transform;
            var cave = rootGo.AddComponent<TroldeHule>();
            cave.standPoint = Child(root, "Spillerplads", new Vector3(0f, FloorY(0f, -5f), -5f));

            Rock(root);
            Stream(root);
            cave.spejl = Frame(root, "Spejlet hjem til studiet", new Vector3(0f, FloorY(0f, -8f) - 0.03f, -8f), 180f, "TroldeStudiet", "Hjem til\nstudiet");

            var podiums = PodiumsIn(root);
            Mushrooms(root, cave);
            Crystals(root);
            Lamps(root);
            Jellyfish(root, cave);
            Text(Child(root, "Velkomst", Vector3.zero), "Skilt", new Vector3(0f, 3.4f, 2.5f), 0f, 5f, new Vector2(7f, 1.2f), "TROLDEHULEN").color = new Color(0.6f, 0.95f, 1f);

            int kept = 0;
            foreach (var t in Students(scene).GetComponentsInChildren<TroldeTing>(true))
            {
                TroldePodie p;
                if (t.plads == null || !podiums.TryGetValue(t.plads, out p) || p.ting != null) { log.AppendLine("  ADVARSEL: ingen podie til " + t.name); continue; }
                Link(t, p);
                kept++;
            }
            log.AppendLine("  elevting bevaret: " + kept);
            var examples = Child(root, "Eksempler", Vector3.zero);
            if (podiums["Podie 2"].ting == null)
                Big(examples, podiums["Podie 2"], Models + "flodhj\u00f8rning_Final2.fbx", 2.1f, 0f, "Flodhj\u00f8rningen", "Hede");
            if (podiums["Podie 4"].ting == null)
                Big(examples, podiums["Podie 4"], Loft + "Ruin let.fbx", 2.1f, 0f, "Ruinen", "Mathilde");
            EditorUtility.SetDirty(cave);
        }

        static Dictionary<string, TroldePodie> PodiumsIn(Transform root)
        {
            var found = new Dictionary<string, TroldePodie>();
            var stone = Mat("Hule podie", new Color(0.30f, 0.29f, 0.38f), 0.25f, 0f);
            var ring = Mat("Hule podiering", new Color(0.25f, 0.9f, 0.85f), 0.4f, 1.3f);
            var ideas = new[]
            {
                "Her mangler en\ndrage", "Her mangler et\nk\u00e6mpe monster", "Her mangler et helt\nslot eller et skib",
                "Her mangler noget,\nman kan g\u00e5 ind i", "Her mangler en\nstatue af en helt", "Her mangler et\nk\u00f8ret\u00f8j", "Her mangler noget,\ningen har set f\u00f8r"
            };
            for (int i = 0; i < Podiums.Length; i++)
            {
                var at = Podiums[i];
                at.y = FloorY(at.x, at.z);
                var t = Child(root, "Podie " + (i + 1), at);
                t.localRotation = Quaternion.LookRotation(new Vector3(-at.x, 0f, -at.z));   // +Z mod midten
                NoShadow(Shape(PrimitiveType.Cylinder, "Ring", t, new Vector3(0f, 0.03f, 0f), new Vector3(2.75f, 0.05f, 2.75f), ring, false));
                Shape(PrimitiveType.Cylinder, "Sten", t, new Vector3(0f, 0.11f, 0f), new Vector3(2.5f, 0.13f, 2.5f), stone, false);
                var hit = t.gameObject.AddComponent<BoxCollider>();
                hit.center = new Vector3(0f, 0.11f, 0f);
                hit.size = new Vector3(2.0f, 0.26f, 2.0f);
                var post = Child(t, "Skiltestander", new Vector3(0f, 0.1f, 1.45f));
                Deco("Stang", post, new Vector3(0f, 0.3f, 0f), new Vector3(0.06f, 0.75f, 0.06f), stone);
                Deco("Plade", post, new Vector3(0f, 0.8f, 0f), new Vector3(0.95f, 0.36f, 0.04f), stone);
                var podium = t.gameObject.AddComponent<TroldePodie>();
                podium.opgave = ideas[i];
                // Laeses inde fra midten af hulen
                podium.skilt = Text(post, "Skilt", new Vector3(0f, 0.8f, 0.03f), 180f, 1f, new Vector2(0.9f, 0.32f), ideas[i]);
                found[t.name] = podium;
            }
            return found;
        }

        static TroldeTing Big(Transform parent, TroldePodie podium, string path, float size, float yaw, string title, string maker)
        {
            var model = Put(parent, title, path, Vector3.zero, yaw, 0f, 0f, size);
            if (model == null) return null;
            Solid(model);
            var thing = model.gameObject.AddComponent<TroldeTing>();
            thing.titel = title;
            thing.lavetAf = maker;
            Link(thing, podium);
            return thing;
        }

        static void Link(TroldeTing thing, TroldePodie podium)
        {
            thing.plads = podium.name;
            thing.transform.SetPositionAndRotation(podium.transform.position + Vector3.up * 0.24f, podium.transform.rotation);
            podium.ting = thing;
            podium.Opdater();
            EditorUtility.SetDirty(podium);
            EditorUtility.SetDirty(thing);
        }

        // ---------------------------------------------------------------
        // Klippen

        static float StreamZ(float x) { return 0.9f * Mathf.Sin(x * 0.42f); }

        static float Smooth(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        static float FloorY(float x, float z)
        {
            float flat = 1f;
            Action<float, float, float> calm = (cx, cz, r) =>
                flat = Mathf.Min(flat, Smooth((Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) - r) / 1.2f));
            foreach (var p in Podiums) calm(p.x, p.z, 1.6f);
            calm(0f, -8f, 2f); calm(0f, -5.5f, 1.2f); calm(0f, -3f, 1f); calm(0f, 3f, 1f);
            float y = Mathf.Max(-0.05f, (Mathf.PerlinNoise(x * 0.35f + 50f, z * 0.35f + 50f) - 0.45f) * 0.5f * flat);
            float t = x * x / (A * A) + z * z / (B * B);
            if (t > 0.8f) y += (t - 0.8f) * 2f;
            float stream = Smooth((1.9f - Mathf.Abs(z - StreamZ(x))) / 0.9f);
            return Mathf.Lerp(y, -0.5f, stream);
        }

        static Vector3 Shell(float turn, float v)
        {
            float a = turn * Mathf.PI * 2f, up = v * Mathf.PI * 0.5f;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            float wide = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(up)), 0.55f);
            float k = 1f + 0.16f * (Mathf.PerlinNoise(c * 1.6f + 9f, s * 1.6f + 9f + v * 2.5f) - 0.5f)
                         + 0.09f * (Mathf.PerlinNoise(c * 5f + 30f, s * 5f + 30f + v * 8f) - 0.5f);
            float x = A * wide * c * k, z = B * wide * s * k;
            float y = -1f + (H + 1f) * Mathf.Pow(Mathf.Sin(up), 0.9f) + 1.6f * Mathf.Sin(up) * (Mathf.PerlinNoise(x * 0.35f + 70f, z * 0.35f + 70f) - 0.5f);
            return new Vector3(x, y, z);
        }

        // Teksturen gentages 16 gange rundt langs vaeggen, og saa fylder den cirka 4,3 m hver gang.
        // Raekkerne under CeilingRow er foldet ud som en rulle tapet. Resten er loft og set lige nedefra.
        const int WallU = 96, WallV = 26, WallParts = 8, CeilingRow = 14, Around = 16;
        const float Tile = 4.3f;

        static void Wall(int part, List<Vector3> tri, List<Vector2> uv)
        {
            var middle = new Vector3(0f, 2f, 0f);
            // Afstanden op langs en vaeg uden buler
            var climb = new float[WallV + 1];
            for (int v = 1; v <= WallV; v++)
            {
                Func<int, Vector2> side = n =>
                {
                    float up = n / (float)WallV * Mathf.PI * 0.5f;
                    return new Vector2((A + B) * 0.5f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(up)), 0.55f), (H + 1f) * Mathf.Pow(Mathf.Sin(up), 0.9f));
                };
                climb[v] = climb[v - 1] + (side(v) - side(v - 1)).magnitude / Tile;
            }
            for (int u = part * WallU / WallParts; u < (part + 1) * WallU / WallParts; u++)
                for (int v = 0; v < WallV; v++)
                {
                    float u0 = (u % WallU) / (float)WallU, u1 = ((u + 1) % WallU) / (float)WallU, v0 = v / (float)WallV, v1 = (v + 1) / (float)WallV;
                    Vector3 a = Shell(u0, v0), b = Shell(u1, v0), c = Shell(u1, v1), d = Shell(u0, v1);
                    Vector2 ta, tb, tc, td;
                    if (v < CeilingRow)
                    {
                        // Minus, fordi vi ser vaeggen indefra. Ellers ville skrift staa spejlvendt
                        float left = -u * Around / (float)WallU, right = -(u + 1) * Around / (float)WallU;
                        ta = new Vector2(left, climb[v]); tb = new Vector2(right, climb[v]);
                        tc = new Vector2(right, climb[v + 1]); td = new Vector2(left, climb[v + 1]);
                    }
                    else
                    {
                        ta = new Vector2(a.x, -a.z) / Tile; tb = new Vector2(b.x, -b.z) / Tile;
                        tc = new Vector2(c.x, -c.z) / Tile; td = new Vector2(d.x, -d.z) / Tile;
                    }
                    FaceUV(tri, uv, a, b, c, ta, tb, tc, middle);
                    if (v < WallV - 1) FaceUV(tri, uv, a, c, d, ta, tc, td, middle);
                }
        }

        static void FaceUV(List<Vector3> tri, List<Vector2> uv, Vector3 a, Vector3 b, Vector3 c, Vector2 ta, Vector2 tb, Vector2 tc, Vector3 look)
        {
            Face(tri, a, b, c, look);
            bool straight = tri[tri.Count - 2] == b;
            uv.Add(ta);
            uv.Add(straight ? tb : tc);
            uv.Add(straight ? tc : tb);
        }

        static void Floor(int part, List<Vector3> tri)
        {
            const float Step = 0.5f;
            var up = new Vector3(0f, 100f, 0f);
            for (int i = 0; i < 28; i++)
                for (int j = 0; j < 24; j++)
                {
                    float x0 = (part % 2 == 0 ? -14f : 0f) + i * Step, z0 = (part < 2 ? -12f : 0f) + j * Step;
                    float cx = x0 + Step * 0.5f, cz = z0 + Step * 0.5f;
                    if (cx * cx / (A * A) + cz * cz / (B * B) > 1.4f) continue;
                    Vector3 a = Ground(x0, z0), b = Ground(x0 + Step, z0), c = Ground(x0 + Step, z0 + Step), d = Ground(x0, z0 + Step);
                    Face(tri, a, b, c, up);
                    Face(tri, a, c, d, up);
                }
        }

        static List<Vector2> FloorUV(List<Vector3> tri)
        {
            var uv = new List<Vector2>();
            foreach (var p in tri) uv.Add(new Vector2(p.x, p.z) / Tile);
            return uv;
        }

        /// En drypsten rulles ud fra sin egen facon, saa den faar samme klippe som vaeggen.
        static List<Vector2> SpikeUV(int sides, float shaft)
        {
            var uv = new List<Vector2>();
            foreach (var p in SpikeTri(sides, shaft))
            {
                float a = Mathf.Repeat(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2f), 1f);
                int side = uv.Count / 3;                       // kun rigtigt for kegler: en trekant pr. side
                if (p.y > 0.99f) a = (side + 0.5f) / sides;
                else if (side == sides - 1 && a < 0.5f / sides) a = 1f;
                uv.Add(new Vector2(a * 0.35f, p.y * 0.4f));
            }
            return uv;
        }

        static void Rock(Transform root)
        {
            var rock = Child(root, "Klippe", Vector3.zero);
            var wall = Mat("Hule klippe", new Color(0.36f, 0.33f, 0.50f), 0.12f, 0f);
            var ground = Mat("Hule gulv", new Color(0.30f, 0.33f, 0.40f), 0.18f, 0f);

            // Delt i otte og fire stykker: hvert objekt kan kun lyses op af otte lamper
            for (int part = 0; part < WallParts; part++)
            {
                var tri = new List<Vector3>(); var uv = new List<Vector2>();
                Wall(part, tri, uv);
                Slab(rock, "Vaeg " + (part + 1), tri, uv, wall);
            }
            for (int part = 0; part < 4; part++)
            {
                var tri = new List<Vector3>();
                Floor(part, tri);
                Slab(rock, "Gulv " + (part + 1), tri, FloorUV(tri), ground);
            }

            // Drypsten fra loftet og op af gulvet langs vaeggen
            var cone = Keep("Drypsten", SpikeTri(7, 0f), SpikeUV(7, 0f));
            for (int i = 0; i < 34; i++)
            {
                var at = Shell(Next(0f, 1f), Next(0.42f, 0.97f));
                var s = Solo(rock, "Drypsten", cone, wall, at + Vector3.up * 0.35f, new Vector3(Next(0.25f, 0.6f), Next(0.9f, 2.6f), Next(0.25f, 0.6f)));
                s.localRotation = Quaternion.Euler(180f, Next(0f, 360f), 0f);
            }
            for (int i = 0; i < 22; i++)
            {
                float a = Next(0f, Mathf.PI * 2f), far = Next(0.9f, 0.96f);
                float x = A * far * Mathf.Cos(a), z = B * far * Mathf.Sin(a);
                if (Mathf.Abs(x) < 2.4f && z < 0f) continue;
                Solo(rock, "Drypsten", cone, wall, new Vector3(x, FloorY(x, z) - 0.1f, z), new Vector3(Next(0.3f, 0.7f), Next(0.6f, 1.9f), Next(0.3f, 0.7f)));
            }
        }

        static Vector3 Ground(float x, float z) { return new Vector3(x, FloorY(x, z), z); }

        /// En trekant der altid vender mod punktet 'look'.
        static void Face(List<Vector3> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 look)
        {
            tri.Add(a);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), look - a) > 0f) { tri.Add(b); tri.Add(c); }
            else { tri.Add(c); tri.Add(b); }
        }

        static void Slab(Transform parent, string name, List<Vector3> tri, List<Vector2> uv, Material mat)
        {
            var mesh = Keep(name, tri, uv);
            var t = Child(parent, name, Vector3.zero);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            t.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// Flade trekanter med hver sin normal. Det giver det kantede klippe-look.
        static Mesh Keep(string name, List<Vector3> tri, List<Vector2> uv = null)
        {
            var path = Folder + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = mesh == null;
            if (made) mesh = new Mesh { name = name };
            else mesh.Clear();
            var index = new int[tri.Count];
            for (int i = 0; i < index.Length; i++) index[i] = i;
            mesh.vertices = tri.ToArray();
            mesh.triangles = index;
            mesh.RecalculateNormals();
            if (uv != null) { mesh.uv = uv.ToArray(); mesh.RecalculateTangents(); }
            mesh.RecalculateBounds();
            if (made) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// En kegle (skaft = 0) eller en krystal: hoejde 1, bredde 1, bunden i nulpunktet.
        static Mesh Spike(string name, int sides, float shaft) { return Keep(name, SpikeTri(sides, shaft)); }

        static List<Vector3> SpikeTri(int sides, float shaft)
        {
            var tri = new List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                var p = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                var q = new Vector3(Mathf.Cos(b) * 0.5f, 0f, Mathf.Sin(b) * 0.5f);
                var outside = (p + q) * 20f + Vector3.up * 5f;
                var top = new Vector3(0f, 1f, 0f);
                Vector3 p1 = p * 0.85f + Vector3.up * shaft, q1 = q * 0.85f + Vector3.up * shaft;
                if (shaft > 0f) { Face(tri, p, q, q1, outside); Face(tri, p, q1, p1, outside); Face(tri, p1, q1, top, outside); }
                else Face(tri, p, q, top, outside);
            }
            return tri;
        }

        static Transform Solo(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Vector3 size)
        {
            var t = Child(parent, name, at);
            t.localScale = size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            return t;
        }

        static float Next(float a, float b) { return a + (b - a) * (float)rnd.NextDouble(); }

        // ---------------------------------------------------------------
        // Aaen med Aksels bro og Josephs piratskib

        static void Stream(Transform root)
        {
            var t = Child(root, "Aaen", Vector3.zero);
            var water = Mat("Hule vand", new Color(0.05f, 0.45f, 0.60f), 0.92f, 0.55f);
            var flat = new List<Vector3>();
            var up = new Vector3(0f, 100f, 0f);
            for (int i = 0; i < 52; i++)
            {
                float x0 = -13f + i * 0.5f, x1 = x0 + 0.5f;
                Vector3 a = new Vector3(x0, -0.17f, StreamZ(x0) - 1.9f), b = new Vector3(x1, -0.17f, StreamZ(x1) - 1.9f);
                Vector3 c = new Vector3(x1, -0.17f, StreamZ(x1) + 1.9f), d = new Vector3(x0, -0.17f, StreamZ(x0) + 1.9f);
                Face(flat, a, b, c, up);
                Face(flat, a, c, d, up);
            }
            Solo(t, "Vand", Keep("Vand", flat), water, Vector3.zero, Vector3.one);

            var bridge = Put(t, "Aksels bro", Hede + "AkselsBro/Aksels bro final.fbx", new Vector3(0f, -0.08f, 0f), 0f, 1.55f, 0f);
            if (bridge != null)
            {
                foreach (var id in AssetDatabase.FindAssets("t:Material", new[] { Hede + "AkselsBro" }))
                {
                    Paint(bridge, AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id)));
                    break;
                }
                foreach (var mf in bridge.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
            Put(t, "Piratskibet (Joseph)", Models + "Joseph-modeller/pirat skib/pirate ship.fbx", new Vector3(5.6f, -0.32f, StreamZ(5.6f)), 78f, 2.1f, 0f);
        }

        // ---------------------------------------------------------------
        // Svampene. Alle er fra Mads' Svamp.fbx: Vegitation 3 og 6 har hat, resten er planter.

        static GameObject[] plants;
        static Material[] caps, stems;

        static void Mushrooms(Transform root, TroldeHule cave)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Hede + "Svamp/Svamp.fbx");
            if (asset == null) throw new Exception("Svamp.fbx findes ikke paa denne maskine");
            plants = new GameObject[7];
            foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
                for (int i = 1; i <= 6; i++)
                    if (mf.name == "Vegitation" + i) plants[i] = mf.gameObject;
            if (plants[6] == null || plants[3] == null) throw new Exception("Fandt ikke Vegitation3 og 6 i Svamp.fbx");

            var skins = Hede + "Svamp/sub text/";
            caps = new[]
            {
                Glowing("Svampehat roed", skins + "svamp mat1/Svamp1.mat", new Color(1f, 0.55f, 0.75f)),
                Glowing("Svampehat blaa", skins + "Slidt maling/svarmp2.mat", new Color(0.45f, 0.85f, 1f)),
                Glowing("Svampehat groen", skins + "Bylle text/Svamp3.mat", new Color(0.6f, 1f, 0.7f))
            };
            stems = new[]
            {
                Mat("Svampestok lilla", new Color(0.55f, 0.35f, 0.85f), 0.4f, 0.35f),
                Mat("Svampestok tyrkis", new Color(0.20f, 0.70f, 0.70f), 0.4f, 0.35f),
                Mat("Svampestok lys", new Color(0.75f, 0.70f, 0.60f), 0.3f, 0.15f)
            };

            // Kaemperne
            var giants = Child(root, "Kaempesvampe", Vector3.zero);
            Plant(giants, 6, -2.4f, 4.3f, 3.6f, 0, 0);
            Plant(giants, 6, 2.6f, 4.1f, 2.9f, 1, 1);
            Plant(giants, 6, -9.3f, -0.9f, 4.2f, 2, 2);
            Plant(giants, 6, 9.4f, -1.4f, 3.8f, 0, 1);
            Plant(giants, 3, -3.5f, -7.0f, 3.1f, 1, 0);
            Plant(giants, 6, 3.7f, -6.9f, 3.3f, 2, 2);

            // Syngesvampene paa raekke langs aaen: en femtonet skala
            var notes = new[] { 261.63f, 293.66f, 329.63f, 392f, 440f, 523.25f };
            var choir = Child(root, "Syngesvampe", Vector3.zero);
            for (int i = 0; i < SingerX.Length; i++)
            {
                float tall = 1.15f - i * 0.1f;
                var t = Plant(choir, 6, SingerX[i], -3.4f, tall, i % 3, i % 3);
                if (t == null) continue;
                t.name = "Syngesvamp " + (i + 1);
                cave.syngesvampe.Add(new TroldeHule.Syngesvamp { sted = t, hat = t.GetComponentInChildren<Renderer>(true), frekvens = notes[i], hoejde = tall });
            }

            // Resten vokser vildt, hvor der er plads
            var wild = Child(root, "Vilde svampe", Vector3.zero);
            int grown = 0;
            for (int tries = 0; tries < 900 && grown < 95; tries++)
            {
                float x = Next(-A, A), z = Next(-B, B), t = x * x / (A * A) + z * z / (B * B);
                if (t > 0.9f || !Room(x, z)) continue;
                bool edge = t > 0.55f;
                float pick = Next(0f, 1f);
                int kind = pick < 0.42f ? 6 : pick < 0.68f ? 3 : 1 + rnd.Next(5);
                var p = Plant(wild, kind, x, z, edge ? Next(0.35f, 1.5f) : Next(0.15f, 0.5f), rnd.Next(3), rnd.Next(3));
                if (p == null) continue;
                foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
                grown++;
            }
            log.AppendLine("  vilde svampe: " + grown);
        }

        /// Er der fri plads? Ikke i aaen, paa stien, ved spejlet, paa podierne eller oven i syngesvampene.
        static bool Room(float x, float z)
        {
            if (Mathf.Abs(z - StreamZ(x)) < 2.1f) return false;
            if (Mathf.Abs(x) < 1.5f && z < 4.5f) return false;
            if (Mathf.Abs(x) < 2.6f && z < -6f) return false;
            foreach (var p in Podiums)
            {
                float dx = x - p.x, dz = z - p.z;
                if (dx * dx + dz * dz < 2.1f * 2.1f) return false;
                // Hold ogsaa udsynet til skiltet frit
                float far = Mathf.Sqrt(p.x * p.x + p.z * p.z), sx = p.x - p.x / far * 2f - x, sz = p.z - p.z / far * 2f - z;
                if (sx * sx + sz * sz < 1.2f) return false;
            }
            foreach (var sx in SingerX) if (Mathf.Abs(x - sx) < 0.7f && Mathf.Abs(z + 3.4f) < 0.9f) return false;
            return true;
        }

        static Transform Plant(Transform parent, int kind, float x, float z, float tall, int cap, int stem)
        {
            var from = plants[kind];
            if (from == null) return null;
            var holder = Child(parent, kind == 3 || kind == 6 ? "Svamp" : "Plante", new Vector3(x, FloorY(x, z) - 0.03f * tall, z));
            var copy = Object.Instantiate(from, holder);
            copy.name = "Model";
            copy.transform.localPosition = Vector3.zero;
            var b = TorusRunBuilder.Measure(copy);
            if (b.size.y < 0.0001f) { Object.DestroyImmediate(holder.gameObject); return null; }
            copy.transform.localScale *= tall / b.size.y;
            b = TorusRunBuilder.Measure(copy);
            copy.transform.position += new Vector3(holder.position.x - b.center.x, holder.position.y - b.min.y, holder.position.z - b.center.z);
            holder.localRotation = Quaternion.Euler(Next(-4f, 4f), Next(0f, 360f), Next(-4f, 4f));

            var r = copy.GetComponent<Renderer>();
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                mats[i] = mats[i] != null && mats[i].name.StartsWith("svampe_hat", StringComparison.Ordinal) ? caps[cap] : stems[stem];
            r.sharedMaterials = mats;
            if (tall < 1.2f) r.shadowCastingMode = ShadowCastingMode.Off;
            else
            {
                var body = holder.gameObject.AddComponent<CapsuleCollider>();
                body.height = tall;
                body.radius = tall * 0.07f;
                body.center = Vector3.up * (tall * 0.5f);
            }
            return holder;
        }

        /// En kopi af Mads' svampemateriale, der lyser med sin egen tekstur.
        static Material Glowing(string name, string from, Color glow)
        {
            var m = Mat(name, Color.white, 0.45f, 0.01f);
            var skin = AssetDatabase.LoadAssetAtPath<Material>(from);
            Texture tex = null;
            if (skin != null) tex = skin.HasProperty("_BaseMap") ? skin.GetTexture("_BaseMap") : null;
            if (tex == null && skin != null && skin.HasProperty("_MainTex")) tex = skin.GetTexture("_MainTex");
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_EmissionMap", tex);
            }
            else
            {
                m.SetColor("_BaseColor", glow);
                log.AppendLine("  ADVARSEL: ingen tekstur i " + from);
            }
            m.SetColor("_EmissionColor", glow * 0.9f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------

        static void Crystals(Transform root)
        {
            var holder = Child(root, "Krystaller", Vector3.zero);
            var mesh = Spike("Krystal", 6, 0.72f);
            var colors = new[]
            {
                Mat("Krystal lilla", new Color(0.60f, 0.25f, 1f), 0.9f, 1.1f),
                Mat("Krystal cyan", new Color(0.15f, 0.85f, 1f), 0.9f, 1.0f),
                Mat("Krystal pink", new Color(1f, 0.30f, 0.65f), 0.9f, 0.9f)
            };
            int groups = 0;
            for (int tries = 0; tries < 200 && groups < 13; tries++)
            {
                float a = Next(0f, Mathf.PI * 2f), far = Next(0.84f, 0.92f);
                float x = A * far * Mathf.Cos(a), z = B * far * Mathf.Sin(a);
                if (!Room(x, z)) continue;
                var mat = colors[groups % 3];
                for (int i = 0; i < 5; i++)
                {
                    float cx = x + Next(-0.35f, 0.35f), cz = z + Next(-0.35f, 0.35f), tall = Next(0.5f, 1.7f);
                    var c = Solo(holder, "Krystal", mesh, mat, new Vector3(cx, FloorY(cx, cz) - 0.1f, cz), new Vector3(tall * 0.24f, tall, tall * 0.24f));
                    c.localRotation = Quaternion.Euler(Next(-28f, 28f), Next(0f, 360f), Next(-28f, 28f));
                }
                groups++;
            }
        }

        static void Lamps(Transform root)
        {
            var t = Child(root, "Lys", Vector3.zero);
            Lamp(t, new Vector3(-6.3f, 2.8f, 4.2f), new Color(0.35f, 1f, 0.85f), 11f, 9f);
            Lamp(t, new Vector3(6.3f, 2.8f, 4.2f), new Color(0.85f, 0.45f, 1f), 11f, 9f);
            Lamp(t, new Vector3(0f, 3.6f, 5.4f), new Color(0.55f, 0.85f, 1f), 11f, 9f);
            Lamp(t, new Vector3(-6.2f, 2.6f, -4f), new Color(1f, 0.45f, 0.75f), 9f, 8f);
            Lamp(t, new Vector3(6.2f, 2.6f, -4f), new Color(0.45f, 1f, 0.7f), 9f, 8f);
            Lamp(t, new Vector3(0f, 3f, -5.6f), new Color(0.65f, 0.55f, 1f), 10f, 8f);
            Lamp(t, new Vector3(0f, 2.9f, 0f), new Color(0.35f, 0.85f, 1f), 7f, 7f);
        }

        static void Lamp(Transform parent, Vector3 at, Color color, float power, float range)
        {
            var l = Child(parent, "Lys", at).gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = power;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        static void Jellyfish(Transform root, TroldeHule cave)
        {
            var holder = Child(root, "Vandmaend (OliverB)", Vector3.zero);
            var skin = Mat("Vandmand", new Color(0.30f, 0.75f, 1f), 0.8f, 0.9f);
            var spots = new[] { new Vector3(-4f, 4.3f, 1.2f), new Vector3(4.2f, 4.7f, 2.4f), new Vector3(1f, 5f, -3f) };
            var sizes = new[] { 1.1f, 0.8f, 0.6f };
            for (int i = 0; i < spots.Length; i++)
            {
                var t = Put(holder, "Vandmand", Loft + "Vandmand let.fbx", spots[i], i * 120f, sizes[i], 0f);
                if (t == null) return;
                Paint(t, skin);
                Shadowless(t);
                cave.svaevere.Add(t);
            }
        }
    }
}
