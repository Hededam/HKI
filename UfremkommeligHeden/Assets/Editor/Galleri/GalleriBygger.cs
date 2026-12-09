// GalleriBygger - bygger en udstilling af elevmodeller paa sokler.
//
// Baggrund: Assets/Models rummer 161 modeller, mange i undermapper opkaldt
// efter eleverne. Omkring 40 procent refereres ikke af nogen scene - ikke
// fordi de er daarlige, men fordi det koster en aften at placere hver enkelt
// i haanden. Dette vaerktoej goer det til ét klik.
//
// Brug: vaelg en mappe i Project-vinduet, kør
// Tools -> AI -> Galleri -> Byg udstilling af valgt mappe.
// Udstillingen laegges i den aktive scene og kan fortrydes med Ctrl+Z.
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
        const bool MakeGrabbable = true;   // kan man tage modellen op og saette den tilbage?
        // ------------------------------------

        // Eftermontering: du har allerede en udstilling staaende, og den er
        // maaske flyttet paa plads i haanden. Denne kommando giver den
        // samme grib-mekanik uden at bygge den forfra.
        //
        // Brug: vaelg udstillingens rod-objekt i hierarkiet, kør
        // Tools -> AI -> Galleri -> Gor valgt udstilling gribbar.
        [MenuItem("Tools/AI/Galleri/Gor valgt udstilling gribbar")]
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
            var sokler = new List<Transform>();
            foreach (Transform child in rod.transform)
                if (child.name.StartsWith("Sokkel - ")) sokler.Add(child);

            int antal = 0, sprunget = 0;
            foreach (var sokkel in sokler)
            {
                var navn = sokkel.name.Substring("Sokkel - ".Length);
                var model = rod.transform.Find(navn);
                if (model == null)
                {
                    log.Append("    fandt ingen model til ").Append(navn).Append('\n');
                    sprunget++;
                    continue;
                }

                // Er modellen allerede gribbar, lader vi den vaere.
                var grabbableType = FindType("BNG.Grabbable");
                if (grabbableType != null && model.GetComponent(grabbableType) != null)
                {
                    sprunget++;
                    continue;
                }

                MakeGrabbableAndSnappable(model.gameObject, sokkel.gameObject, log, navn);
                antal++;
            }

            log.Append("faerdig: ").Append(antal).Append(" gjort gribbare, ")
               .Append(sprunget).Append(" sprunget over\n");
            Report(log);
            EditorSceneManagerMarkDirty();
        }

        static void EditorSceneManagerMarkDirty()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        }

        [MenuItem("Tools/AI/Galleri/Byg udstilling af valgt mappe")]
        public static void BuildFromSelectedFolder()
        {
            string folder = GetSelectedFolder();
            if (folder == null)
            {
                EditorUtility.DisplayDialog("Galleri",
                    "Vaelg foerst en mappe i Project-vinduet.\n\nFor eksempel Assets/Models/Maj A", "OK");
                return;
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.isLoaded) { Debug.LogError("[Galleri] ingen aktiv scene"); return; }

            var models = FindModels(folder);
            if (models.Count == 0)
            {
                EditorUtility.DisplayDialog("Galleri", "Fandt ingen modeller i\n" + folder, "OK");
                return;
            }

            var log = new StringBuilder();
            log.Append("  mappe:  ").Append(folder).Append('\n');
            log.Append("  scene:  ").Append(scene.name).Append('\n');
            log.Append("  fundet: ").Append(models.Count).Append(" model(ler)\n\n");

            var root = new GameObject("Udstilling - " + Path.GetFileName(folder));
            Undo.RegisterCreatedObjectUndo(root, "Byg udstilling");

            int placed = 0, skipped = 0;
            try
            {
                for (int i = 0; i < models.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Bygger udstilling",
                        Path.GetFileName(models[i]), (float)i / models.Count);

                    var slot = SlotPosition(i);
                    if (PlaceOne(models[i], root.transform, slot, log)) placed++;
                    else skipped++;
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();

            log.Append('\n').Append("  placeret: ").Append(placed);
            if (skipped > 0) log.Append("   sprunget over: ").Append(skipped);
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

            // sokkel
            var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pedestal.name = "Sokkel - " + label;
            pedestal.transform.SetParent(parent, false);
            pedestal.transform.localPosition = slot + new Vector3(0f, PedestalHeight * 0.5f, 0f);
            pedestal.transform.localScale = new Vector3(PedestalSize, PedestalHeight, PedestalSize);

            // model
            var inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (inst == null)
            {
                log.Append("    kunne ikke instantiere ").Append(label).Append('\n');
                UnityEngine.Object.DestroyImmediate(pedestal);
                return false;
            }
            inst.name = label;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            inst.transform.localPosition = slot;

            Bounds b;
            if (!TryGetBounds(inst, out b))
            {
                // ingen renderere - ikke en model vi kan vise
                log.Append("    ingen renderer: ").Append(label).Append('\n');
                UnityEngine.Object.DestroyImmediate(inst);
                UnityEngine.Object.DestroyImmediate(pedestal);
                return false;
            }

            float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (largest > 0.0001f)
                inst.transform.localScale = Vector3.one * (TargetSize / largest);

            // saet den oven paa soklen: traek bundens afstand til slotgulvet fra
            if (TryGetBounds(inst, out b))
            {
                float bottomOffset = b.min.y - inst.transform.position.y;
                inst.transform.position += new Vector3(0f, PedestalHeight - bottomOffset, 0f);
            }

            if (MakeGrabbable) MakeGrabbableAndSnappable(inst, pedestal, log, label);

            AddNamePlate(parent, slot, label);

            Undo.RegisterCreatedObjectUndo(pedestal, "Byg udstilling");
            Undo.RegisterCreatedObjectUndo(inst, "Byg udstilling");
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
            Bounds b;
            if (TryGetBounds(model, out b) && model.GetComponent<Collider>() == null)
            {
                var box = model.AddComponent<BoxCollider>();
                var ls = model.transform.lossyScale;
                box.center = model.transform.InverseTransformPoint(b.center);
                box.size = new Vector3(
                    SafeDiv(b.size.x, ls.x),
                    SafeDiv(b.size.y, ls.y),
                    SafeDiv(b.size.z, ls.z));
            }

            if (model.GetComponent<Rigidbody>() == null)
            {
                var rb = model.AddComponent<Rigidbody>();
                rb.useGravity = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            var grabbable = model.GetComponent(grabbableType) ?? model.AddComponent(grabbableType);

            // --- soklen ---
            var snap = new GameObject("Snap");
            snap.transform.SetParent(pedestal.transform.parent, false);
            snap.transform.localPosition = pedestal.transform.localPosition
                                         + new Vector3(0f, PedestalHeight * 0.5f + TargetSize * 0.5f, 0f);

            var trigger = snap.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = Vector3.one * Mathf.Max(TargetSize, PedestalSize);

            if (inTriggerType != null && snap.GetComponent(inTriggerType) == null)
                snap.AddComponent(inTriggerType);

            var zone = snap.AddComponent(snapZoneType);
            var so = new SerializedObject(zone);
            SetProp(so, "StartingItem", grabbable);
            SetFloat(so, "ScaleItem", 1f);
            SetBool(so, "DuplicateItemOnGrab", false);
            SetBool(so, "CanDropItem", true);
            SetBool(so, "CanSwapItem", true);
            SetBool(so, "CanRemoveItem", true);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Sikkerhedsline: tabes modellen, kan den finde hjem igen.
            var genstandType = FindType("GalleriGenstand");
            if (genstandType != null)
            {
                var genstand = model.GetComponent(genstandType) ?? model.AddComponent(genstandType);
                var gso = new SerializedObject(genstand);
                SetProp(gso, "HomeZone", zone);
                SetFloat(gso, "HentHjemUnderY", model.transform.position.y - 20f);
                gso.ApplyModifiedPropertiesWithoutUndo();
            }

            Undo.RegisterCreatedObjectUndo(snap, "Byg udstilling");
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
            catch { }
        }
    }
}
