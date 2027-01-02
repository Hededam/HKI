// Bygger scenen TroldeStudiet: et tv-studie hvor elevernes ting staar paa hylder og
// bliver anmeldt. Kan koeres igen. Den laver kun om paa objektet "TroldeStudiet".
// Det eleverne har faaet stillet op, ligger under "Elevernes ting" og bevares.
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
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace HKI.Setup
{
    public static class TroldeStudieBuilder
    {
        const string SceneName = "TroldeStudiet";
        const string ScenePath = "Assets/Scenes/TroldeStudiet.unity";
        const string Folder = "Assets/Scenes/TroldeStudiet";
        const string RootName = "TroldeStudiet";
        const string StudentRoot = "Elevernes ting";
        const string Mine = "Assets/Models/TroldeStudiet/";
        internal const string Hede = "Assets/Models/Hede-modeller/";
        const string Film = "Assets/Film/MY ANIMATIONS 2.0.mp4";
        const string Menu = "Tools/AI/TroldeStudiet/";
        const float Stage = 0.12f;          // scenegulvets hoejde
        const float Top = 4.7f;             // rummets hoejde
        const int Columns = 4;              // pladser pr. hylde, to hylder pr. hjoerne
        const int MaxTriangles = 60000;

        internal static StringBuilder log;

        // ---------------------------------------------------------------
        // Menu

        [MenuItem(Menu + "Byg studiet", false, 340)]
        public static void Build()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            log = new StringBuilder("TroldeStudiet  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Scenes", SceneName);
                NormalMaps();
                bool exists = File.Exists(ScenePath);
                var scene = exists
                    ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildIn(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("Scenen kunne ikke gemmes");
                InBuild(ScenePath);
                AssetDatabase.SaveAssets();
                log.AppendLine("FAERDIG - scenen er gemt.");
                Debug.Log("[TroldeStudiet] Studiet er bygget. Koer Tools -> AI -> TroldeStudiet -> Proev nu.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("troldestudiet.txt"), log.ToString());
            }
        }

        [MenuItem(Menu + "Proev nu", false, 341)]
        public static void Try()
        {
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("TroldeStudiet", "Byg studiet foerst.", "OK");
                return;
            }
            SwarmQuickStart.Go(SceneName);
        }

        /// Retter kun kortene i den scene der allerede er bygget. Alt andet er uroert.
        [MenuItem(Menu + "Goer spillekortene gribbare", false, 342)]
        public static void CardsNow()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int done = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name == "Spillekort" && t.parent != null && t.parent.name == "Gaestesofa") done += Cards(t);
            if (done > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorUtility.DisplayDialog("TroldeStudiet", done > 0
                ? done + " kort kan nu gribes. Scenen er gemt."
                : "Ingen kort at rette. De er enten gribbare i forvejen, eller ogsaa er \"Spillekort\" flyttet eller omdoebt.", "OK");
        }

        [MenuItem(Menu + "Saet valgte modeller paa hylden/Fantasy", false, 360)]
        internal static void AddFantasy() { Add("Fantasy"); }
        [MenuItem(Menu + "Saet valgte modeller paa hylden/Film og monstre", false, 361)]
        internal static void AddFilm() { Add("Film og monstre"); }
        [MenuItem(Menu + "Saet valgte modeller paa hylden/Spil", false, 362)]
        internal static void AddGames() { Add("Spil"); }
        [MenuItem(Menu + "Saet valgte modeller paa hylden/Rummet", false, 363)]
        internal static void AddSpace() { Add("Rummet"); }
        [MenuItem(Menu + "Saet valgte modeller paa hylden/Tegneserier", false, 364)]
        internal static void AddComics() { Add("Tegneserier"); }

        /// Elevernes vej ind: vaelg modeller i Project-vinduet, vaelg et hjoerne i menuen.
        internal static void Add(string corner)
        {
            if (Playing()) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("TroldeStudiet", "Aabn scenen TroldeStudiet foerst.", "OK");
                return;
            }
            var picked = new List<string>();
            foreach (var o in Selection.GetFiltered<GameObject>(SelectionMode.Assets))
                picked.Add(AssetDatabase.GetAssetPath(o));
            if (picked.Count == 0)
            {
                EditorUtility.DisplayDialog("TroldeStudiet", "Vaelg foerst en eller flere modeller i Project-vinduet.", "OK");
                return;
            }

            log = new StringBuilder();
            var free = new List<TroldePlads>();
            foreach (var p in Object.FindObjectsByType<TroldePlads>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (p.name.StartsWith(corner + " ", StringComparison.Ordinal) && p.zone != null && p.zone.StartingItem == null) free.Add(p);
            free.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var root = Students(scene);
            int done = 0;
            foreach (var path in picked)
            {
                if (done >= free.Count) { log.AppendLine("Ikke plads til " + Path.GetFileName(path)); continue; }
                var folder = Path.GetFileName(Path.GetDirectoryName(path));
                var thing = Thing(root, path, free[done], 0.55f, 0f, Path.GetFileNameWithoutExtension(path),
                                  folder == "Models" || folder == "Prefabs" ? "" : folder, "");
                if (thing == null) continue;
                thing.elevTing = true;
                Undo.RegisterCreatedObjectUndo(thing.gameObject, "Saet paa hylden");
                Selection.activeGameObject = thing.gameObject;
                done++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorUtility.DisplayDialog("TroldeStudiet", done + " sat paa hylden \"" + corner + "\".\n\n"
                + "Ret navn, elev og film under TroldeTing i Inspector, og gem med Ctrl+S.\n\n" + log, "OK");
        }

        internal static bool Playing()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return false;
            EditorUtility.DisplayDialog("TroldeStudiet", "Stop Play foerst.", "OK");
            return true;
        }

        // ---------------------------------------------------------------
        // Studiet. Hele rummet er 14 x 12 meter. Scenen er mod +Z.

        internal static void BuildIn(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == RootName) Object.DestroyImmediate(go);

            var rootGo = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            var root = rootGo.transform;
            var studio = rootGo.AddComponent<TroldeStudie>();
            studio.velkomst = "Velkommen i studiet!\nStil en ting p\u00e5 bordet,\ns\u00e5 anmelder vi den.";
            studio.replikker = new List<string>
            {
                "Den her har ligget under min bro i 300 \u00e5r. Jeg giver den fem ud af seks sten!",
                "Er det kunst? Er det et monster? Det er begge dele!",
                "Min bedstemor havde en magen til. Hun spiste den.",
                "Nu har jeg set alt. Og jeg har set meget, for jeg blinker aldrig.",
                "Hvem har lavet den? Kom herop og tag imod klapsalver!",
                "Den er s\u00e5 flot, at jeg n\u00e6sten smiler. N\u00e6sten."
            };
            studio.standPoint = Child(root, "Spillerplads", new Vector3(0f, 0f, -2.9f));

            Room(root);
            Screen(root, studio);
            HostDesk(root, studio);
            Guests(root);
            Technique(root, studio);
            Lights(root);
            Posters(root);

            var places = new Dictionary<string, TroldePlads>();
            Corner(root, places, "Fantasy", new Vector3(-6.9f, 0f, -1.6f), -90f, new Color(0.15f, 0.55f, 0.25f),
                   "Her mangler et\nmagisk v\u00e5ben", "Her mangler noget\nfra et eventyr");
            Corner(root, places, "Film og monstre", new Vector3(-6.9f, 0f, 2.9f), -90f, new Color(0.65f, 0.12f, 0.12f),
                   "Her mangler et\nmonster", "Her mangler noget fra\nen film, du elsker");
            Corner(root, places, "Spil", new Vector3(6.9f, 0f, -1.6f), 90f, new Color(0.85f, 0.45f, 0.05f),
                   "Her mangler noget fra\net spil, du elsker", "Her mangler en\nspilfigur, du selv\nhar fundet p\u00e5");
            Corner(root, places, "Rummet", new Vector3(6.9f, 0f, 2.9f), 90f, new Color(0.1f, 0.3f, 0.8f),
                   "Her mangler et\nrumskib", "Her mangler et v\u00e6sen\nfra en anden planet");
            Corner(root, places, "Tegneserier", new Vector3(-4.6f, 0f, -5.9f), 180f, new Color(0.75f, 0.6f, 0.05f),
                   "Her mangler en\nsuperhelt", "Her mangler noget fra\nen tegneserie");
            Arcade(root, new Vector3(6.2f, 0f, 0.65f), 90f);
            Planets(root, studio);

            // Elevernes ting foerst, saa eksemplerne aldrig tager en elevs plads
            int kept = 0;
            foreach (var t in Students(scene).GetComponentsInChildren<TroldeTing>(true))
            {
                TroldePlads p;
                if (t.plads == null || !places.TryGetValue(t.plads, out p) || p.zone.StartingItem != null)
                {
                    log.AppendLine("  ADVARSEL: ingen plads til " + t.name);
                    continue;
                }
                Link(t, p);
                kept++;
            }
            log.AppendLine("  elevting bevaret: " + kept);
            Examples(Child(root, "Eksempler", Vector3.zero), places);
            Treasures(root, studio, places);

            Portal(root, new Vector3(0f, 0f, -5.3f));
            EditorUtility.SetDirty(studio);
        }

        internal static void Examples(Transform holder, Dictionary<string, TroldePlads> places)
        {
            Action<string, string, float, float, string, string, string> put = (place, path, size, yaw, title, maker, line) =>
            {
                TroldePlads p;
                if (!places.TryGetValue(place, out p) || p.zone.StartingItem != null) return;
                Thing(holder, path, p, size, yaw, title, maker, line);
            };
            // Plads 1-4 er nederst, 5-8 oeverst. Der er bedst plads i hoejden oeverst.
            put("Fantasy 5", Mine + "Eriks oekse.fbx", 0.95f, 0f, "Eriks \u00f8kse", "Erik", "En \u00f8kse! Endelig noget, man kan \u00e5bne en d\u00e5se makrel med.");
            put("Fantasy 6", Mine + "Hammer Hedeslag.fbx", 0.8f, 0f, "Hammeren", "Hede", "Hammeren slog mig. Bogstaveligt talt. Seks ud af seks buler!");
            put("Fantasy 8", Mine + "Flail.fbx", 0.8f, 0f, "Pigkuglen", "Lasse", "");
            put("Film og monstre 2", Mine + "Dragekranie.fbx", 0.6f, 0f, "Dragekraniet", "Hede", "\u00c5h nej. Det er jo min onkel!");
            put("Film og monstre 7", Mine + "Enoejet mand.fbx", 0.75f, 0f, "Den en\u00f8jede", "Hede", "Han s\u00e5 filmen med \u00e9t \u00f8je, og det var nok.");
            put("Spil 2", Mine + "Kage.fbx", 0.5f, 0f, "Kagen", "Hede", "De sagde, at kagen var en l\u00f8gn. Men den st\u00e5r jo lige her!");
            put("Rummet 2", Mine + "X-wing.fbx", 0.6f, 0f, "X-wing", "Elmedahl", "");
            put("Rummet 4", Mine + "TIE Fighter.fbx", 0.55f, 0f, "TIE Fighter", "Hede", "");
            put("Rummet 7", Mine + "Rumskib roed.fbx", 0.6f, 0f, "Det r\u00f8de rumskib", "Hede", "Jeg er rejst med det. Der er ikke toilet.");
        }

        internal static void Room(Transform root)
        {
            var floor = Mat("Gulv", new Color(0.22f, 0.2f, 0.27f), 0.55f, 0f);
            var wall = Mat("Vaeg", new Color(0.27f, 0.21f, 0.37f), 0.1f, 0f);
            var dark = Mat("Loft", new Color(0.05f, 0.05f, 0.07f), 0.05f, 0f);
            var stage = Mat("Scenegulv", new Color(0.33f, 0.19f, 0.11f), 0.5f, 0f);
            var edge = Mat("Scenekant", new Color(0.55f, 0.2f, 1f), 0.4f, 1.8f);
            var room = Child(root, "Rum", Vector3.zero);

            // Fire stykker gulv: hvert objekt kan kun lyses op af otte lamper
            for (int i = 0; i < 4; i++)
                Box("Gulv", room, new Vector3(i % 2 == 0 ? -3.6f : 3.6f, -0.1f, i < 2 ? -3.1f : 3.1f), new Vector3(7.2f, 0.2f, 6.2f), floor);
            Box("Loft", room, new Vector3(0f, Top + 0.1f, 0f), new Vector3(14.4f, 0.2f, 12.4f), dark);
            Box("Vaeg venstre", room, new Vector3(-7.1f, Top * 0.5f, 0f), new Vector3(0.2f, Top, 12.4f), wall);
            Box("Vaeg hoejre", room, new Vector3(7.1f, Top * 0.5f, 0f), new Vector3(0.2f, Top, 12.4f), wall);
            Box("Vaeg bag scenen", room, new Vector3(0f, Top * 0.5f, 6.1f), new Vector3(14.4f, Top, 0.2f), wall);
            Box("Vaeg bag spilleren", room, new Vector3(0f, Top * 0.5f, -6.1f), new Vector3(14.4f, Top, 0.2f), wall);

            Box("Scene", room, new Vector3(0f, Stage * 0.5f, 3.4f), new Vector3(11.4f, Stage, 5f), stage);
            NoShadow(Deco("Lysende kant", room, new Vector3(0f, Stage * 0.5f, 0.885f), new Vector3(11.4f, 0.04f, 0.03f), edge));

            var curtain = new GameObject("Gardin");
            curtain.transform.SetParent(room, false);
            curtain.transform.localPosition = new Vector3(0f, 0.05f, 5.85f);
            curtain.AddComponent<MeshFilter>().sharedMesh = Curtain(14f, Top - 0.1f);
            curtain.AddComponent<MeshRenderer>().sharedMaterial = Mat("Gardin", new Color(0.5f, 0.05f, 0.15f), 0.25f, 0f);
        }

        internal static void Screen(Transform root, TroldeStudie studio)
        {
            var black = Mat("Sort plast", new Color(0.03f, 0.03f, 0.035f), 0.5f, 0f);
            var t = Child(root, "Storskaerm", new Vector3(1.3f, 2.7f, 5.6f));
            Deco("Ramme", t, new Vector3(0f, 0f, 0.05f), new Vector3(4.62f, 2.68f, 0.08f), black);
            var quad = Shape(PrimitiveType.Quad, "Billede", t, new Vector3(0f, 0f, -0.01f), new Vector3(4.44f, 2.5f, 1f), ScreenMat(), false);
            NoShadow(quad);
            studio.skaerm = quad.GetComponent<Renderer>();
            studio.skaermTekst = Text(t, "Tekst paa skaermen", new Vector3(0f, 0f, -0.03f), 0f, 5f, new Vector2(4.2f, 1.6f), "TROLDESTUDIET");
            studio.titelTekst = Text(t, "Titel", new Vector3(0f, 1.66f, -0.03f), 0f, 2.4f, new Vector2(4.4f, 0.6f), "");
            studio.standardFilm = AssetDatabase.LoadAssetAtPath<VideoClip>(Film);
            if (studio.standardFilm == null) log.AppendLine("  MANGLER " + Film + " - der vises et testbillede i stedet");

            studio.lampeTaendt = Mat("Lampe taendt", new Color(1f, 0.08f, 0.05f), 0.5f, 3f);
            studio.lampeSlukket = Mat("Lampe slukket", new Color(0.16f, 0.03f, 0.03f), 0.5f, 0f);
            var air = Child(root, "ON AIR", new Vector3(-2.2f, 3.9f, 5.5f));
            Deco("Kasse", air, new Vector3(0f, 0f, 0.06f), new Vector3(1.5f, 0.56f, 0.12f), black);
            var lamp = Deco("Lampe", air, new Vector3(0f, 0f, -0.01f), new Vector3(1.38f, 0.44f, 0.04f), studio.lampeSlukket);
            NoShadow(lamp);
            studio.lamper.Add(lamp.GetComponent<Renderer>());
            studio.onAirTekst = Text(air, "Tekst", new Vector3(0f, 0f, -0.05f), 0f, 3f, new Vector2(1.4f, 0.5f), "ON AIR");
        }

        internal static void HostDesk(Transform root, TroldeStudie studio)
        {
            var wood = Mat("Bordplade", new Color(0.42f, 0.25f, 0.13f), 0.6f, 0f);
            var front = Mat("Bordfront", new Color(0.14f, 0.07f, 0.24f), 0.4f, 0f);
            var glow = Mat("Plads tom", new Color(0.55f, 0.35f, 1f), 0.4f, 1.2f);
            var full = Mat("Plads optaget", new Color(0.25f, 0.22f, 0.3f), 0.4f, 0f);

            var desk = Child(root, "Anmelderbord", new Vector3(-1.2f, Stage, 2.5f));
            Box("Plade", desk, new Vector3(0f, 0.93f, 0f), new Vector3(2.5f, 0.07f, 0.9f), wood);
            Box("Front", desk, new Vector3(0f, 0.45f, -0.3f), new Vector3(2.3f, 0.9f, 0.08f), front);
            Box("Side", desk, new Vector3(-1.11f, 0.45f, 0.05f), new Vector3(0.08f, 0.9f, 0.7f), front);
            Box("Side", desk, new Vector3(1.11f, 0.45f, 0.05f), new Vector3(0.08f, 0.9f, 0.7f), front);
            Text(desk, "Logo", new Vector3(0f, 0.5f, -0.36f), 0f, 2.6f, new Vector2(2.2f, 0.6f), "TROLDESTUDIET");

            var disc = Shape(PrimitiveType.Cylinder, "Anmelderplads", desk, new Vector3(0f, 0.98f, -0.05f), new Vector3(0.6f, 0.012f, 0.6f), glow, false);
            NoShadow(disc);
            studio.anmelderbord = Zone(desk, "Stil tingen her", new Vector3(0f, 0.995f, -0.05f), 0.8f);
            var place = studio.anmelderbord.gameObject.AddComponent<TroldePlads>();
            place.zone = studio.anmelderbord;
            place.plade = disc.GetComponent<Renderer>();
            place.tom = glow;
            place.optaget = full;

            // Vaerten
            var host = Put(root, "Vaerten", Mine + "Stentrold groen.fbx", new Vector3(-1.2f, Stage + 0.3f, 3.4f), 180f, 1.8f, 0f);
            Box("Skammel", root, new Vector3(-1.2f, Stage + 0.15f, 3.4f), new Vector3(1f, 0.3f, 0.75f), wood);
            if (host != null)
            {
                var body = host.gameObject.AddComponent<CapsuleCollider>();
                body.center = Vector3.up * 0.9f;
                body.height = 1.8f;
                body.radius = 0.3f;
            }
            var bubble = Child(root, "Taleboble", new Vector3(-2.35f, 2.72f, 3.3f));
            var white = Mat("Taleboble", new Color(0.95f, 0.94f, 0.9f), 0.1f, 0.35f);
            NoShadow(Deco("Flade", bubble, Vector3.zero, new Vector3(1.6f, 0.82f, 0.03f), white));
            var tail = Deco("Spids", bubble, new Vector3(0.62f, -0.4f, 0f), new Vector3(0.22f, 0.22f, 0.028f), white);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            NoShadow(tail);
            studio.taleboble = Text(bubble, "Tekst", new Vector3(0f, 0f, -0.03f), 0f, 1.5f, new Vector2(1.5f, 0.74f), studio.velkomst);
            studio.taleboble.color = new Color(0.1f, 0.06f, 0.15f);

            // Prisen
            var stand = Child(root, "Aarets Guldtrold", new Vector3(-3.7f, Stage, 1.9f));
            Box("Sokkel", stand, new Vector3(0f, 0.5f, 0f), new Vector3(0.42f, 1f, 0.42f), front);
            Put(stand, "Guldtrold", Mine + "Stentrold guld.fbx", new Vector3(0f, 1f, 0f), 180f, 0.5f, 0f);
            Text(stand, "Skilt", new Vector3(0f, 0.72f, -0.22f), 0f, 0.9f, new Vector2(0.4f, 0.4f), "\u00c5rets\nGuldtrold\n<size=70%>Hvem vinder?</size>");
        }

        internal static void Guests(Transform root)
        {
            var corner = Child(root, "Gaestesofa", new Vector3(0f, Stage, 0f));
            Solid(Put(corner, "Sofa", Mine + "Sofa.fbx", new Vector3(3.3f, 0f, 3.3f), -50f, 0.79f, 0f));
            var table = Mat("Bordplade", new Color(0.42f, 0.25f, 0.13f), 0.6f, 0f);
            Box("Sofabord", corner, new Vector3(1.75f, 0.36f, 2.3f), new Vector3(0.95f, 0.05f, 0.55f), table);
            Box("Ben", corner, new Vector3(1.75f, 0.17f, 2.3f), new Vector3(0.3f, 0.34f, 0.3f), table);
            var cards = Put(corner, "Spillekort", Mine + "Spillekort.fbx", new Vector3(1.75f, 0.387f, 2.3f), 0f, 0f, 0.8f);
            if (cards != null) log.AppendLine("  gribbare kort: " + Cards(cards));
            // Lampens nulpunkt er foroven. Put stiller bunden, saa regn nedefra
            float length = 1.9f;
            Put(root, "Panton lampe", Mine + "Panton lampe.fbx", new Vector3(3.3f, Top - length, 2.6f), 0f, length, 0f);
        }

        /// Hvert kort faar sin egen vaert med skala 1, collider, Rigidbody og Grabbable.
        internal static int Cards(Transform deck)
        {
            var suits = new[] { "Hjerter", "Roder", "Kl\u00f8r", "Spar", "Joker" };
            var nice = new[] { "Hjerter", "Ruder", "Kl\u00f8r", "Spar", "Joker" };
            var values = new[] { "es", "2", "3", "4", "5", "6", "7", "8", "9", "10", "kn\u00e6gt", "dame", "konge" };
            int layer = LayerMask.NameToLayer("Grabbable"), done = 0;

            var cards = new List<MeshFilter>();
            foreach (var mf in deck.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.transform.parent.GetComponent<Grabbable>() != null) continue;
                cards.Add(mf);
            }
            foreach (var mf in cards)
            {
                // Dele af en prefab-instans kan ikke flyttes, foer den er pakket ud
                if (PrefabUtility.IsPartOfPrefabInstance(mf.gameObject))
                    PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(mf.gameObject),
                                                       PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                string title = mf.name;
                var part = mf.name.Split('.');
                int suit = Array.IndexOf(suits, part[0]), number;
                if (suit == 4) title = nice[4];
                else if (suit >= 0 && part.Length > 1 && int.TryParse(part[1], out number) && number >= 14 && number <= 26)
                    title = nice[suit] + " " + values[number - 14];

                var b = TorusRunBuilder.Measure(mf.gameObject);
                var host = Child(deck, title, Vector3.zero);
                host.position = new Vector3(b.center.x, b.min.y, b.center.z);
                host.rotation = Quaternion.identity;
                if (layer >= 0) host.gameObject.layer = layer;
                mf.transform.SetParent(host, true);

                // Et kort er kun 1 mm tykt. Kassen er tykkere, ellers falder det gennem bordet
                var box = host.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(b.size.x, 0.008f, b.size.z);
                box.center = new Vector3(0f, 0.004f, 0f);
                var body = host.gameObject.AddComponent<Rigidbody>();
                body.mass = 0.1f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                host.gameObject.AddComponent<Grabbable>();
                host.gameObject.AddComponent<GalleriGenstand>().HentHjemUnderY = -3f;
                host.gameObject.AddComponent<TroldeTing>().titel = title;
                Shadowless(host);
                done++;
            }
            return done;
        }

        // ---------------------------------------------------------------
        // Skattene: de gamle elevers modeller, fundet i Assets/Models 1. jan 2027.

        const string Loot = "Assets/Models/";
        const string LootRoot = "Skatte fra de gamle elever";

        /// Laegger skattene ind i det studie, der allerede staar. Bygger ikke om.
        [MenuItem(Menu + "Saet skattene ind", false, 343)]
        public static void TreasuresNow()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            log = new StringBuilder("TroldeStudiet - skatte  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            string answer = "Skattene er sat ind, og scenen er gemt.";
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                TroldeStudie studio = null;
                foreach (var go in scene.GetRootGameObjects())
                {
                    var found = go.GetComponentInChildren<TroldeStudie>(true);
                    if (found != null) studio = found;
                }
                if (studio == null) answer = "Fandt ikke studiet i scenen.";
                else if (studio.transform.Find(LootRoot) != null)
                    answer = "Skattene staar der allerede. Slet \"" + LootRoot + "\" i hierarkiet, hvis de skal saettes ind forfra.";
                else
                {
                    var places = new Dictionary<string, TroldePlads>();
                    foreach (var p in studio.GetComponentsInChildren<TroldePlads>(true)) places[p.name] = p;
                    Treasures(studio.transform, studio, places);
                    EditorUtility.SetDirty(studio);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                }
            }
            catch (Exception e)
            {
                answer = "Noget gik galt. Scenen er ikke gemt. Se .ai/troldestudiet.txt";
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            log.AppendLine(answer);
            File.WriteAllText(HKI.AiBridge.AiBridge.PathFor("troldestudiet.txt"), log.ToString());
            EditorUtility.DisplayDialog("TroldeStudiet", answer, "OK");
        }

        internal static void Treasures(Transform root, TroldeStudie studio, Dictionary<string, TroldePlads> places)
        {
            var old = root.Find("Troldespejlet");
            if (old != null) old.gameObject.SetActive(false);
            var t = Child(root, LootRoot, Vector3.zero);

            Mirror(t, studio);

            var throne = Put(t, "Tronen (Inuk)", Loot + "inuk tronstol.fbx", new Vector3(-1.2f, Stage, 4.4f), 180f, 2.5f, 0f);
            Paint(throne, Mat("Jern", new Color(0.3f, 0.3f, 0.34f), 0.55f, 0f));
            Solid(throne);

            // Kronen foelger guldtrolden, hvis soklen er flyttet
            var prize = root.Find("Aarets Guldtrold");
            Put(prize != null ? prize : t, "Krone", Mine + "Skatte/Krone let.fbx",
                prize != null ? new Vector3(0f, 1.462f, 0f) : new Vector3(-3.7f, Stage + 1.462f, 1.9f), 0f, 0f, 0.135f);

            Solid(Put(t, "Bogreol", Mine + "Skatte/Bogreol.fbx", new Vector3(-6.55f, 0f, -4.35f), 90f, 2.2f, 0f));
            foreach (Transform p in root)
                if (p.name == "Plakat" && (p.localPosition - new Vector3(-6.96f, 2.1f, -4.3f)).magnitude < 0.1f)
                    p.localPosition = new Vector3(-6.96f, 3.1f, -4.35f);

            var dragon = Put(t, "Dragen (OliverB)", Mine + "Skatte/Drage let.fbx", new Vector3(-0.2f, 3.3f, 2.1f), 180f, 0f, 3.5f);
            var skin = AssetDatabase.LoadAssetAtPath<Material>(Loot + "OliverB/Oli B Dragon/OB drage Mat.mat");
            if (skin != null) Paint(dragon, skin);
            else log.AppendLine("  ADVARSEL: fandt ikke dragens materiale");

            Action<string, string, float, float, string, string, string> put = (place, path, size, yaw, title, maker, line) =>
            {
                TroldePlads p;
                if (!places.TryGetValue(place, out p) || p.zone == null || p.zone.StartingItem != null)
                {
                    log.AppendLine("  " + title + ": pladsen " + place + " er optaget");
                    return;
                }
                Thing(t, path, p, size, yaw, title, maker, line);
            };
            put("Fantasy 2", Loot + "Joseph kiste.fbx", 0.6f, 0f, "Skattekisten", "Joseph", "Den er tom. Jeg har kigget. To gange.");
            put("Fantasy 3", Loot + "Joseph-modeller/Joseph Knight model.fbx", 0.68f, 90f, "Ridderen", "Joseph", "En ridder! Hurtigt, gem mig!");
            put("Fantasy 4", Loot + "Joseph-modeller/enclosed conical smart helmet.fbx", 0.42f, 0f, "Hjelmen", "Joseph", "Passer ikke til mine \u00f8rer. Men flot er den!");
            put("Fantasy 7", Loot + "Sv\u00e6rd Camilla.M.fbx", 0.9f, 0f, "Sv\u00e6rdene", "Camilla", "To sv\u00e6rd! S\u00e5 har man et til hver h\u00e5nd. Genialt.");
            put("Film og monstre 4", Loot + "Halloween!.fbx", 0.6f, 0f, "Halloween", "Oliver Noha", "Hyggeligt! Det ligner min stue.");
            put("Film og monstre 5", Loot + "Magnus the Low poly Dino2.fbx", 0.7f, 0f, "Dinoen", "Magnus", "Vi gik i klasse sammen. Han kom altid for sent.");
            put("Film og monstre 8", Mine + "Skatte/Naesemand let.fbx", 0.7f, 0f, "N\u00e6semanden", "Jonas", "ENDELIG en, der ser normal ud!");
            put("Spil 4", Hede + "LilleTr\u00e6spil/Spil i tr\u00e6.fbx", 0.5f, 0f, "Spil i tr\u00e6", "Hede", "Et spil uden str\u00f8m. Det m\u00e5 v\u00e6re trolddom.");
            put("Spil 5", Loot + "Patrik/Snurretop-patrik 1.fbx", 0.5f, 0f, "Snurretoppen", "Patrik", "Jeg blev s\u00e5 rundtosset, at jeg gav den syv ud af seks.");
            put("Spil 7", Loot + "Rasmus/foxRasmus.fbx", 0.75f, 0f, "R\u00e6ven", "Rasmus", "Den smiler. Hvad har den nu lavet?");
            put("Rummet 5", Loot + "Low Poly MechAlexander .fbx", 0.75f, 0f, "Mech", "Alexander", "S\u00e5dan en skulle jeg have haft til at b\u00e6re min bro.");
        }

        /// Patriks runde ramme er troldespejlet. Man gaar igennem det til TroldeHulen.
        internal static void Mirror(Transform parent, TroldeStudie studio)
        {
            studio.spejl = Frame(parent, "Troldespejlet (Patrik)", new Vector3(-4.65f, Stage, 4.75f), 0f, "TroldeHulen", MirrorText);
            studio.spejlPlads = ArriveAt(studio.transform, studio.spejl.transform.parent);
        }

        const string MirrorText = "Noget r\u00f8rer sig\nderinde ...\n\n<size=70%>G\u00e5 ind,\nhvis du t\u00f8r</size>";

        /// Et spejl man kan gaa igennem. Linsen sidder 1,635 m oppe, naar modellen er 3 m hoej. Forsiden er -Z.
        internal static Renderer Frame(Transform parent, string name, Vector3 at, float yaw, string target, string text)
        {
            var t = Child(parent, name, at);
            var frame = Put(t, "Ramme", Loot + "Patrik/teleport stone cirkel2.fbx", Vector3.zero, -90f, 3f, 0f);
            if (frame != null)
                foreach (var mf in frame.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            var glass = Mat("Spejlglas", new Color(0.35f, 0.3f, 0.6f), 0.95f, 0.5f);
            glass.SetFloat("_Metallic", 0.9f);
            var lens = Shape(PrimitiveType.Sphere, "Glas", t, new Vector3(0f, 1.635f, 0.365f), new Vector3(2.62f, 2.62f, 0.1f), glass, false);
            NoShadow(lens);
            Text(t, "Gaade", new Vector3(0f, 1.75f, 0.29f), 0f, 1.5f, new Vector2(1.5f, 1.2f), "");
            OpenMirror(t, target, text);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return lens.GetComponent<Renderer>();
        }

        /// Goer et spejl til en vej ud af scenen.
        internal static void OpenMirror(Transform mirror, string target, string text)
        {
            var old = mirror.Find("Portal");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var gate = Child(mirror, "Portal", new Vector3(0f, 1.3f, -0.1f));
            var box = gate.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.9f, 2.5f, 1f);
            gate.gameObject.AddComponent<TroldeSpejl>().til = target;
            var sign = mirror.Find("Gaade");
            var words = sign != null ? sign.GetComponentInChildren<TMP_Text>(true) : null;
            if (words != null) { words.text = text; EditorUtility.SetDirty(words); }
        }

        /// Der hvor man staar, naar man kommer tilbage ud af spejlet.
        static Transform ArriveAt(Transform studio, Transform mirror)
        {
            var old = studio.Find("Spillerplads ved spejlet");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var t = Child(studio, "Spillerplads ved spejlet", Vector3.zero);
            t.position = mirror.position - mirror.rotation * Vector3.forward * 1.9f;
            t.rotation = mirror.rotation * Quaternion.Euler(0f, 180f, 0f);
            return t;
        }

        /// Aabner spejlet i den scene, der allerede staar. Kaldes af TroldeHuleBuilder.
        internal static bool OpenMirrorInStudio()
        {
            if (!File.Exists(ScenePath)) return false;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
            {
                var studio = go.GetComponentInChildren<TroldeStudie>(true);
                if (studio == null) continue;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Troldespejlet (Patrik)") continue;
                    OpenMirror(t, "TroldeHulen", MirrorText);
                    studio.spejlPlads = ArriveAt(studio.transform, t);
                    EditorUtility.SetDirty(studio);
                    EditorSceneManager.MarkSceneDirty(scene);
                    return EditorSceneManager.SaveScene(scene, ScenePath);
                }
            }
            return false;
        }

        internal static void Paint(Transform t, Material mat)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        internal static void Technique(Transform root, TroldeStudie studio)
        {
            var black = Mat("Sort plast", new Color(0.03f, 0.03f, 0.035f), 0.5f, 0f);
            var steel = Mat("Staal", new Color(0.35f, 0.36f, 0.4f), 0.55f, 0f);
            var lens = Mat("Linse", new Color(0.05f, 0.12f, 0.3f), 0.95f, 0.2f);
            TvCamera(root, studio, new Vector3(-3f, 0f, -0.3f), new Vector3(-1.2f, 0f, 3f), black, steel, lens);
            TvCamera(root, studio, new Vector3(1.9f, 0f, -0.5f), new Vector3(-0.4f, 0f, 3f), black, steel, lens);

            var control = Child(root, "Kontrolrum", Vector3.zero);
            Solid(Put(control, "Computerpult", Hede + "Computer pult/CumputerPult4.fbx", new Vector3(4.7f, 0f, -4.3f), 180f, 0f, 2.3f));
            Put(control, "Skaerm", Mine + "Fladskaerm.fbx", new Vector3(6.88f, 1.4f, -4.5f), 0f, 1.05f, 0f);
            Text(control, "Skilt", new Vector3(6.98f, 2.75f, -4.5f), 90f, 2f, new Vector2(2.4f, 0.6f), "KONTROLRUM");

            Solid(Put(control, "Reol til rekvisitter", Mine + "Hay reol.fbx", new Vector3(2.4f, 0f, -5.6f), 0f, 1.97f, 0f));
            Text(control, "Skilt", new Vector3(2.4f, 2.3f, -5.97f), 180f, 1.6f, new Vector2(2.2f, 0.5f), "REKVISITTER");
            Solid(Put(root, "Vaabenstativ", Mine + "Vaabenstativ.fbx", new Vector3(-2.05f, 0f, -5.6f), 90f, 1.26f, 0f));
        }

        internal static void TvCamera(Transform root, TroldeStudie studio, Vector3 at, Vector3 look, Material black, Material steel, Material lens)
        {
            var t = Child(root, "Tv-kamera", at);
            t.localRotation = Quaternion.LookRotation(new Vector3(look.x - at.x, 0f, look.z - at.z));
            var hit = t.gameObject.AddComponent<CapsuleCollider>();
            hit.center = Vector3.up * 0.8f;
            hit.height = 1.6f;
            hit.radius = 0.28f;
            Shape(PrimitiveType.Cylinder, "Soejle", t, new Vector3(0f, 0.7f, 0f), new Vector3(0.09f, 0.6f, 0.09f), steel, false);
            for (int i = 0; i < 3; i++)
            {
                var leg = Child(t, "Ben", Vector3.zero);
                leg.localRotation = Quaternion.Euler(0f, 60f + i * 120f, 0f);
                Deco("Arm", leg, new Vector3(0f, 0.1f, 0.2f), new Vector3(0.05f, 0.05f, 0.42f), steel);
                Shape(PrimitiveType.Sphere, "Hjul", leg, new Vector3(0f, 0.06f, 0.4f), Vector3.one * 0.12f, black, false);
            }
            Deco("Hus", t, new Vector3(0f, 1.45f, -0.05f), new Vector3(0.26f, 0.3f, 0.6f), black);
            Deco("Soeger", t, new Vector3(0f, 1.66f, -0.25f), new Vector3(0.2f, 0.14f, 0.16f), black);
            var tube = Shape(PrimitiveType.Cylinder, "Objektiv", t, new Vector3(0f, 1.45f, 0.35f), new Vector3(0.2f, 0.12f, 0.2f), steel, false);
            tube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var eye = Shape(PrimitiveType.Cylinder, "Linse", t, new Vector3(0f, 1.45f, 0.475f), new Vector3(0.16f, 0.006f, 0.16f), lens, false);
            eye.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var lamp = Shape(PrimitiveType.Sphere, "Optagelampe", t, new Vector3(0f, 1.64f, 0.18f), Vector3.one * 0.07f, studio.lampeSlukket, false);
            NoShadow(lamp);
            studio.lamper.Add(lamp.GetComponent<Renderer>());
        }

        internal static void Lights(Transform root)
        {
            var rig = Child(root, "Lysrig", Vector3.zero);
            var steel = Mat("Staal", new Color(0.35f, 0.36f, 0.4f), 0.55f, 0f);
            var black = Mat("Sort plast", new Color(0.03f, 0.03f, 0.035f), 0.5f, 0f);
            foreach (float z in new[] { 0.3f, 4.4f })
                foreach (float y in new[] { 4.3f, 4.5f })
                    Deco("Roer", rig, new Vector3(0f, y, z), new Vector3(12f, 0.05f, 0.05f), steel);

            Spot(rig, black, new Vector3(-3.6f, 4.2f, 0.3f), new Vector3(-1.2f, 1f, 3.2f), new Color(1f, 0.9f, 0.75f), 110f, 55f, true);
            Spot(rig, black, new Vector3(1.2f, 4.2f, 0.3f), new Vector3(-1.2f, 1.6f, 3.4f), new Color(0.85f, 0.9f, 1f), 90f, 45f, false);
            Spot(rig, black, new Vector3(4.2f, 4.2f, 0.3f), new Vector3(3f, 0.5f, 3.2f), new Color(1f, 0.82f, 0.6f), 70f, 60f, false);
            // Kun lamper at se paa
            Fixture(rig, black, new Vector3(-1.2f, 4.2f, 0.3f), new Vector3(0f, 0f, 3f));
            Fixture(rig, black, new Vector3(-4.5f, 4.2f, 4.4f), new Vector3(-3f, 0f, 2f));
            Fixture(rig, black, new Vector3(4.5f, 4.2f, 4.4f), new Vector3(3f, 0f, 2f));

            var fill = Child(rig, "Lys ved indgangen", new Vector3(0.5f, 3.6f, -3.6f)).gameObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = new Color(0.8f, 0.78f, 1f);
            fill.intensity = 14f;
            fill.range = 8f;
            fill.shadows = LightShadows.None;
        }

        internal static void Spot(Transform rig, Material mat, Vector3 at, Vector3 to, Color color, float power, float angle, bool shadows)
        {
            var light = Fixture(rig, mat, at, to).gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = power;
            light.range = 11f;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.55f;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        internal static Transform Fixture(Transform rig, Material mat, Vector3 at, Vector3 to)
        {
            var t = Child(rig, "Projektoer", at);
            t.localRotation = Quaternion.LookRotation(to - at);
            var tube = Shape(PrimitiveType.Cylinder, "Hus", t, new Vector3(0f, 0f, -0.2f), new Vector3(0.24f, 0.17f, 0.24f), mat, false);
            tube.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            NoShadow(tube);
            return t;
        }

        // Et hjoerne: farvet bagvaeg, skilt, lys og to hylder. Lokalt vender +Z ind i vaeggen.
        internal static void Corner(Transform root, Dictionary<string, TroldePlads> places, string name, Vector3 at, float yaw, Color color,
                           string lower, string upper)
        {
            var t = Child(root, "Hjoerne: " + name, at);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var back = Mat("Bagvaeg " + name, color * 0.45f, 0.2f, 0f);
            var board = Mat("Hylde", new Color(0.09f, 0.08f, 0.11f), 0.4f, 0f);
            var glow = Mat("Hjoerneskilt " + name, color * 0.7f, 0.2f, 0.3f);
            var empty = Mat("Plads tom", new Color(0.55f, 0.35f, 1f), 0.4f, 1.2f);
            var full = Mat("Plads optaget", new Color(0.25f, 0.22f, 0.3f), 0.4f, 0f);

            Box("Bagvaeg", t, new Vector3(0f, 1.35f, 0.03f), new Vector3(3.3f, 2.7f, 0.06f), back);
            Box("Side", t, new Vector3(-1.64f, 1f, -0.25f), new Vector3(0.05f, 2f, 0.5f), board);
            Box("Side", t, new Vector3(1.64f, 1f, -0.25f), new Vector3(0.05f, 2f, 0.5f), board);
            Box("Sokkel", t, new Vector3(0f, 0.3f, -0.25f), new Vector3(3.24f, 0.6f, 0.5f), board);
            Box("Hylde", t, new Vector3(0f, 1.36f, -0.25f), new Vector3(3.24f, 0.05f, 0.5f), board);
            NoShadow(Deco("Skilt", t, new Vector3(0f, 2.95f, -0.05f), new Vector3(3.3f, 0.5f, 0.1f), glow));
            Text(t, "Skiltetekst", new Vector3(0f, 2.95f, -0.12f), 0f, 3.2f, new Vector2(3.2f, 0.45f), name.ToUpperInvariant());

            var lamp = Child(t, "Lys", new Vector3(0f, 2.9f, -1.5f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = Color.Lerp(Color.white, color, 0.25f);
            lamp.intensity = 9f;
            lamp.range = 5f;
            lamp.shadows = LightShadows.None;

            for (int i = 0; i < Columns * 2; i++)
            {
                bool high = i >= Columns;
                float x = (i % Columns - (Columns - 1) * 0.5f) * 0.8f;
                float y = high ? 1.385f : 0.6f;
                var disc = Shape(PrimitiveType.Cylinder, "Plade", t, new Vector3(x, y + 0.008f, -0.25f), new Vector3(0.36f, 0.008f, 0.36f), empty, false);
                NoShadow(disc);
                var zone = Zone(t, name + " " + (i + 1), new Vector3(x, y + 0.018f, -0.25f), 0.5f);
                var place = zone.gameObject.AddComponent<TroldePlads>();
                place.zone = zone;
                place.plade = disc.GetComponent<Renderer>();
                place.tom = empty;
                place.optaget = full;
                place.opgave = (i % 2 == 0) == high ? upper : lower;
                place.skilt = Text(t, "Skilt", new Vector3(x, high ? 1.27f : 0.49f, -0.515f), 0f, 0.75f, new Vector2(0.76f, 0.2f), place.opgave);
                places[zone.name] = place;
            }
        }

        internal static void Posters(Transform root)
        {
            Poster(root, new Vector3(-6.96f, 2.1f, 0.65f), -90f, new Color(0.5f, 0.07f, 0.06f), "T\u00c5GEN FRA\nK\u00c6LDER 3", "Den kom for at blive");
            Poster(root, new Vector3(6.96f, 3.3f, 0.65f), 90f, new Color(0.05f, 0.2f, 0.45f), "PLANETEN\nDER NYSTE", "I biografen til sommer");
            Poster(root, new Vector3(-6.96f, 2.1f, -4.3f), -90f, new Color(0.6f, 0.42f, 0.02f), "KAPTAJN\nKVANT", "Nr. 7: Begge steder p\u00e5 \u00e9n gang");
            Poster(root, new Vector3(6.3f, 2.2f, -5.96f), 180f, new Color(0.25f, 0.06f, 0.4f), "RIDDEREN\nUDEN HEST", "Et eventyr til fods");
        }

        internal static void Poster(Transform root, Vector3 at, float yaw, Color color, string title, string line)
        {
            var t = Child(root, "Plakat", at);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Deco("Ramme", t, new Vector3(0f, 0f, 0.02f), new Vector3(0.88f, 1.26f, 0.03f), Mat("Sort plast", new Color(0.03f, 0.03f, 0.035f), 0.5f, 0f));
            Deco("Papir", t, Vector3.zero, new Vector3(0.8f, 1.18f, 0.02f), Mat("Plakat " + title.Replace("\n", " "), color, 0.3f, 0.15f));
            Text(t, "Titel", new Vector3(0f, 0.15f, -0.02f), 0f, 1.5f, new Vector2(0.76f, 0.6f), title);
            Text(t, "Linje", new Vector3(0f, -0.42f, -0.02f), 0f, 0.7f, new Vector2(0.72f, 0.24f), line);
        }

        internal static void Arcade(Transform root, Vector3 at, float yaw)
        {
            var t = Child(root, "Arkadeautomat", at);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var body = Mat("Automat", new Color(0.12f, 0.05f, 0.3f), 0.4f, 0f);
            var glass = Mat("Automatskaerm", new Color(0.02f, 0.12f, 0.06f), 0.8f, 0.8f);
            var top = Mat("Automattop", new Color(1f, 0.45f, 0.05f), 0.4f, 1.4f);
            Box("Krop", t, new Vector3(0f, 0.5f, 0f), new Vector3(0.72f, 1f, 0.7f), body);
            Box("Ryg", t, new Vector3(0f, 1.4f, 0.2f), new Vector3(0.72f, 0.8f, 0.3f), body);
            Box("Tag", t, new Vector3(0f, 1.9f, 0.05f), new Vector3(0.72f, 0.2f, 0.6f), body);
            NoShadow(Deco("Skilt", t, new Vector3(0f, 1.9f, -0.26f), new Vector3(0.68f, 0.17f, 0.02f), top));
            Text(t, "Navn", new Vector3(0f, 1.9f, -0.28f), 0f, 1.2f, new Vector2(0.66f, 0.17f), "TROLD-MAN");
            NoShadow(Deco("Skaerm", t, new Vector3(0f, 1.4f, 0.04f), new Vector3(0.6f, 0.55f, 0.02f), glass));
            var hint = Text(t, "Tekst", new Vector3(0f, 1.4f, 0.02f), 0f, 0.9f, new Vector2(0.56f, 0.5f), "INDS\u00c6T\nEGET SPIL");
            hint.color = new Color(0.4f, 1f, 0.5f);
            Shape(PrimitiveType.Cylinder, "Pind", t, new Vector3(-0.18f, 1.06f, -0.15f), new Vector3(0.025f, 0.06f, 0.025f), glass, false);
            Shape(PrimitiveType.Sphere, "Kugle", t, new Vector3(-0.18f, 1.13f, -0.15f), Vector3.one * 0.07f, top, false);
            for (int i = 0; i < 3; i++)
                Shape(PrimitiveType.Cylinder, "Knap", t, new Vector3(0.05f + i * 0.1f, 1.01f, -0.15f), new Vector3(0.06f, 0.012f, 0.06f), top, false);
        }

        internal static void Planets(Transform root, TroldeStudie studio)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Hede + "Planets Small/LP Planet final-2018To2024Edit.fbx");
            if (asset == null) { log.AppendLine("  sprunget over planeterne: findes ikke her"); return; }
            var spots = new[] { new Vector3(5.6f, 3.9f, 1.8f), new Vector3(5.1f, 4.05f, 2.9f), new Vector3(5.7f, 3.75f, 4.1f) };
            var sizes = new[] { 0.5f, 0.35f, 0.65f };
            int n = 0;
            foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                if (n >= spots.Length) break;
                if (mf.sharedMesh == null) continue;
                var holder = Child(root, "Planet", spots[n]);
                var copy = Object.Instantiate(mf.gameObject, holder);
                copy.name = "Model";
                for (int i = copy.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);
                copy.transform.localPosition = Vector3.zero;
                Repaint(copy);
                var b = TorusRunBuilder.Measure(copy);
                float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (big < 0.0001f) { Object.DestroyImmediate(holder.gameObject); continue; }
                copy.transform.localScale *= sizes[n] / big;
                copy.transform.position += holder.position - TorusRunBuilder.Measure(copy).center;
                studio.planeter.Add(holder);
                n++;
            }
        }

        // ---------------------------------------------------------------
        // Ting og pladser

        /// Samme opsaetning som soklerne i GalleriBygger: zonen er selv gribbar og
        /// laegger tingen i haanden (SnapZoneUdtag).
        internal static SnapZone Zone(Transform parent, string name, Vector3 at, float reach)
        {
            var t = Child(parent, name, at);
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = Vector3.one * reach;
            box.center = Vector3.up * (reach * 0.5f);
            t.gameObject.AddComponent<GrabbablesInTrigger>();
            var zone = t.gameObject.AddComponent<SnapZone>();
            zone.ScaleItem = 1f;
            zone.CanDropItem = true;
            zone.CanSwapItem = true;
            zone.CanRemoveItem = true;
            var grab = t.gameObject.AddComponent<Grabbable>();
            grab.GrabPhysics = GrabPhysics.None;
            grab.CanBeSnappedToSnapZone = false;
            grab.ParentHandModel = false;
            grab.ParentToHands = false;
            t.gameObject.AddComponent<SnapZoneUdtag>();
            return zone;
        }

        internal static TroldeTing Thing(Transform parent, string path, TroldePlads place, float size, float yaw, string title, string maker, string line)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { log.AppendLine("  sprunget over " + title + ": findes ikke her"); return null; }
            long triangles = 0;
            foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null)
                    for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) triangles += mf.sharedMesh.GetIndexCount(i) / 3;
            if (triangles == 0 || triangles > MaxTriangles)
            {
                log.AppendLine("  sprunget over " + title + ": " + triangles + " trekanter (max " + MaxTriangles + ")");
                return null;
            }

            // Vaerten har skala 1, modellen skaleres indeni. Se GalleriBygger om hvorfor.
            var host = Child(parent, title, Vector3.zero);
            var model = Put(host, "Model", path, Vector3.zero, 180f + yaw, 0f, 0f, size);
            if (model == null) { Object.DestroyImmediate(host.gameObject); return null; }
            var b = TorusRunBuilder.Measure(model.gameObject);
            int layer = LayerMask.NameToLayer("Grabbable");
            if (layer >= 0) host.gameObject.layer = layer;
            var box = host.gameObject.AddComponent<BoxCollider>();
            box.center = host.InverseTransformPoint(b.center);
            box.size = Vector3.Max(b.size, Vector3.one * 0.03f);

            var body = host.gameObject.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            host.gameObject.AddComponent<Grabbable>();

            var thing = host.gameObject.AddComponent<TroldeTing>();
            thing.titel = title;
            thing.lavetAf = maker;
            thing.anmeldelse = line;
            Shadowless(host);
            Link(thing, place);
            return thing;
        }

        internal static void Link(TroldeTing thing, TroldePlads place)
        {
            thing.plads = place.name;
            thing.transform.SetPositionAndRotation(place.transform.position, place.transform.rotation);
            place.zone.StartingItem = thing.GetComponent<Grabbable>();
            if (place.skilt != null) place.skilt.text = TroldePlads.Navn(place.zone.StartingItem);
            EditorUtility.SetDirty(place.zone);
            EditorUtility.SetDirty(thing);
        }

        internal static Transform Students(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == StudentRoot) return go.transform;
            var made = new GameObject(StudentRoot);
            SceneManager.MoveGameObjectToScene(made, scene);
            return made.transform;
        }

        /// Stiller en model med midten og bunden paa 'at'. Giv hoejde, bredde eller stoerste maal.
        internal static Transform Put(Transform parent, string name, string path, Vector3 at, float yaw, float height, float width, float largest = 0f)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { log.AppendLine("  MANGLER " + path); return null; }
            var holder = Child(parent, name, at);
            var turn = Child(holder, "Vend", Vector3.zero);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, turn);
            model.transform.localPosition = Vector3.zero;
            var b = TorusRunBuilder.Measure(model);
            // Maales foer drejning og i forhold til verden. Foraeldrene er aldrig skaleret
            turn.rotation = Quaternion.identity;
            b = TorusRunBuilder.Measure(model);
            float k = 1f;
            if (height > 0f) k = height / Mathf.Max(0.0001f, b.size.y);
            else if (width > 0f) k = width / Mathf.Max(0.0001f, b.size.x);
            else if (largest > 0f) k = largest / Mathf.Max(0.0001f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
            model.transform.localScale *= k;
            b = TorusRunBuilder.Measure(model);
            var o = turn.position;
            model.transform.position += new Vector3(o.x - b.center.x, o.y - b.min.y, o.z - b.center.z);
            turn.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Repaint(model);
            int hidden = Quiet(model.transform);
            if (hidden > 0) log.AppendLine("  " + name + ": slog " + hidden + " skjulte kameraer og lamper fra");
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            log.AppendLine("  " + name + ": " + b.size.ToString("0.00"));
            return holder;
        }

        /// Modeller fra Blender kan have kamera og lamper med indeni. Et ekstra kamera tegner hele
        /// scenen en gang til i hvert billede og kan faa headsettet til at hakke eller fryse.
        internal static int Quiet(Transform t)
        {
            int n = 0;
            foreach (var b in t.GetComponentsInChildren<Behaviour>(true))
            {
                if (b == null || !b.enabled || !(b is Camera || b is Light || b is AudioListener)) continue;
                b.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(b);
                n++;
            }
            return n;
        }

        /// Retter den scene, der allerede staar: skjulte kameraer og lamper slaas fra, og de
        /// smaa ting paa hylder og bord holder op med at kaste skygge.
        [MenuItem(Menu + "Goer studiet lettere", false, 344)]
        public static void Lighter()
        {
            if (Playing() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int hidden = 0, shadows = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                // Put laegger altid modellen i en holder, der hedder "Vend". Studiets egne lamper ligger ikke i saadan en
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Vend") hidden += Quiet(t);
                foreach (var thing in root.GetComponentsInChildren<TroldeTing>(true))
                    shadows += Shadowless(thing.transform);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorUtility.DisplayDialog("TroldeStudiet", hidden + " skjulte kameraer og lamper er slaaet fra.\n"
                + shadows + " smaa dele kaster ikke laengere skygge.\n\nScenen er gemt.", "OK");
        }

        internal static int Shadowless(Transform t)
        {
            int n = 0;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                n++;
            }
            return n;
        }

        internal static void Solid(Transform t)
        {
            if (t == null) return;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<BoxCollider>();
        }

        /// Gamle materialer bliver lyseroede i URP. De faar et nyt i samme farve.
        internal static void Repaint(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    var shader = m != null && m.shader != null ? m.shader.name : "";
                    bool old = shader == "" || shader == "Standard" || shader.StartsWith("Standard (", StringComparison.Ordinal)
                        || shader.StartsWith("Autodesk", StringComparison.Ordinal) || shader.StartsWith("Legacy Shaders/", StringComparison.Ordinal)
                        || shader == "Hidden/InternalErrorShader";
                    if (!old) continue;
                    var color = m != null && m.HasProperty("_Color") ? m.GetColor("_Color") : Color.gray;
                    mats[i] = Mat("Omfarvet " + (m != null ? m.name : "graa"), color, 0.3f, 0f);
                    changed = true;
                }
                if (!changed) continue;
                r.sharedMaterials = mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        internal static void Portal(Transform root, Vector3 at)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Portal 2021 plus.prefab");
            if (prefab == null) { log.AppendLine("  MANGLER Portal 2021 plus.prefab - ingen vej hjem"); return; }
            var portal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            portal.name = "Portal hjem";
            portal.transform.localRotation = Quaternion.identity;
            portal.transform.localPosition = at;
            var m = TorusRunBuilder.Measure(portal);
            portal.transform.localScale *= Mathf.Min(1f, 2.5f / Mathf.Max(0.1f, m.size.y));
            m = TorusRunBuilder.Measure(portal);
            portal.transform.position += Vector3.up * (at.y - m.min.y);
            log.AppendLine("  Portal hjem: " + m.size.ToString("0.00"));

            var switcher = portal.GetComponentInChildren<Portal2021SceneSwitcher>(true);
            if (switcher == null) throw new Exception("Portalen har ingen Portal2021SceneSwitcher");
            switcher.sceneToUnload = SceneName;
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

        // ---------------------------------------------------------------
        // Smaating

        internal static void InBuild(string ScenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in list)
                if (s.path == ScenePath) return;
            list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            log.AppendLine("  scenen er lagt i Build Settings");
        }

        /// Normal maps skal importeres som normal maps, ellers bliver lyset forkert.
        internal static void NormalMaps()
        {
            foreach (var id in AssetDatabase.FindAssets("normal t:Texture2D", new[] { Mine + "Textures" }))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(id)) as TextureImporter;
                if (importer == null || importer.textureType == TextureImporterType.NormalMap) continue;
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        internal static Transform Child(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        internal static GameObject Box(string name, Transform parent, Vector3 at, Vector3 size, Material mat)
        {
            return Shape(PrimitiveType.Cube, name, parent, at, size, mat, true);
        }

        internal static GameObject Deco(string name, Transform parent, Vector3 at, Vector3 size, Material mat)
        {
            return Shape(PrimitiveType.Cube, name, parent, at, size, mat, false);
        }

        internal static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size, Material mat, bool solid)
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

        internal static void NoShadow(GameObject go) { go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; }

        /// Teksten krymper selv, hvis den ikke kan vaere i feltet. Den ligger i en holder, fordi
        /// RectTransform nulstillede x og y, naar pladsen blev sat paa teksten selv (1. jan 2027).
        internal static TMP_Text Text(Transform parent, string name, Vector3 at, float yaw, float size, Vector2 field, string text)
        {
            var holder = Child(parent, name, at);
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var go = new GameObject("Tekst");
            go.transform.SetParent(holder, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = field;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = size * 0.25f;
            t.fontSizeMax = size;
            t.alignment = TextAlignmentOptions.Center;
            t.color = Color.white;
            t.text = text;
            return t;
        }

        internal static Material Mat(string name, Color color, float smooth, float glow)
        {
            var m = Asset(name, "Universal Render Pipeline/Lit");
            color.a = 1f;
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

        internal static Material ScreenMat()
        {
            var m = Asset("Storskaerm", "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", new Color(0.03f, 0.02f, 0.07f));
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Material Asset(string name, string shaderName)
        {
            foreach (var bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '_');
            var path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new Exception("Fandt ikke " + shaderName + ". Er URP aktiv?");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        internal static Mesh Curtain(float width, float height)
        {
            var path = Folder + "/Gardin.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) return old;
            const int N = 280;
            var points = new Vector3[(N + 1) * 2];
            var triangles = new int[N * 6];
            for (int i = 0; i <= N; i++)
            {
                float x = (i / (float)N - 0.5f) * width;
                float z = 0.07f * Mathf.Sin(x * 15f) + 0.03f * Mathf.Sin(x * 6.3f + 1f);
                points[i * 2] = new Vector3(x, 0f, z);
                points[i * 2 + 1] = new Vector3(x, height, z * 0.6f);
                if (i == N) break;
                int a = i * 2, k = i * 6;
                triangles[k] = a; triangles[k + 1] = a + 1; triangles[k + 2] = a + 3;
                triangles[k + 3] = a; triangles[k + 4] = a + 3; triangles[k + 5] = a + 2;
            }
            var mesh = new Mesh { name = "Gardin", vertices = points, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
