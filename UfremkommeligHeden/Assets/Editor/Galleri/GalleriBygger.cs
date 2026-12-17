// GalleriBygger - bygger en udstilling af elevmodeller paa sokler.
//
// Baggrund: Assets/Models rummer 161 modeller, mange i undermapper opkaldt
// efter eleverne. Omkring 40 procent refereres ikke af nogen scene - ikke
// fordi de er daarlige, men fordi det koster en aften at placere hver enkelt
// i haanden. Dette vaerktoej goer det til ét klik.
//
// Brug: vaelg ENTEN en eller flere modeller i Project-vinduet (ctrl-klik),
// ELLER en hel mappe, og kør
// Tools -> AI -> Galleri -> Byg udstilling af det valgte.
// Udstillingen laegges i den aktive scene og kan fortrydes med Ctrl+Z.
//
// Hver genstand faar sit eget objekt med sokkel, model, zone og skilt under
// sig. Det gor hierarkiet laeseligt og gor bisektion mulig:
// Tools -> AI -> Galleri -> Bisektion -> Halver det valgte slaar halvdelen
// fra, saa man kan finde en model der vaelter udstillingen i faa forsoeg.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HKI.Galleri
{
    public static class GalleriBygger
    {
        // ---- indstillinger: ret dem her ----
        const float TargetSize = 1.0f;     // stoerste maal paa modellen, i meter
        const float PedestalSize = 0.8f;   // soklens bredde og dybde
        const float PedestalHeight = 0.9f; // soklens hoejde - cirka hoftehoejde
        const float Spacing = 2.0f;        // afstand mellem sokler
        const int PerRow = 6;              // modeller pr. raekke
        const float PlateHeight = 0.08f;   // navneskiltets hoejde over soklen
        const float PlateFontSize = 1.2f;
        // Grib kan slaas fra. Det er den eneste maade at skille to aarsager:
        // er en udstilling tung at TEGNE, eller volder BNG-fysikken problemer?
        // Byg uden grib; fryser den stadig, er det geometrien.
        // Over saa mange collidere slaas modellens egne fra, og der saettes
        // én kasse paa roden i stedet.
        const int MaxCollidere = 4;

        const string GribPref = "HKI.Galleri.GribSlaaetTil";
        static bool GribSlaaetTil
        {
            get { return EditorPrefs.GetBool(GribPref, true); }
            set { EditorPrefs.SetBool(GribPref, value); }
        }

        [MenuItem("Tools/AI/Galleri/Grib paa nye udstillinger", false, 31)]
        static void SkiftGrib() { GribSlaaetTil = !GribSlaaetTil; }

        [MenuItem("Tools/AI/Galleri/Grib paa nye udstillinger", true, 31)]
        static bool SkiftGribTjek()
        {
            UnityEditor.Menu.SetChecked("Tools/AI/Galleri/Grib paa nye udstillinger", GribSlaaetTil);
            return true;
        }
        // ------------------------------------

        // Eftermontering: du har allerede en udstilling staaende, og den er
        // maaske flyttet paa plads i haanden. Denne kommando giver den
        // samme grib-mekanik uden at bygge den forfra.
        //
        // Brug: vaelg udstillingens rod-objekt i hierarkiet, kør
        // Tools -> AI -> Galleri -> Gor valgt udstilling gribbar.
        // ---------- bisektion ----------
        //
        // Naar en udstilling fryser, er spoergsmaalet hvilken model der gor
        // det. Én ad gangen koster ni forsoeg paa ni modeller; halvering
        // koster fire. Hver genstand ligger under sit eget objekt, saa det
        // er bare at slaa halvdelen fra.
        [MenuItem("Tools/AI/Galleri/Bisektion/Halver det valgte", false, 60)]
        public static void Halver()
        {
            var rod = Selection.activeGameObject;
            if (rod == null)
            {
                EditorUtility.DisplayDialog("Galleri",
                    "Vaelg udstillingens rod-objekt i hierarkiet foerst.", "OK");
                return;
            }

            var aktive = new List<GameObject>();
            foreach (Transform c in rod.transform)
                if (c.gameObject.activeSelf) aktive.Add(c.gameObject);

            var log = new StringBuilder();
            log.Append("bisektion paa ").Append(rod.name).Append('\n');

            if (aktive.Count <= 1)
            {
                log.Append("  kun ").Append(aktive.Count).Append(" aktiv tilbage");
                if (aktive.Count == 1) log.Append(": ").Append(aktive[0].name)
                                          .Append("  <-- det er den");
                log.Append('\n');
                Report(log);
                EditorUtility.DisplayDialog("Galleri", aktive.Count == 1
                    ? "Kun én tilbage: " + aktive[0].name + "\n\nFryser den stadig, er det den model."
                    : "Ingen aktive tilbage.", "OK");
                return;
            }

            int halv = aktive.Count / 2;
            for (int i = halv; i < aktive.Count; i++)
            {
                Undo.RecordObject(aktive[i], "Halver udstilling");
                aktive[i].SetActive(false);
            }

            log.Append("  slog ").Append(aktive.Count - halv).Append(" fra, ")
               .Append(halv).Append(" tilbage:\n");
            for (int i = 0; i < halv; i++) log.Append("    ").Append(aktive[i].name).Append('\n');
            Report(log);
            MarkerScenen();

            EditorUtility.DisplayDialog("Galleri",
                halv + " genstande er tilbage, " + (aktive.Count - halv) + " er slaaet fra.\n\n"
                + "Tryk Play.\n\n"
                + "FRYSER DEN STADIG: halver igen.\n"
                + "KOERER DEN: synderen er blandt de frakoblede. Slaa dem til igen\n"
                + "og halver den anden vej.", "OK");
        }

        [MenuItem("Tools/AI/Galleri/Bisektion/Slaa alle til igen", false, 61)]
        public static void AlleTil()
        {
            var rod = Selection.activeGameObject;
            if (rod == null)
            {
                EditorUtility.DisplayDialog("Galleri",
                    "Vaelg udstillingens rod-objekt i hierarkiet foerst.", "OK");
                return;
            }

            int antal = 0;
            foreach (Transform c in rod.transform)
            {
                if (c.gameObject.activeSelf) continue;
                Undo.RecordObject(c.gameObject, "Slaa alle til");
                c.gameObject.SetActive(true);
                antal++;
            }
            var log = new StringBuilder();
            log.Append("slog ").Append(antal).Append(" genstande til igen paa ")
               .Append(rod.name).Append('\n');
            Report(log);
            MarkerScenen();
        }

        [MenuItem("Tools/AI/Galleri/Reparer grib paa valgt udstilling", false, 30)]
        public static void GorGribbar()
        {
            var rod = Selection.activeGameObject;
            if (rod == null)
            {
                EditorUtility.DisplayDialog("Galleri",
                    "Vaelg udstillingens rod-objekt i hierarkiet foerst.", "OK");
                return;
            }

            var log = new StringBuilder();
            log.Append("eftermonterer grib paa ").Append(rod.name).Append('\n');

            // Soklerne hedder "Sokkel - <navn>", og modellen hedder "<navn>".
            // Soeger i hele undertraeet, saa baade den gamle flade struktur og
            // den nye, hvor hver genstand har sit eget objekt, virker.
            var sokler = new List<Transform>();
            foreach (var t in rod.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Sokkel - ")) sokler.Add(t);

            int antal = 0, sprunget = 0;
            foreach (var sokkel in sokler)
            {
                var navn = sokkel.name.Substring("Sokkel - ".Length);
                var far = sokkel.parent;
                var model = far == null ? null : far.Find(navn);
                if (model == null)
                {
                    log.Append("    fandt ingen model til ").Append(navn).Append('\n');
                    sprunget++;
                    continue;
                }

                // Koeres altid. Opsaetningen genbruger det der er der, saa
                // kommandoen virker baade som eftermontering og reparation.

                try
                {
                    MakeGrabbableAndSnappable(model.gameObject, sokkel.gameObject, log, navn);
                    antal++;
                }
                catch (Exception e)
                {
                    sprunget++;
                    log.Append("    FEJL paa ").Append(navn).Append(": ")
                       .Append(e.GetType().Name).Append(": ").Append(e.Message).Append('\n');
                }
            }

            log.Append("faerdig: ").Append(antal).Append(" gjort gribbare, ")
               .Append(sprunget).Append(" sprunget over\n");
            Report(log);
            EditorSceneManagerMarkDirty();
        }

        static void MarkerScenen() { EditorSceneManagerMarkDirty(); }

        static void EditorSceneManagerMarkDirty()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        }

        // Tager ENTEN de modeller man har valgt i Project-vinduet (ctrl-klik
        // for flere), ELLER en hel mappe. Elevmapperne er meget uensartede -
        // en enkelt tung eller underlig model kan vaelte en hel udstilling -
        // saa i praksis vil man ofte kuratere udvalget selv.
        [MenuItem("Tools/AI/Galleri/Byg udstilling af det valgte", false, 10)]
        public static void BuildFromSelectedFolder()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.isLoaded) { Debug.LogError("[Galleri] ingen aktiv scene"); return; }

            string kilde, titel;
            var models = ValgteModeller();

            if (models.Count > 0)
            {
                kilde = models.Count + " valgte model(ler)";
                var mappe = Path.GetFileName(Path.GetDirectoryName(models[0]));
                titel = models.Count == 1 ? PrettyName(models[0]) : mappe + " (udvalg)";
            }
            else
            {
                string folder = GetSelectedFolder();
                if (folder == null)
                {
                    EditorUtility.DisplayDialog("Galleri",
                        "Vaelg foerst noget i Project-vinduet.\n\n"
                        + "Enten en eller flere modeller (ctrl-klik for flere),\n"
                        + "eller en hel mappe som Assets/Models/Maj A", "OK");
                    return;
                }
                models = FindModels(folder);
                if (models.Count == 0)
                {
                    EditorUtility.DisplayDialog("Galleri", "Fandt ingen modeller i\n" + folder, "OK");
                    return;
                }
                kilde = folder;
                titel = Path.GetFileName(folder);
            }

            var log = new StringBuilder();
            log.Append("  kilde:  ").Append(kilde).Append('\n');
            log.Append("  scene:  ").Append(scene.name).Append('\n');
            log.Append("  fundet: ").Append(models.Count).Append(" model(ler)\n\n");

            var root = new GameObject("Udstilling - " + titel);
            Undo.RegisterCreatedObjectUndo(root, "Byg udstilling");

            int placed = 0, skipped = 0, fejlet = 0;
            try
            {
                for (int i = 0; i < models.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Bygger udstilling",
                        Path.GetFileName(models[i]), (float)i / models.Count);

                    var slot = SlotPosition(i);

                    // En enkelt daarlig model maa ikke vaelte hele koerslen.
                    // Foer afbroed en exception loekken, saa kun den FOERSTE
                    // model blev placeret - og Report() blev aldrig naaet, saa
                    // der var ingen log at finde aarsagen i. Her fanges den
                    // pr. model og skrives til setup.log.
                    try
                    {
                        if (PlaceOne(models[i], root.transform, slot, log)) placed++;
                        else skipped++;
                    }
                    catch (Exception e)
                    {
                        fejlet++;
                        log.Append("    FEJL i ").Append(Path.GetFileName(models[i]))
                           .Append(": ").Append(e.GetType().Name)
                           .Append(": ").Append(e.Message).Append('\n');
                        if (e.StackTrace != null)
                        {
                            var linjer = e.StackTrace.Split('\n');
                            for (int k = 0; k < linjer.Length && k < 5; k++)
                                log.Append("        ").Append(linjer[k].Trim()).Append('\n');
                        }
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();

            log.Append('\n').Append("  placeret: ").Append(placed);
            if (skipped > 0) log.Append("   sprunget over: ").Append(skipped);
            if (fejlet > 0) log.Append("   FEJLET: ").Append(fejlet);
            log.Append('\n').Append("  Flyt \"").Append(root.name).Append("\" hen hvor den skal staa, og gem med Ctrl+S.\n");
            Report(log);
        }

        // ---------------------------------------------------------------

        static Vector3 SlotPosition(int index)
        {
            int row = index / PerRow;
            int col = index % PerRow;
            return new Vector3(col * Spacing, 0f, -row * Spacing);
        }

        static bool PlaceOne(string assetPath, Transform parent, Vector3 slot, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) { log.Append("    kunne ikke indlaese ").Append(assetPath).Append('\n'); return false; }

            var label = PrettyName(assetPath);

            // Hver genstand faar sit EGET objekt med sokkel, model, zone og
            // skilt under sig. To grunde: hierarkiet bliver laeseligt, og man
            // kan slaa en enkelt genstand fra med ét klik. Det sidste er hele
            // forudsaetningen for at kunne halvere sig frem til hvilken model
            // der vaelter en udstilling.
            var holder = new GameObject(label);
            Undo.RegisterCreatedObjectUndo(holder, "Byg udstilling");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = slot;

            // sokkel
            var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(pedestal, "Byg udstilling");
            pedestal.name = "Sokkel - " + label;
            pedestal.transform.SetParent(holder.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, PedestalHeight * 0.5f, 0f);
            pedestal.transform.localScale = new Vector3(PedestalSize, PedestalHeight, PedestalSize);

            // model
            // Genstanden er en VAERT med skala 1. Modellen skaleres indeni.
            //
            // Elevmodellerne er bygget i vildt forskellige maalestokke: Big
            // ass sword maaler 0,01 enheder og skaleres 100x op, obelisk
            // maaler 18 og skaleres ned. Laegger man skaleringen paa det
            // objekt haanden haegter sig i, foelger haandmodellen med op i
            // 100x stoerrelse - BNG's Grabbable saetter ParentHandModel til
            // true som standard. Og collideren skulle regnes om gennem
            // lossyScale, hvilket er numerisk elendigt ved faktor 100 og
            // umuligt ved faktor 0.
            //
            // Med en vaert paa skala 1 ligger Rigidbody, Grabbable og
            // collider et sted hvor én enhed er én meter.
            var genstand = new GameObject(label);
            Undo.RegisterCreatedObjectUndo(genstand, "Byg udstilling");
            genstand.transform.SetParent(holder.transform, false);
            genstand.transform.localPosition = Vector3.zero;

            var inst = PrefabUtility.InstantiatePrefab(prefab, genstand.transform) as GameObject;
            if (inst == null)
            {
                log.Append("    kunne ikke instantiere ").Append(label).Append('\n');
                UnityEngine.Object.DestroyImmediate(holder);  // vaerten ryger med
                return false;
            }
            Undo.RegisterCreatedObjectUndo(inst, "Byg udstilling");
            inst.name = "Model";
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            inst.transform.localPosition = Vector3.zero;

            Bounds b;
            if (!TryGetBounds(inst, out b))
            {
                // ingen renderere - ikke en model vi kan vise
                log.Append("    ingen renderer: ").Append(label).Append('\n');
                UnityEngine.Object.DestroyImmediate(holder);
                return false;
            }

            // Afvis oedelagte bounds FOER vi skalerer efter dem.
            //
            // Big ass sword har 21.110 trekanter i en kasse paa 0 x 0 x 0,01.
            // En kasse der er nul i to akser er ikke en kasse, det er en
            // linje - meshets bounds passer ikke til dets geometri. Ser man
            // kun paa "largest" bliver svaret 0,01, og modellen blaeses 100x
            // op. Ligger de faktiske vertices laengere ude end bounds
            // paastaar, bliver geometrien hundrede gange for stor, og
            // skyggekaskader og lysberegning eksploderer. Udstillingen
            // froes, og bisektion pegede paa netop denne model.
            //
            // En flad model (et skjold, en plade) har ÉN lille akse og er
            // helt i orden. To eller tre er oedelagt.
            // Kun bounds der er UBRUGELIGE afvises. Advarsler skriver vi, men
            // springer ikke over: den 15. dec afviste jeg linjeformede bounds
            // fordi sverdet froes - og aarsagen viste sig siden at vaere min
            // egen GrabPhysics-indstilling. Et sverd ER langt og tyndt.
            string advarsel = Tynd(b.size);
            if (advarsel != null)
                log.Append("    ").Append(label).Append(": ").Append(advarsel).Append('\n');

            string daarlig = Degenereret(b.size);
            if (daarlig != null)
            {
                log.Append("    SPRUNGET OVER: ").Append(label).Append(" - ").Append(daarlig)
                   .Append(" (bounds ").Append(b.size.ToString("0.###")).Append(", ")
                   .Append(TaelTrekanter(inst)).Append(" trekanter)\n");
                UnityEngine.Object.DestroyImmediate(holder);
                return false;
            }

            float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            inst.transform.localScale = Vector3.one * (TargetSize / largest);

            // Modellen flyttes saa dens BUND og MIDTE ligger i vaertens
            // nulpunkt. Saa er vaertens position modellens staaposition, og
            // soklens zone kan ligge praecis samme sted - det gor at
            // genstanden snapper tilbage til noejagtigt hvor den stod.
            if (TryGetBounds(inst, out b))
            {
                var nul = genstand.transform.position;
                inst.transform.position += new Vector3(
                    nul.x - b.center.x,
                    nul.y - b.min.y,
                    nul.z - b.center.z);
            }

            // Vaerten stilles oven paa soklen.
            genstand.transform.localPosition = new Vector3(0f, PedestalHeight, 0f);

            if (GribSlaaetTil) MakeGrabbableAndSnappable(genstand, pedestal, log, label);

            AddNamePlate(holder.transform, Vector3.zero, label);
            return true;
        }

        // Goer modellen til en BNG Grabbable, og soklen til en SnapZone den
        // hoerer hjemme i. Samme mekanik som spillerens inventory-baelte.
        //
        // SnapZone skalerer det holdte objekt til OriginalScale * ScaleItem,
        // og OriginalScale laeses fra transformen ved opstart - derfor
        // overlever vores normalisering, saa laenge ScaleItem er 1.
        static void MakeGrabbableAndSnappable(GameObject model, GameObject pedestal, StringBuilder log, string label)
        {
            var grabbableType = FindType("BNG.Grabbable");
            var snapZoneType = FindType("BNG.SnapZone");
            var inTriggerType = FindType("BNG.GrabbablesInTrigger");
            if (grabbableType == null || snapZoneType == null)
            {
                log.Append("    BNG blev ikke fundet - ").Append(label).Append(" kan ikke gribes\n");
                return;
            }

            // --- modellen ---
            //
            // Et udstillingsstykke skal have ÉN simpel collider, ikke
            // hundredvis af MeshCollidere. Dette er et VAERN, ikke en
            // rettelse af et maalt problem: elevmodellerne i Assets/Models
            // har 0 collidere (maalt 10. dec 2026), saa grenen er normalt
            // doed. Den beskytter mod en FBX importeret med
            // "Generate Colliders" slaaet til.
            //
            // maze.fbx har 407 RENDERERE, ikke collidere. Det maa ikke
            // blandes sammen - jeg gjorde det selv og byggede en rettelse
            // paa en forkert praemis.
            var egne = model.GetComponentsInChildren<Collider>(true);
            int slaaetFra = 0;
            if (egne.Length > MaxCollidere)
            {
                foreach (var c in egne)
                {
                    if (c == null || !c.enabled) continue;
                    Undo.RecordObject(c, "Byg udstilling");
                    c.enabled = false;
                    slaaetFra++;
                }
                log.Append("    ").Append(label).Append(": slog ").Append(slaaetFra)
                   .Append(" collidere fra, satte én kasse paa\n");
            }

            Bounds b;
            if (TryGetBounds(model, out b) &&
                (slaaetFra > 0 || model.GetComponent<Collider>() == null))
            {
                var ls = model.transform.lossyScale;
                var stoerrelse = new Vector3(
                    SafeDiv(b.size.x, ls.x),
                    SafeDiv(b.size.y, ls.y),
                    SafeDiv(b.size.z, ls.z));

                // En model med nul-bounds eller en vildfaren renderer langt
                // fra origo giver en degenereret kasse. PhysX eksploderer paa
                // den, billedet fryser, og oejnene ser byttet om. Det ligner
                // til forveksling et stereo-problem, og det kostede os en
                // halv formiddag. Derfor afvises den i stedet.
                if (Fornuftig(stoerrelse))
                {
                    var box = model.GetComponent<BoxCollider>();
                    if (box == null) box = Undo.AddComponent<BoxCollider>(model);
                    else Undo.RecordObject(box, "Byg udstilling");
                    box.enabled = true;
                    box.center = model.transform.InverseTransformPoint(b.center);
                    box.size = stoerrelse;
                }
                else
                {
                    log.Append("    SPRINGER COLLIDER OVER paa ").Append(label)
                       .Append(": bounds ").Append(b.size.ToString("0.##"))
                       .Append(" gav kasse ").Append(stoerrelse.ToString("0.##"))
                       .Append(" - modellen kan ikke gribes\n");
                    return;
                }
            }

            // Udstillingsstykker simuleres IKKE.
            //
            // En importeret FBX kan have hundredvis af dele, og dermed
            // hundredvis af MeshCollidere: maze.fbx i Patrik-mappen har 407
            // renderere. Laegger man en Rigidbody ovenpaa, bliver det ÉT
            // fysiklegeme med hundredvis af kontaktpunkter, der falder ned paa
            // soklen med tyngdekraften. PhysX bruger al tiden paa at loese
            // dem, frametiden eksploderer, og billedet fryser med oejnene
            // byttet om. Det ligner et stereo-problem og er det ikke.
            // Trekantantallet er uskyldigt: inuk har 3.620 og virker,
            // Patrik har 56.237 og froes.
            //
            // Samme opsaetning som de fungerende GrabbableBallArm-objekter i
            // TutorialScenen: kinematisk, ingen tyngdekraft.
            // Almindelig fysik, som paa alt andet man baerer rundt paa i
            // TutorialScenen. Genstanden skal kunne tages med.
            var rb = model.GetComponent<Rigidbody>();
            if (rb == null) rb = Undo.AddComponent<Rigidbody>(model);
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Grabbable faar BNG's standardindstillinger. De virker paa
            // brugerens egne haandplacerede genstande, og de skal ikke
            // ændres uden en maalt grund.
            //
            // HISTORIK, saa fejlen ikke gentages: 10. dec satte jeg
            // GrabPhysics til Kinematic (1) for at undgaa en formodet
            // fysikeksplosion. Praemissen var forkert - elevmodellerne har 0
            // collidere - og aendringen gav en ny fejl. Med Kinematic og
            // ParentToHands = false lerper Grabbable.UpdateKinematicPhysics
            // genstanden mod haanden hver frame i stedet for at foraeldre den:
            //
            //   movePosition(Vector3.Lerp(transform.position, destination, ...));
            //   moveRotation(Quaternion.Lerp(transform.rotation, destRotation, ...));
            //
            // Genstanden haler altsaa efter haanden. Brugeren beskrev det som
            // at sveerdet og guitaren "laggede rundt i luften", og beviset var
            // at hans egen haandplacerede guitar IKKE gjorde det.
            // Kinematic er til ting der sidder i et hylster, ikke til ting
            // man baerer rundt.
            var grabbable = model.GetComponent(grabbableType) ?? Undo.AddComponent(model, grabbableType);

            // --- soklen ---
            // Zonen faar modellens navn med. Foer hed de alle "Snap", hvilket
            // gjorde hierarkiet ulaeseligt og Find() tvetydigt. Findes den
            // allerede, genbruges den, saa kommandoen kan koeres igen som
            // reparation uden at lave dubletzoner.
            var zoneNavn = "Snap - " + label;
            var sokkelFar = pedestal.transform.parent;
            var fundet = sokkelFar == null ? null : sokkelFar.Find(zoneNavn);
            bool nyZone = fundet == null;

            GameObject snap;
            if (nyZone)
            {
                snap = new GameObject(zoneNavn);
                // Registreres STRAKS. Gjorde man det til sidst, kunne et
                // Ctrl+Z efterlade et tomt GameObject uden komponenter -
                // praecis hvad der stod i scenen. Komponenter tilfoejes
                // derfor ogsaa med Undo.AddComponent, saa hver tilfoejelse
                // er en del af fortryd-historikken.
                Undo.RegisterCreatedObjectUndo(snap, "Byg udstilling");
                snap.transform.SetParent(sokkelFar, false);
                // Samme sted som genstanden staar, saa den snapper tilbage
                // til noejagtigt sin egen plads.
                snap.transform.localPosition = new Vector3(0f, PedestalHeight, 0f);
            }
            else snap = fundet.gameObject;

            var trigger = snap.GetComponent<BoxCollider>();
            if (trigger == null) trigger = Undo.AddComponent<BoxCollider>(snap);
            trigger.isTrigger = true;
            trigger.size = Vector3.one * Mathf.Max(TargetSize, PedestalSize);

            if (inTriggerType != null && snap.GetComponent(inTriggerType) == null)
                Undo.AddComponent(snap, inTriggerType);

            var zone = snap.GetComponent(snapZoneType) ?? Undo.AddComponent(snap, snapZoneType);
            var so = new SerializedObject(zone);
            SetProp(so, "StartingItem", grabbable);
            SetFloat(so, "ScaleItem", 1f);
            SetBool(so, "DuplicateItemOnGrab", false);
            SetBool(so, "CanDropItem", true);
            SetBool(so, "CanSwapItem", true);
            SetBool(so, "CanRemoveItem", true);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Zonen skal SELV vaere gribbar. SnapZone slaar genstandens
            // collidere fra mens den staar der, saa haanden kan ikke se den.
            // Man griber zonen, og den lagger genstanden i haanden.
            // Praecis som HolsterRight er sat op.
            var udtagType = FindType("SnapZoneUdtag");
            if (udtagType == null)
                log.Append("    SnapZoneUdtag mangler - ").Append(label)
                   .Append(" kan ikke tages af soklen\n");
            else
            {
                var zoneGrab = snap.GetComponent(grabbableType) ?? Undo.AddComponent(snap, grabbableType);

                // GrabPhysics.None (2) - samme som hylsteret bruger.
                // Uden den staar Grabbable paa Velocity og skal have en
                // Rigidbody. Den leder paa sig selv OG paa foraelderen
                // (Grabbable.cs 483-491); findes ingen, kaster
                // setupVelocityGrab paa rigid.useGravity, udleveringen
                // naas aldrig, og haanden saetter sig fast paa en sokkel
                // der ikke kan flytte sig. Hylsteret slap kun for det,
                // fordi det sidder under rigget, som HAR en Rigidbody.
                var zso = new SerializedObject(zoneGrab);
                SetInt(zso, "GrabPhysics", 2);
                SetBool(zso, "CanBeSnappedToSnapZone", false);

                // Standardvaerdien i Grabbable er true, og saa bliver
                // haandmodellen foraeldret til soklen. Vi slipper zonen igen
                // med DropItem(..., resetParent: false), saa haanden blev
                // haengende i luften hvor man greb. Hylsteret har den paa 0.
                SetBool(zso, "ParentHandModel", false);
                SetBool(zso, "ParentToHands", false);
                zso.ApplyModifiedPropertiesWithoutUndo();

                if (snap.GetComponent(udtagType) == null) Undo.AddComponent(snap, udtagType);
            }

            // INGEN automatisk hjemsendelse.
            //
            // Tidligere satte vi BNG's ReturnToSnapZone paa, saa en tabt
            // genstand gled tilbage paa soklen af sig selv. Brugeren bad om
            // at faa den fjernet: man skal kunne tage tingene MED sig rundt,
            // og en genstand der selv vil hjem arbejder imod det. Soklens
            // SnapZone staar stadig klar, saa man kan saette den tilbage
            // bevidst - det er forskellen paa et galleri og en elastik.

        }

        // Returnerer en begrundelse hvis modellens bounds ikke kan bruges til
        // at skalere efter, ellers null.
        static string Degenereret(Vector3 size)
        {
            float[] d = { size.x, size.y, size.z };
            foreach (var x in d)
                if (float.IsNaN(x) || float.IsInfinity(x)) return "bounds indeholder NaN eller uendelig";

            float largest = Mathf.Max(d[0], Mathf.Max(d[1], d[2]));
            if (largest < 0.0005f) return "bounds er nul i alle akser";

            return null;
        }

        // Ikke en fejl, men vaerd at vide: bounds der naesten ingen tykkelse
        // har i to akser. Modellen kan sagtens vaere fin.
        static string Tynd(Vector3 size)
        {
            float[] d = { size.x, size.y, size.z };
            float largest = Mathf.Max(d[0], Mathf.Max(d[1], d[2]));
            if (largest < 0.0005f) return null;
            int flade = 0;
            foreach (var x in d) if (x < largest * 0.01f) flade++;
            if (flade < 2) return null;
            return "bounds er naesten en linje (" + size.ToString("0.####")
                 + ") - kontroller at modellen ser rigtig ud";
        }

        static long TaelTrekanter(GameObject go)
        {
            long n = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Mesh m = null;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) m = smr.sharedMesh;
                else { var mf = r.GetComponent<MeshFilter>(); if (mf != null) m = mf.sharedMesh; }
                if (m == null) continue;
                for (int i = 0; i < m.subMeshCount; i++)
                    try { n += m.GetIndexCount(i) / 3; } catch { }
            }
            return n;
        }

        // Gyldig kassestoerrelse: endelige tal, over nul, og ikke absurd stor.
        static bool Fornuftig(Vector3 v)
        {
            float[] d = { v.x, v.y, v.z };
            foreach (var x in d)
            {
                if (float.IsNaN(x) || float.IsInfinity(x)) return false;
                if (Mathf.Abs(x) < 0.0005f) return false;
                if (Mathf.Abs(x) > 50000f) return false;
            }
            return true;
        }

        static float SafeDiv(float a, float b) { return Mathf.Abs(b) < 0.0001f ? a : a / b; }

        static void SetProp(SerializedObject so, string name, UnityEngine.Object value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.objectReferenceValue = value;
        }

        static void SetFloat(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }

        // Enum: intValue saetter den gemte VAERDI. enumValueIndex ville saette
        // pladsen i navnelisten, og GrabPhysics er ikke fortloebende
        // (None=2, PhysicsJoint=0, FixedJoint=3, Velocity=4, Kinematic=1).
        static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = value;
        }

        static void SetBool(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = value;
        }

        static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds();
            var renderers = go.GetComponentsInChildren<Renderer>();
            bool first = true;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            return !first;
        }

        // TextMeshPro naas via refleksion, saa filen ikke faar compile-fejl
        // hvis pakken skiftes. Uden den springes skiltet bare over.
        static void AddNamePlate(Transform parent, Vector3 slot, string label)
        {
            try
            {
                var tmpType = FindType("TMPro.TextMeshPro");
                if (tmpType == null) return;

                var go = new GameObject("Skilt - " + label);
                go.AddComponent<RectTransform>();
                go.transform.SetParent(parent, false);
                go.transform.localPosition = slot + new Vector3(0f, PedestalHeight + PlateHeight, -PedestalSize * 0.55f);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var comp = go.AddComponent(tmpType);
                var textProp = tmpType.GetProperty("text");
                if (textProp != null) textProp.SetValue(comp, label);
                var sizeProp = tmpType.GetProperty("fontSize");
                if (sizeProp != null) sizeProp.SetValue(comp, PlateFontSize);

                var rt = go.GetComponent<RectTransform>();
                if (rt != null) rt.sizeDelta = new Vector2(PedestalSize * 2f, 0.4f);

                Undo.RegisterCreatedObjectUndo(go, "Byg udstilling");
            }
            catch { /* skilt er pynt, ikke en forudsaetning */ }
        }

        // Modeller valgt direkte i Project-vinduet.
        static List<string> ValgteModeller()
        {
            var r = new List<string>();
            foreach (var o in Selection.GetFiltered<UnityEngine.Object>(SelectionMode.Assets))
            {
                var sti = AssetDatabase.GetAssetPath(o);
                if (string.IsNullOrEmpty(sti) || AssetDatabase.IsValidFolder(sti)) continue;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(sti) == null) continue;
                if (!r.Contains(sti)) r.Add(sti);
            }
            r.Sort(StringComparer.OrdinalIgnoreCase);
            return r;
        }

        static List<string> FindModels(string folder)
        {
            var result = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(p)) result.Add(p);
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        // "Adams skovl1.blend 0.2.fbx" -> "Adams skovl1"
        static string PrettyName(string assetPath)
        {
            var n = Path.GetFileNameWithoutExtension(assetPath);
            foreach (var junk in new[] { ".blend", ".fbx", ".obj" })
            {
                int at = n.IndexOf(junk, StringComparison.OrdinalIgnoreCase);
                if (at > 0) n = n.Substring(0, at);
            }
            return n.Trim();
        }

        static string GetSelectedFolder()
        {
            foreach (var o in Selection.GetFiltered<UnityEngine.Object>(SelectionMode.Assets))
            {
                var p = AssetDatabase.GetAssetPath(o);
                if (!string.IsNullOrEmpty(p) && AssetDatabase.IsValidFolder(p)) return p;
            }
            return null;
        }

        static Type FindType(string fullName)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { var t = a.GetType(fullName); if (t != null) return t; }
                catch { }
            }
            return null;
        }

        static void Report(StringBuilder log)
        {
            var text = "[Galleri]\n" + log;
            Debug.Log(text);
            try
            {
                File.AppendAllText(HKI.AiBridge.AiBridge.PathFor("setup.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text + "\n");
            }
            catch (Exception e)
            {
                // Blev foer slugt i tavshed, saa en manglende linje i
                // setup.log kunne betyde baade "byggede ikke" og "kunne
                // ikke skrive". To vidt forskellige ting.
                Debug.LogWarning("[Galleri] kunne ikke skrive setup.log: " + e.Message);
            }
        }
    }
}
