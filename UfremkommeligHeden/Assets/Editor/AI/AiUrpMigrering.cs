// AiUrpMigrering - værktøjer til skiftet fra Built-in til URP.
// Se CLAUDE.md, afsnittet "Built-in -> URP". Rækkefølgen er:
//   1. Snapshot af materialer      (FØR konverteren - kildedata til reparation)
//   2. Fjern Crest fra build-scenerne
//   -> Window > Rendering > Render Pipeline Converter (kør den i hånden)
//   3. Efterkontrol og reparation   (kan køres så mange gange man vil)
//   4. Genimporter modeller med indlejrede materialer
// Alt skriver til .ai/. Ingen hårde referencer til URP eller Crest, så filen
// kompilerer uanset hvilke pakker der ligger i projektet.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HKI.AiBridge
{
    public static class AiUrpMigrering
    {
        const string SnapFile = "urp-snapshot.tsv";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static readonly string[] TexProps =
            { "_MainTex", "_BumpMap", "_MetallicGlossMap", "_SpecGlossMap", "_EmissionMap", "_OcclusionMap" };
        static readonly string[] ColorProps = { "_Color", "_EmissionColor", "_SpecColor" };
        static readonly string[] FloatProps =
            { "_Metallic", "_Glossiness", "_GlossMapScale", "_Cutoff", "_Mode", "_BumpScale", "_OcclusionStrength" };

        // =====================================================================
        // 1. Snapshot
        // =====================================================================

        [MenuItem("Tools/AI/URP/1 · Snapshot af materialer (foer konverteren)", false, 400)]
        static void Snapshot()
        {
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                EditorUtility.DisplayDialog("URP-snapshot",
                    "Der er allerede tildelt en render pipeline. Et snapshot nu ville gemme de " +
                    "konverterede værdier og ødelægge reparationen. Snapshottet skal tages på Built-in.",
                    "OK");
                return;
            }
            var path = AiBridge.PathFor(SnapFile);
            if (File.Exists(path) && !EditorUtility.DisplayDialog("URP-snapshot",
                    "Der findes allerede et snapshot. Overskriv det?", "Overskriv", "Annuller"))
                return;

            var sb = new StringBuilder();
            var perShader = new Dictionary<string, int>();
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
                    if (mat == null || mat.shader == null) continue;
                    var fields = new List<string>();
                    foreach (var t in TexProps)
                    {
                        if (!mat.HasProperty(t)) continue;
                        var tex = mat.GetTexture(t);
                        if (tex == null) continue;
                        string tg; long tl;
                        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(tex, out tg, out tl)) continue;
                        var s = mat.GetTextureScale(t); var o = mat.GetTextureOffset(t);
                        fields.Add(t + "=" + tg + ":" + tl + "|" + F(s.x) + "," + F(s.y) + "|" + F(o.x) + "," + F(o.y));
                    }
                    foreach (var c in ColorProps)
                        if (mat.HasProperty(c)) { var v = mat.GetColor(c); fields.Add(c + "=" + F(v.r) + "," + F(v.g) + "," + F(v.b) + "," + F(v.a)); }
                    foreach (var f in FloatProps)
                        if (mat.HasProperty(f)) fields.Add(f + "=" + F(mat.GetFloat(f)));
                    sb.Append(p).Append('\t').Append(mat.shader.name).Append('\t').Append(string.Join(";", fields)).Append('\n');
                    perShader[mat.shader.name] = perShader.TryGetValue(mat.shader.name, out var k) ? k + 1 : 1;
                    n++;
                }
                catch (Exception e) { Debug.LogWarning("[URP-snapshot] " + p + ": " + e.Message); }
            }
            File.WriteAllText(path, sb.ToString());

            var sum = new StringBuilder();
            sum.AppendLine("URP-snapshot  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sum.AppendLine(n + " materialer gemt i " + SnapFile);
            sum.AppendLine();
            foreach (var kv in perShader.OrderByDescending(x => x.Value))
                sum.AppendLine(kv.Value.ToString().PadLeft(5) + "  " + kv.Key);
            File.WriteAllText(AiBridge.PathFor("urp-snapshot.txt"), sum.ToString());
            Debug.Log("[URP] Snapshot af " + n + " materialer skrevet til .ai/" + SnapFile);
        }

        // =====================================================================
        // 2. Fjern Crest
        // =====================================================================

        [MenuItem("Tools/AI/URP/2 · Fjern Crest fra build-scenerne", false, 401)]
        static void FjernCrest()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var sb = new StringBuilder();
            sb.AppendLine("Fjern Crest  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();
            int total = 0;

            foreach (var bs in EditorBuildSettings.scenes)
            {
                try
                {
                    var scene = EditorSceneManager.OpenScene(bs.path, OpenSceneMode.Single);
                    var log = new StringBuilder();
                    int n = RensScene(scene, log);
                    if (n > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                        sb.AppendLine("## " + bs.path + "  (" + n + " ændringer, gemt)");
                        sb.Append(log);
                        sb.AppendLine();
                    }
                    else sb.AppendLine("   " + bs.path + ": ingen Crest");
                    total += n;
                }
                catch (Exception e) { sb.AppendLine("FEJL " + bs.path + ": " + e.Message); }
            }

            try { if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup); }
            catch (Exception e) { sb.AppendLine("Kunne ikke genåbne scenerne: " + e.Message); }

            sb.AppendLine();
            sb.AppendLine("I alt " + total + " ændringer. Mappen Assets/crest kan nu slettes i Project-vinduet.");
            File.WriteAllText(AiBridge.PathFor("urp-crest.txt"), sb.ToString());
            Debug.Log("[URP] Crest fjernet fra build-scenerne (" + total + " ændringer). Se .ai/urp-crest.txt");
        }

        static bool ErCrest(Component c)
        {
            if (c == null) return false;
            var ns = c.GetType().Namespace;
            return ns == "Crest" || (ns != null && ns.StartsWith("Crest.", StringComparison.Ordinal));
        }

        static int RensScene(Scene scene, StringBuilder log)
        {
            int n = 0;
            var alle = new List<Component>();
            foreach (var root in scene.GetRootGameObjects())
                alle.AddRange(root.GetComponentsInChildren<Component>(true).Where(ErCrest));

            // Havet: hele GameObjectet med OceanRenderer ryger og erstattes af en flade.
            var hav = alle.Where(c => c.GetType().Name == "OceanRenderer").Select(c => c.gameObject).Distinct().ToList();
            var slettet = new HashSet<GameObject>();
            foreach (var go in hav)
            {
                var pos = go.transform.position;
                var boern = string.Join(", ", go.GetComponentsInChildren<Transform>(true)
                    .Where(t => t != go.transform).Select(t => t.name).Take(15).ToArray());
                bool kanSlettes = !PrefabUtility.IsPartOfPrefabInstance(go) || PrefabUtility.IsOutermostPrefabInstanceRoot(go);
                if (kanSlettes)
                {
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) slettet.Add(t.gameObject);
                    log.AppendLine("  slettet hav-objekt '" + Sti(go) + "' ved y=" + F(pos.y) +
                                   (boern.Length > 0 ? "  (børn: " + boern + ")" : ""));
                    Undo.DestroyObjectImmediate(go);
                }
                else
                {
                    go.SetActive(false);
                    log.AppendLine("  DEAKTIVERET (ligger inde i en prefab) '" + Sti(go) + "'");
                }
                n++;
                LavErstatningshav(scene, pos, log);
                n++;
            }

            // Resten: fjern komponenterne enkeltvis. Baglæns, så afhængigheder går først.
            for (int i = alle.Count - 1; i >= 0; i--)
            {
                var c = alle[i];
                if (c == null || slettet.Contains(c.gameObject)) continue;
                var navn = c.GetType().Name + " på '" + Sti(c.gameObject) + "'";
                try
                {
                    bool fraPrefab = PrefabUtility.IsPartOfPrefabInstance(c) && !PrefabUtility.IsAddedComponentOverride(c);
                    if (fraPrefab)
                    {
                        if (c is Behaviour b) { b.enabled = false; EditorUtility.SetDirty(b); }
                        log.AppendLine("  SLÅET FRA (kommer fra prefab'en " +
                                       AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(c)) +
                                       " - ret den der) " + navn);
                    }
                    else
                    {
                        Undo.DestroyObjectImmediate(c);
                        log.AppendLine("  fjernet " + navn);
                    }
                    n++;
                }
                catch (Exception e) { log.AppendLine("  FEJL ved " + navn + ": " + e.Message); }
            }

            // Renderere der stadig bruger Crest-materialer.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        var mp = AssetDatabase.GetAssetPath(m);
                        if (mp.StartsWith("Assets/crest/", StringComparison.OrdinalIgnoreCase))
                            log.AppendLine("  BEMÆRK: '" + Sti(r.gameObject) + "' bruger stadig " + mp);
                    }
            return n;
        }

        static void LavErstatningshav(Scene scene, Vector3 pos, StringBuilder log)
        {
            const string matPath = "Assets/Materials/Hav (erstatter Crest).mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                // Standard med vilje: konverteren tager den med over til URP Lit.
                var urp = Shader.Find("Universal Render Pipeline/Lit");
                var shader = GraphicsSettings.currentRenderPipeline != null && urp != null ? urp : Shader.Find("Standard");
                mat = new Material(shader) { name = "Hav (erstatter Crest)" };
                var farve = new Color(0.05f, 0.27f, 0.40f, 1f);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", farve);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", farve);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.9f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.9f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
                AssetDatabase.CreateAsset(mat, matPath);
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Undo.RegisterCreatedObjectUndo(go, "Hav");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.name = "Hav (erstatter Crest)";
            go.transform.position = new Vector3(pos.x, pos.y, pos.z);
            go.transform.localScale = new Vector3(1000f, 1f, 1000f); // 10 km på hver led
            // Crest-havet havde ingen collider. Det bevarer vi.
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            log.AppendLine("  lavet '" + go.name + "' ved y=" + F(pos.y) + " med " + matPath);
        }

        // =====================================================================
        // 3. Efterkontrol og reparation
        // =====================================================================

        [MenuItem("Tools/AI/URP/3 · Efterkontrol og reparation", false, 402)]
        static void Efterkontrol()
        {
            var sb = new StringBuilder();
            sb.AppendLine("URP-efterkontrol  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();

            // --- pipeline ---
            var rp = GraphicsSettings.defaultRenderPipeline;
            sb.AppendLine("## Pipeline");
            sb.AppendLine("Graphics: " + Beskriv(rp));
            var navne = QualitySettings.names;
            for (int i = 0; i < navne.Length; i++)
                sb.AppendLine("Quality " + i + " " + navne[i] + ": " + Beskriv(QualitySettings.GetRenderPipelineAssetAt(i)));
            var assets = new HashSet<RenderPipelineAsset>();
            if (rp != null) assets.Add(rp);
            for (int i = 0; i < navne.Length; i++) { var a = QualitySettings.GetRenderPipelineAssetAt(i); if (a != null) assets.Add(a); }
            foreach (var a in assets) sb.AppendLine(Renderere(a));
            sb.AppendLine();

            // Konverteren tildeler pr. kvalitetsniveau og kan lade Graphics stå tom.
            var aktiv = GraphicsSettings.currentRenderPipeline;
            sb.AppendLine("Aktiv nu (currentRenderPipeline): " + Beskriv(aktiv));
            bool urpAktiv = aktiv != null && aktiv.GetType().Name == "UniversalRenderPipelineAsset";
            if (!urpAktiv)
            {
                sb.AppendLine("URP er ikke tildelt i Graphics. Reparation springes over - kør konverteren først.");
            }

            // --- hvad build-scenerne bruger ---
            var scener = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
            var iBrug = new HashSet<string>(AssetDatabase.GetDependencies(scener, true));

            // --- snapshot ---
            var snap = LaesSnapshot();
            sb.AppendLine("Snapshot: " + (snap.Count > 0 ? snap.Count + " materialer" : "MANGLER - teksturreparation er slået fra"));
            sb.AppendLine();

            var kategori = new Dictionary<string, int>();
            var repareret = new List<string>();
            var seHer = new List<string>();
            var shaderTekst = new Dictionary<string, string>();

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                if (p.StartsWith("Assets/crest/", StringComparison.OrdinalIgnoreCase)) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (mat == null) continue;
                bool build = iBrug.Contains(p);
                string tag = build ? "[BUILD] " : "        ";
                try
                {
                    snap.TryGetValue(p, out var s);
                    var sh = mat.shader;
                    var shNavn = sh != null ? sh.name : "(ingen)";
                    var shSti = sh != null ? AssetDatabase.GetAssetPath(sh) : "";

                    if (urpAktiv)
                    {
                        // 2D-fælden: Standard landet på Mesh2D i et 3D-projekt.
                        if (shNavn.StartsWith("Universal Render Pipeline/2D/", StringComparison.Ordinal) &&
                            (s == null || s.Shader.IndexOf("Sprite", StringComparison.OrdinalIgnoreCase) < 0))
                        {
                            if (TilUrpLit(mat, s)) { repareret.Add(tag + p + "  (2D-shader -> URP Lit)"); shNavn = mat.shader.name; }
                        }
                        // Gaias PW_General er surface shaders - de skal over i hånden.
                        else if (shSti.IndexOf("/Gaia/Shaders/PW General/PW_General_", StringComparison.Ordinal) >= 0)
                        {
                            if (TilUrpLit(mat, s)) { repareret.Add(tag + p + "  (Gaia PW_General -> URP Lit)"); shNavn = mat.shader.name; }
                        }
                        // Konverteret, men mistede den kildetekstur eller farve?
                        else if (shNavn.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) && s != null)
                        {
                            var hvad = GendanBasis(mat, s);
                            if (hvad.Length > 0) repareret.Add(tag + p + "  (" + hvad + ")");
                        }
                    }

                    var kat = Kategori(mat.shader, shaderTekst);
                    kategori[kat] = kategori.TryGetValue(kat, out var k) ? k + 1 : 1;
                    if (kat.StartsWith("SKAL SES PÅ", StringComparison.Ordinal))
                        seHer.Add(tag + p + "  ->  " + mat.shader.name);
                }
                catch (Exception e) { seHer.Add(tag + p + "  FEJL: " + e.Message); }
            }
            AssetDatabase.SaveAssets();

            sb.AppendLine("## Materialer pr. kategori");
            foreach (var kv in kategori.OrderByDescending(x => x.Value))
                sb.AppendLine(kv.Value.ToString().PadLeft(5) + "  " + kv.Key);
            sb.AppendLine();
            sb.AppendLine("## Repareret denne kørsel (" + repareret.Count + ")");
            foreach (var r in repareret.OrderBy(x => x)) sb.AppendLine(r);
            sb.AppendLine();
            sb.AppendLine("## Skal ses på (" + seHer.Count + ", heraf " + seHer.Count(x => x.StartsWith("[BUILD]")) + " brugt i build)");
            foreach (var r in seHer.OrderBy(x => x.StartsWith("[BUILD]") ? 0 : 1).ThenBy(x => x)) sb.AppendLine(r);
            sb.AppendLine();

            // --- modeller med indlejrede materialer ---
            var indlejret = ModellerMedIndlejredeMaterialer(iBrug);
            sb.AppendLine("## Modeller i build med indlejrede materialer (" + indlejret.Count + ")");
            sb.AppendLine("Konverteren rører dem ikke. Kør punkt 4 efter URP er tildelt.");
            foreach (var m in indlejret.Take(300)) sb.AppendLine("  " + m);

            File.WriteAllText(AiBridge.PathFor("urp-efterkontrol.txt"), sb.ToString());
            Debug.Log("[URP] Efterkontrol skrevet til .ai/urp-efterkontrol.txt (" + repareret.Count + " repareret, " + seHer.Count + " skal ses på)");
        }

        static string Kategori(Shader sh, Dictionary<string, string> cache)
        {
            if (sh == null) return "SKAL SES PÅ: ingen shader";
            var n = sh.name;
            if (n == "Hidden/InternalErrorShader") return "SKAL SES PÅ: fejl-shader (magenta)";
            if (n.StartsWith("Universal Render Pipeline/2D/", StringComparison.Ordinal)) return "SKAL SES PÅ: 2D-shader i 3D-projekt";
            if (n.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal)) return "URP";
            if (n.StartsWith("Shader Graphs/", StringComparison.Ordinal)) return "Shader Graph";
            if (n.StartsWith("Skybox/", StringComparison.Ordinal)) return "Skybox (virker i URP)";
            if (n.StartsWith("TextMeshPro/", StringComparison.Ordinal)) return "TextMesh Pro (virker i URP)";
            if (n.StartsWith("GUI/", StringComparison.Ordinal) || n.StartsWith("UI/", StringComparison.Ordinal)) return "UI (virker i URP)";

            var sti = AssetDatabase.GetAssetPath(sh);
            if (sti.StartsWith("Assets/", StringComparison.Ordinal) && sti.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
            {
                if (!cache.TryGetValue(sti, out var txt))
                {
                    try { txt = File.ReadAllText(sti); } catch { txt = ""; }
                    cache[sti] = txt;
                }
                if (txt.Contains("#pragma surface")) return "SKAL SES PÅ: surface shader (tegnes ikke i URP)";
                if (txt.Contains("GrabPass")) return "SKAL SES PÅ: GrabPass (findes ikke i URP)";
                if (txt.Contains("\"LightMode\"") && !txt.Contains("UniversalForward") && !txt.Contains("SRPDefaultUnlit"))
                    return "SKAL SES PÅ: Built-in-lyspas (ForwardBase o.l.)";
                return "Egen unlit-shader (burde virke i URP - se efter i headset)";
            }
            return "SKAL SES PÅ: indbygget Built-in-shader (" + n + ")";
        }

        // Skifter til URP Lit og lægger kildeværdierne på igen. Uden snapshot bruges
        // materialets egne værdier, læst FØR shaderen skiftes.
        static bool TilUrpLit(Material mat, Snap s)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return false;
            if (s == null) s = Snap.Fra(mat);
            Undo.RecordObject(mat, "URP Lit");
            mat.shader = lit;
            Anvend(mat, s, true);
            EditorUtility.SetDirty(mat);
            return true;
        }

        static string GendanBasis(Material mat, Snap s)
        {
            var gjort = new List<string>();
            var main = s.Tex("_MainTex");
            if (main != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") == null)
            {
                mat.SetTexture("_BaseMap", main);
                mat.SetTextureScale("_BaseMap", s.Scale("_MainTex"));
                mat.SetTextureOffset("_BaseMap", s.Offset("_MainTex"));
                gjort.Add("_BaseMap");
            }
            if (s.Colors.TryGetValue("_Color", out var c) && mat.HasProperty("_BaseColor"))
            {
                var nu = mat.GetColor("_BaseColor");
                if (nu == Color.white && c != Color.white) { mat.SetColor("_BaseColor", c); gjort.Add("_BaseColor"); }
            }
            var bump = s.Tex("_BumpMap");
            if (bump != null && mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") == null)
            {
                mat.SetTexture("_BumpMap", bump); mat.EnableKeyword("_NORMALMAP"); gjort.Add("_BumpMap");
            }
            if (gjort.Count > 0) EditorUtility.SetDirty(mat);
            return string.Join(", ", gjort.ToArray());
        }

        static void Anvend(Material mat, Snap s, bool fuld)
        {
            var main = s.Tex("_MainTex");
            if (main != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", main);
                mat.SetTextureScale("_BaseMap", s.Scale("_MainTex"));
                mat.SetTextureOffset("_BaseMap", s.Offset("_MainTex"));
            }
            if (s.Colors.TryGetValue("_Color", out var c) && mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (!fuld) return;

            var bump = s.Tex("_BumpMap");
            if (bump != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", bump); mat.EnableKeyword("_NORMALMAP");
                if (s.Floats.TryGetValue("_BumpScale", out var bs) && mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bs);
            }
            var mg = s.Tex("_MetallicGlossMap");
            if (mg != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", mg); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (s.Floats.TryGetValue("_Metallic", out var met) && mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", met);
            float glat;
            if (mg != null && s.Floats.TryGetValue("_GlossMapScale", out var gms)) glat = gms;
            else if (!s.Floats.TryGetValue("_Glossiness", out glat)) glat = 0.5f;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", glat);

            var occ = s.Tex("_OcclusionMap");
            if (occ != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", occ); mat.EnableKeyword("_OCCLUSIONMAP");
                if (s.Floats.TryGetValue("_OcclusionStrength", out var os) && mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", os);
            }
            var em = s.Tex("_EmissionMap");
            s.Colors.TryGetValue("_EmissionColor", out var emc);
            if ((em != null || emc.maxColorComponent > 0.001f) && mat.HasProperty("_EmissionColor"))
            {
                if (em != null && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", em);
                mat.SetColor("_EmissionColor", emc);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            // Cutout (Standard _Mode 1, eller en _Cutoff-shader som PW_General) -> alpha clip.
            s.Floats.TryGetValue("_Mode", out var mode);
            bool cutout = Mathf.RoundToInt(mode) == 1 || (s.Shader.Contains("PW_General") && s.Floats.ContainsKey("_Cutoff") && s.Floats["_Cutoff"] > 0.01f);
            if (cutout && mat.HasProperty("_AlphaClip"))
            {
                mat.SetFloat("_AlphaClip", 1f);
                if (s.Floats.TryGetValue("_Cutoff", out var cut) && mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cut);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
        }

        static List<string> ModellerMedIndlejredeMaterialer(HashSet<string> iBrug)
        {
            var res = new List<string>();
            foreach (var p in iBrug)
            {
                if (!(AssetImporter.GetAtPath(p) is ModelImporter mi)) continue;
                if (mi.materialImportMode == ModelImporterMaterialImportMode.None) continue;
                if (mi.materialLocation == ModelImporterMaterialLocation.External) continue;
                var remaps = mi.GetExternalObjectMap().Keys.Count(k => k.type == typeof(Material));
                var indlejrede = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Material>().Count();
                if (indlejrede > remaps) res.Add(p + "  (" + indlejrede + " materialer, " + remaps + " remappet)");
            }
            res.Sort();
            return res;
        }

        // =====================================================================
        // 4. Genimporter modeller
        // =====================================================================

        [MenuItem("Tools/AI/URP/4 · Genimporter modeller med indlejrede materialer", false, 403)]
        static void Genimporter()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null || rp.GetType().Name != "UniversalRenderPipelineAsset")
            {
                EditorUtility.DisplayDialog("Genimporter", "URP skal være tildelt først, ellers bliver materialerne lavet til Built-in igen.", "OK");
                return;
            }
            var scener = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
            var iBrug = new HashSet<string>(AssetDatabase.GetDependencies(scener, true));
            var liste = ModellerMedIndlejredeMaterialer(iBrug).Select(l => l.Substring(0, l.IndexOf("  (", StringComparison.Ordinal))).ToList();
            if (!EditorUtility.DisplayDialog("Genimporter", liste.Count + " modeller genimporteres. Det kan tage et par minutter.", "Kør", "Annuller"))
                return;
            var sb = new StringBuilder();
            sb.AppendLine("Genimport  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < liste.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Genimporter", liste[i], (float)i / liste.Count)) break;
                    try { AssetDatabase.ImportAsset(liste[i], ImportAssetOptions.ForceUpdate); sb.AppendLine("  " + liste[i]); }
                    catch (Exception e) { sb.AppendLine("  FEJL " + liste[i] + ": " + e.Message); }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }
            File.WriteAllText(AiBridge.PathFor("urp-genimport.txt"), sb.ToString());
            Debug.Log("[URP] " + liste.Count + " modeller genimporteret. Se .ai/urp-genimport.txt");
        }

        // =====================================================================
        // 5. Unitys indbyggede materialer (erstatter Readonly Material Converter)
        // =====================================================================

        [MenuItem("Tools/AI/URP/5 · Erstat Unitys indbyggede materialer i build", false, 404)]
        static void ErstatIndbyggede()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null || rp.GetType().Name != "UniversalRenderPipelineAsset")
            {
                EditorUtility.DisplayDialog("Indbyggede materialer", "URP skal være aktiv først.", "OK");
                return;
            }
            var lit = rp.defaultMaterial;
            var partikel = rp.defaultParticleMaterial;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var sb = new StringBuilder();
            sb.AppendLine("Indbyggede materialer  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Lit -> " + (lit != null ? lit.name : "NULL") + ",  partikler -> " + (partikel != null ? partikel.name : "NULL"));
            sb.AppendLine();
            int total = 0;

            var scener = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
            var iBrug = AssetDatabase.GetDependencies(scener, true);
            foreach (var p in iBrug.Where(x => x.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x))
            {
                GameObject root = null;
                try
                {
                    root = PrefabUtility.LoadPrefabContents(p);
                    var log = new StringBuilder();
                    int n = ErstatI(root, lit, partikel, log, false);
                    if (n > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, p);
                        sb.AppendLine("## " + p + "  (" + n + ")"); sb.Append(log);
                        total += n;
                    }
                }
                catch (Exception e) { sb.AppendLine("FEJL " + p + ": " + e.Message); }
                finally { if (root != null) PrefabUtility.UnloadPrefabContents(root); }
            }

            foreach (var path in scener)
            {
                try
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var log = new StringBuilder();
                    int n = 0;
                    foreach (var root in scene.GetRootGameObjects()) n += ErstatI(root, lit, partikel, log, true);
                    if (n > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                        sb.AppendLine("## " + path + "  (" + n + ", gemt)"); sb.Append(log);
                    }
                    else sb.AppendLine("   " + path + ": ingen");
                    total += n;
                }
                catch (Exception e) { sb.AppendLine("FEJL " + path + ": " + e.Message); }
            }
            try { if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup); } catch { }

            sb.AppendLine();
            sb.AppendLine("I alt " + total + " materialepladser skiftet.");
            File.WriteAllText(AiBridge.PathFor("urp-indbyggede.txt"), sb.ToString());
            Debug.Log("[URP] " + total + " indbyggede materialer skiftet. Se .ai/urp-indbyggede.txt");
        }

        static bool ErIndbyggetBuiltin(Material m)
        {
            if (m == null || m.shader == null) return false;
            var p = AssetDatabase.GetAssetPath(m);
            if (p != "Resources/unity_builtin_extra" && p != "Library/unity default resources") return false;
            var n = m.shader.name;
            return n.StartsWith("Standard", StringComparison.Ordinal) || n.StartsWith("Legacy Shaders/", StringComparison.Ordinal) ||
                   n.StartsWith("Particles/Standard", StringComparison.Ordinal) || n.StartsWith("Mobile/", StringComparison.Ordinal);
        }

        static int ErstatI(GameObject root, Material lit, Material partikel, StringBuilder log, bool iScene)
        {
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool aendret = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!ErIndbyggetBuiltin(mats[i])) continue;
                    var ny = r is ParticleSystemRenderer ? partikel : lit;
                    if (ny == null) continue;
                    // Prefab'erne rettes først, så scenerne for det meste kun har deres egne objekter tilbage.
                    log.AppendLine("  " + Sti(r.gameObject) + " [" + i + "] " + mats[i].name + " -> " + ny.name);
                    mats[i] = ny; aendret = true; n++;
                }
                if (aendret)
                {
                    if (iScene) Undo.RecordObject(r, "URP-materiale");
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                }
            }
            return n;
        }

        // =====================================================================
        // 6. Det konverteren sprang over: partikler, Standard, Legacy, Mobile
        // =====================================================================

        [MenuItem("Tools/AI/URP/6 · Konverter resten (partikler, Standard, Legacy)", false, 405)]
        static void KonverterResten()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null || rp.GetType().Name != "UniversalRenderPipelineAsset")
            {
                EditorUtility.DisplayDialog("Konverter resten", "URP skal være aktiv først.", "OK");
                return;
            }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var partikel = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var sky6 = Shader.Find("Skybox/6 Sided");
            var snap = LaesSnapshot();
            var sb = new StringBuilder();
            sb.AppendLine("Konverter resten  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Keyword-opsætning via URP's egen GUI-kode: " + (FindKeywordSetup("BaseShaderGUI") != null ? "ja" : "NEJ - manuel"));
            sb.AppendLine();
            int n = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (mat == null || mat.shader == null) continue;
                var navn = mat.shader.name;
                var shSti = AssetDatabase.GetAssetPath(mat.shader);
                // Kun Unitys egne Built-in-shadere, og surface shaders i projektet (ikke AZURE - den gen-importeres).
                bool indbygget = shSti == "Resources/unity_builtin_extra" || shSti.StartsWith("Library/", StringComparison.Ordinal) || string.IsNullOrEmpty(shSti);
                bool egenSurface = shSti.StartsWith("Assets/", StringComparison.Ordinal) && !shSti.StartsWith("Assets/AZURE Nature/", StringComparison.Ordinal)
                                   && shSti.EndsWith(".shader", StringComparison.OrdinalIgnoreCase) && SafeRead(shSti).Contains("#pragma surface");
                if (!indbygget && !egenSurface) continue;
                if (navn.StartsWith("Skybox/", StringComparison.Ordinal) || navn.StartsWith("UI/", StringComparison.Ordinal) ||
                    navn.StartsWith("GUI/", StringComparison.Ordinal) || navn.StartsWith("Sprites/", StringComparison.Ordinal) ||
                    navn.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) || navn.StartsWith("Hidden/", StringComparison.Ordinal))
                    continue;

                try
                {
                    Undo.RecordObject(mat, "URP");
                    string resultat;
                    if (navn.IndexOf("Particles/", StringComparison.Ordinal) >= 0 && partikel != null)
                        resultat = TilPartikel(mat, partikel);
                    else if (navn == "Mobile/Skybox" && sky6 != null)
                    {
                        mat.shader = sky6; resultat = "Skybox/6 Sided";
                    }
                    else if (navn.StartsWith("Nature/Terrain/", StringComparison.Ordinal))
                    {
                        var terr = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                        if (terr == null) continue;
                        mat.shader = terr; resultat = "URP Terrain/Lit";
                    }
                    else if (navn.StartsWith("Unlit/", StringComparison.Ordinal) && unlit != null)
                        resultat = TilUnlit(mat, unlit);
                    else if (lit != null)
                    {
                        snap.TryGetValue(p, out var s);
                        if (s == null) s = Snap.Fra(mat);
                        // Standards gennemsigtighed (_Mode 2 fade, 3 transparent) læses FØR shaderen skiftes.
                        s.Floats.TryGetValue("_Mode", out var mode);
                        mat.shader = lit;
                        Anvend(mat, s, true);
                        int m = Mathf.RoundToInt(mode);
                        if (m == 2 || m == 3) { SaetGennemsigtig(mat, m == 3 ? 1 : 0); }
                        KoerKeywordSetup(mat, false);
                        resultat = "URP Lit" + (m == 1 ? " (cutout)" : m == 2 ? " (fade)" : m == 3 ? " (transparent)" : "");
                    }
                    else continue;
                    EditorUtility.SetDirty(mat);
                    sb.AppendLine("  " + p + "  " + navn + " -> " + resultat);
                    n++;
                }
                catch (Exception e) { sb.AppendLine("  FEJL " + p + ": " + e.Message); }
            }
            AssetDatabase.SaveAssets();
            sb.AppendLine();
            sb.AppendLine(n + " materialer konverteret.");
            File.WriteAllText(AiBridge.PathFor("urp-resten.txt"), sb.ToString());
            Debug.Log("[URP] " + n + " materialer konverteret. Se .ai/urp-resten.txt");
        }

        static string TilPartikel(Material mat, Shader partikel)
        {
            var navn = mat.shader.name;
            Texture tex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            var sc = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
            var of = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
            // Legacy-partikler ganger _TintColor med 2. Mobile-partikler har ingen tint.
            Color farve = Color.white;
            if (mat.HasProperty("_TintColor")) { var t = mat.GetColor("_TintColor"); farve = new Color(t.r * 2f, t.g * 2f, t.b * 2f, Mathf.Clamp01(t.a * 2f)); }
            else if (mat.HasProperty("_Color")) farve = mat.GetColor("_Color");

            int blend; string hvad;
            if (navn.IndexOf("Multiply", StringComparison.Ordinal) >= 0) { blend = 3; hvad = "multiply"; }
            else if (navn.IndexOf("Additive", StringComparison.Ordinal) >= 0) { blend = 2; hvad = "additiv"; }
            else if (navn.IndexOf("Premultiply", StringComparison.Ordinal) >= 0) { blend = 1; hvad = "premultiply"; }
            else { blend = 0; hvad = "alpha"; }

            mat.shader = partikel;
            if (tex != null && mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", sc); mat.SetTextureOffset("_BaseMap", of); }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", farve);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Legacy-partikler var tosidede
            SaetGennemsigtig(mat, blend);
            KoerKeywordSetup(mat, true);
            return "Particles/Unlit (" + hvad + ")";
        }

        static string TilUnlit(Material mat, Shader unlit)
        {
            Texture tex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            var farve = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            mat.shader = unlit;
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", farve);
            KoerKeywordSetup(mat, false);
            return "URP Unlit";
        }

        // blend: 0 alpha, 1 premultiply, 2 additiv, 3 multiply. Sætter også de afledte
        // værdier i hånden, så resultatet holder selv hvis URP's GUI-kode ikke findes.
        static void SaetGennemsigtig(Material mat, int blend)
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", blend);
            var src = blend == 3 ? BlendMode.DstColor : blend == 1 ? BlendMode.One : BlendMode.SrcAlpha;
            var dst = blend == 3 ? BlendMode.Zero : blend == 2 ? BlendMode.One : BlendMode.OneMinusSrcAlpha;
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)src);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)dst);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (blend == 1) mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            if (blend == 3) mat.EnableKeyword("_ALPHAMODULATE_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        static System.Reflection.MethodInfo FindKeywordSetup(string typeNavn)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("UnityEditor.Rendering.Universal.ShaderGUI." + typeNavn, false);
                if (t == null) continue;
                foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
                {
                    if (m.Name != "SetMaterialKeywords") continue;
                    var ps = m.GetParameters();
                    if (ps.Length >= 1 && ps[0].ParameterType == typeof(Material) && ps.Skip(1).All(x => x.HasDefaultValue || !x.ParameterType.IsValueType))
                        return m;
                }
            }
            return null;
        }

        static void KoerKeywordSetup(Material mat, bool partikel)
        {
            try
            {
                var basis = FindKeywordSetup("BaseShaderGUI");
                if (basis != null)
                {
                    var args = basis.GetParameters().Select((x, i) => i == 0 ? (object)mat : (x.HasDefaultValue ? x.DefaultValue : null)).ToArray();
                    basis.Invoke(null, args);
                }
                if (partikel)
                {
                    var pg = FindKeywordSetup("ParticleGUI");
                    if (pg != null)
                    {
                        var args = pg.GetParameters().Select((x, i) => i == 0 ? (object)mat : (x.HasDefaultValue ? x.DefaultValue : null)).ToArray();
                        pg.Invoke(null, args);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[URP] keyword-opsætning fejlede for " + mat.name + ": " + e.Message); }
        }

        static string SafeRead(string p) { try { return File.ReadAllText(p); } catch { return ""; } }

        // =====================================================================
        // 7. Terræn (MapMagic) og tekstrapport
        // =====================================================================

        [MenuItem("Tools/AI/URP/7 · Ret terræn og skriv tekstrapport", false, 406)]
        static void TerraenOgTekst()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null || rp.GetType().Name != "UniversalRenderPipelineAsset")
            {
                EditorUtility.DisplayDialog("Terræn", "URP skal være aktiv først.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var sb = new StringBuilder();
            sb.AppendLine("Terræn og tekst  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();

            // MapMagic (og andre værktøjer) spørger GraphicsSettings.defaultRenderPipeline.
            // Står den tom, tror de at projektet er Built-in. Kvalitetsniveauerne vinder stadig.
            if (GraphicsSettings.defaultRenderPipeline == null)
            {
                var pcvr = QualitySettings.GetRenderPipelineAssetAt(0) ?? rp;
                GraphicsSettings.defaultRenderPipeline = pcvr;
                AssetDatabase.SaveAssets();
                sb.AppendLine("Graphics > Default Render Pipeline sat til '" + pcvr.name + "'. HUSK File > Save Project.");
            }
            else sb.AppendLine("Graphics > Default Render Pipeline: " + GraphicsSettings.defaultRenderPipeline.name);
            var terrMat = GraphicsSettings.defaultRenderPipeline.defaultTerrainMaterial;
            sb.AppendLine("URP-terrænmateriale: " + (terrMat != null ? terrMat.name + " (" + terrMat.shader.name + ")" : "NULL"));
            sb.AppendLine();

            var setup = EditorSceneManager.GetSceneManagerSetup();
            var tekst = new StringBuilder();
            var stereoCache = new Dictionary<Shader, string>();
            foreach (var path in EditorBuildSettings.scenes.Select(x => x.path))
            {
                try
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    int n = 0;
                    foreach (var root in scene.GetRootGameObjects())
                    {
                        // Terræner
                        foreach (var t in root.GetComponentsInChildren<Terrain>(true))
                        {
                            var m = t.materialTemplate;
                            bool ok = m != null && m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal);
                            sb.AppendLine("  " + path + "  terræn '" + Sti(t.gameObject) + "': " +
                                          (m == null ? "intet materiale" : m.name + " / " + (m.shader != null ? m.shader.name : "?")) + (ok ? "  OK" : ""));
                            if (!ok && terrMat != null)
                            {
                                Undo.RecordObject(t, "URP-terræn");
                                t.materialTemplate = terrMat;
                                EditorUtility.SetDirty(t);
                                sb.AppendLine("      -> " + terrMat.name);
                                n++;
                            }
                        }
                        // MapMagic gemmer sit eget terrænmateriale og sætter det på nye fliser.
                        foreach (var c in root.GetComponentsInChildren<Component>(true))
                        {
                            if (c == null || c.GetType().Name != "MapMagicObject") continue;
                            var tsF = c.GetType().GetField("terrainSettings");
                            var ts = tsF != null ? tsF.GetValue(c) : null;
                            var mF = ts != null ? ts.GetType().GetField("material") : null;
                            if (mF == null) { sb.AppendLine("  MapMagic: kunne ikke finde terrainSettings.material"); continue; }
                            var gammel = mF.GetValue(ts) as Material;
                            sb.AppendLine("  " + path + "  MapMagic '" + Sti(c.gameObject) + "': " +
                                          (gammel == null ? "intet" : gammel.name + " / " + (gammel.shader != null ? gammel.shader.name : "?")));
                            if (terrMat != null && (gammel == null || gammel.shader == null || !gammel.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal)))
                            {
                                Undo.RecordObject(c, "URP-terræn");
                                mF.SetValue(ts, terrMat);
                                EditorUtility.SetDirty(c);
                                sb.AppendLine("      -> " + terrMat.name);
                                n++;
                            }
                        }
                        // Tekst
                        foreach (var c in root.GetComponentsInChildren<Component>(true))
                        {
                            if (c == null) continue;
                            var tn = c.GetType().Name;
                            if (tn != "Text" && tn != "TextMeshPro" && tn != "TextMeshProUGUI" && tn != "TextMesh") continue;
                            Material mat = null;
                            var mr = c.GetComponent<Renderer>();
                            var pr = c.GetType().GetProperty("materialForRendering") ?? c.GetType().GetProperty("fontSharedMaterial");
                            try { if (pr != null) mat = pr.GetValue(c, null) as Material; } catch { }
                            if (mat == null && mr != null) mat = mr.sharedMaterial;
                            var canvas = c.GetComponentInParent<Canvas>(true);
                            string cv = canvas == null ? "ingen canvas" :
                                "canvas " + canvas.rootCanvas.renderMode + (canvas.rootCanvas.worldCamera != null ? " cam=" + canvas.rootCanvas.worldCamera.name : "");
                            string shn = mat != null && mat.shader != null ? mat.shader.name : "(intet materiale)";
                            string st = mat != null && mat.shader != null ? Stereo(mat.shader, stereoCache) : "?";
                            bool aktiv = c.gameObject.activeInHierarchy;
                            tekst.AppendLine((st.StartsWith("NEJ", StringComparison.Ordinal) ? "!! " : "   ") +
                                             Path.GetFileNameWithoutExtension(path) + "  " + tn + " '" + Sti(c.gameObject) + "'" + (aktiv ? "" : " (inaktiv)") +
                                             "  shader=" + shn + "  stereo=" + st + "  " + cv);
                        }
                    }
                    if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); sb.AppendLine("  gemt: " + path); }
                }
                catch (Exception e) { sb.AppendLine("FEJL " + path + ": " + e.Message); }
            }
            try { if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup); } catch { }

            sb.AppendLine();
            sb.AppendLine("## Tekst i build-scenerne  (!! = shaderen mangler stereo-makroer og tegnes kun i venstre øje)");
            sb.Append(tekst);
            File.WriteAllText(AiBridge.PathFor("urp-terraen-tekst.txt"), sb.ToString());
            Debug.Log("[URP] Terræn rettet og tekstrapport skrevet. Se .ai/urp-terraen-tekst.txt");
        }

        static string Stereo(Shader sh, Dictionary<Shader, string> cache)
        {
            if (cache.TryGetValue(sh, out var v)) return v;
            var sti = AssetDatabase.GetAssetPath(sh);
            string res;
            if (string.IsNullOrEmpty(sti) || sti.StartsWith("Resources/", StringComparison.Ordinal) || sti.StartsWith("Library/", StringComparison.Ordinal))
                res = "indbygget";
            else
            {
                string txt;
                try { txt = File.ReadAllText(Path.GetFullPath(sti)); } catch { txt = null; }
                if (txt == null) res = "?";
                else if (sti.EndsWith(".shadergraph", StringComparison.OrdinalIgnoreCase)) res = "shadergraph";
                else
                {
                    bool o = txt.Contains("UNITY_VERTEX_OUTPUT_STEREO");
                    bool i = txt.Contains("UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO");
                    bool id = txt.Contains("UNITY_SETUP_INSTANCE_ID");
                    res = (o && i && id) ? "ja" : "NEJ (" + (o ? "" : "OUTPUT_STEREO ") + (i ? "" : "INITIALIZE ") + (id ? "" : "SETUP_INSTANCE_ID") + ") " + sti;
                }
            }
            cache[sh] = res;
            return res;
        }

        // =====================================================================
        // 8. Quest-tuning
        // =====================================================================

        [MenuItem("Tools/AI/URP/8 · Tilpas Quest-assettet til standalone", false, 407)]
        static void QuestTuning()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Quest-tuning  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();
            int questIdx = Array.IndexOf(QualitySettings.names, "Quest");
            var quest = questIdx >= 0 ? QualitySettings.GetRenderPipelineAssetAt(questIdx) : null;
            if (quest == null) { EditorUtility.DisplayDialog("Quest-tuning", "Fandt ikke et URP-asset på kvalitetsniveauet 'Quest'.", "OK"); return; }

            // HDR fra og MSAA 4x er Metas anbefaling til Quest. Skygger m.m. lod konverteren allerede sparsomme.
            SaetFelt(quest, "m_SupportsHDR", 0, sb);
            SaetFelt(quest, "m_MSAA", 4, sb);
            SaetFelt(quest, "m_RequireOpaqueTexture", 0, sb);
            SaetFelt(quest, "m_RequireDepthTexture", 0, sb);
            SaetFelt(quest, "m_RenderScale", 1f, sb);

            // Rendereren (delt med PCVR): "Always" giver en ekstra fuldskærmskopi pr. frame. Auto er standard.
            var so = new SerializedObject(quest);
            var list = so.FindProperty("m_RendererDataList");
            for (int i = 0; list != null && i < list.arraySize; i++)
            {
                var r = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (r != null) SaetFelt(r, "m_IntermediateTextureMode", 0, sb);
            }
            AssetDatabase.SaveAssets();

            // Editoren skal bruge det kvalitetsniveau, build target'et selv ville vælge.
            var bt = EditorUserBuildSettings.activeBuildTarget;
            int oensket = bt == BuildTarget.Android ? questIdx : Array.IndexOf(QualitySettings.names, "PCVR");
            if (oensket >= 0 && QualitySettings.GetQualityLevel() != oensket)
            {
                QualitySettings.SetQualityLevel(oensket, true);
                sb.AppendLine("Editorens kvalitetsniveau sat til '" + QualitySettings.names[oensket] + "' (build target " + bt + ").");
            }
            else sb.AppendLine("Editorens kvalitetsniveau: " + QualitySettings.names[QualitySettings.GetQualityLevel()]);

            sb.AppendLine();
            sb.AppendLine("HUSK File > Save Project.");
            File.WriteAllText(AiBridge.PathFor("urp-quest.txt"), sb.ToString());
            Debug.Log("[URP] Quest-assettet tilpasset. Se .ai/urp-quest.txt");
        }

        static void SaetFelt(UnityEngine.Object o, string felt, float vaerdi, StringBuilder sb)
        {
            var so = new SerializedObject(o);
            var p = so.FindProperty(felt);
            if (p == null) { sb.AppendLine("  " + o.name + "." + felt + ": FINDES IKKE - sæt det i inspectoren"); return; }
            string foer;
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: foer = p.boolValue ? "1" : "0"; p.boolValue = vaerdi != 0f; break;
                case SerializedPropertyType.Float: foer = p.floatValue.ToString(Inv); p.floatValue = vaerdi; break;
                case SerializedPropertyType.Enum: foer = p.intValue.ToString(); p.intValue = (int)vaerdi; break;
                default: foer = p.intValue.ToString(); p.intValue = (int)vaerdi; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(o);
            // Læs tilbage, så loggen viser hvad der faktisk står.
            var tjek = new SerializedObject(o).FindProperty(felt);
            string efter = tjek.propertyType == SerializedPropertyType.Boolean ? (tjek.boolValue ? "1" : "0")
                         : tjek.propertyType == SerializedPropertyType.Float ? tjek.floatValue.ToString(Inv) : tjek.intValue.ToString();
            sb.AppendLine("  " + o.name + "." + felt + ": " + foer + " -> " + efter);
        }

        // =====================================================================
        // Hjælpere
        // =====================================================================

        sealed class Snap
        {
            public string Shader = "";
            public Dictionary<string, string> Texs = new Dictionary<string, string>();
            public Dictionary<string, Color> Colors = new Dictionary<string, Color>();
            public Dictionary<string, float> Floats = new Dictionary<string, float>();

            public Texture Tex(string prop)
            {
                if (!Texs.TryGetValue(prop, out var v)) return null;
                var id = v.Split('|')[0].Split(':');
                var path = AssetDatabase.GUIDToAssetPath(id[0]);
                if (string.IsNullOrEmpty(path)) return null;
                long lid; long.TryParse(id[1], NumberStyles.Integer, Inv, out lid);
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    string g; long l;
                    if (o is Texture t && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out g, out l) && l == lid) return t;
                }
                return AssetDatabase.LoadAssetAtPath<Texture>(path);
            }
            public Vector2 Scale(string prop) { return V2(prop, 1, Vector2.one); }
            public Vector2 Offset(string prop) { return V2(prop, 2, Vector2.zero); }
            Vector2 V2(string prop, int idx, Vector2 def)
            {
                if (!Texs.TryGetValue(prop, out var v)) return def;
                var parts = v.Split('|');
                if (parts.Length <= idx) return def;
                var xy = parts[idx].Split(',');
                return new Vector2(P(xy[0]), P(xy[1]));
            }

            public static Snap Fra(Material m)
            {
                var s = new Snap { Shader = m.shader != null ? m.shader.name : "" };
                foreach (var t in TexProps)
                {
                    if (!m.HasProperty(t)) continue;
                    var tex = m.GetTexture(t);
                    string g; long l;
                    if (tex == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(tex, out g, out l)) continue;
                    var sc = m.GetTextureScale(t); var of = m.GetTextureOffset(t);
                    s.Texs[t] = g + ":" + l + "|" + F(sc.x) + "," + F(sc.y) + "|" + F(of.x) + "," + F(of.y);
                }
                foreach (var c in ColorProps) if (m.HasProperty(c)) s.Colors[c] = m.GetColor(c);
                foreach (var f in FloatProps) if (m.HasProperty(f)) s.Floats[f] = m.GetFloat(f);
                return s;
            }
        }

        static Dictionary<string, Snap> LaesSnapshot()
        {
            var res = new Dictionary<string, Snap>();
            var path = AiBridge.PathFor(SnapFile);
            if (!File.Exists(path)) return res;
            foreach (var line in File.ReadAllLines(path))
            {
                var cols = line.Split('\t');
                if (cols.Length < 3) continue;
                var s = new Snap { Shader = cols[1] };
                foreach (var kv in cols[2].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var eq = kv.IndexOf('=');
                    if (eq < 0) continue;
                    var k = kv.Substring(0, eq); var v = kv.Substring(eq + 1);
                    try
                    {
                        if (Array.IndexOf(TexProps, k) >= 0) s.Texs[k] = v;
                        else if (Array.IndexOf(ColorProps, k) >= 0)
                        {
                            var c = v.Split(',');
                            s.Colors[k] = new Color(P(c[0]), P(c[1]), P(c[2]), P(c[3]));
                        }
                        else s.Floats[k] = P(v);
                    }
                    catch { }
                }
                res[cols[0]] = s;
            }
            return res;
        }

        static string Beskriv(RenderPipelineAsset a)
        {
            if (a == null) return "ingen (Built-in / arver Graphics)";
            return a.GetType().Name + " '" + a.name + "'  " + AssetDatabase.GetAssetPath(a);
        }

        static string Renderere(RenderPipelineAsset a)
        {
            try
            {
                // rendererDataList er en ReadOnlySpan i URP 17 og kan ikke læses via reflection.
                var so = new SerializedObject(a);
                var list = so.FindProperty("m_RendererDataList");
                var def = so.FindProperty("m_DefaultRendererIndex");
                if (list == null || !list.isArray) return "  " + a.name + ": renderere ikke læsbare";
                var navne = new List<string>();
                for (int i = 0; i < list.arraySize; i++)
                {
                    var o = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    navne.Add(o != null ? o.name : "NULL");
                }
                return "  " + a.name + ": renderere [" + string.Join(", ", navne.ToArray()) + "], standard=" +
                       (def != null ? def.intValue.ToString() : "?");
            }
            catch (Exception e) { return "  " + a.name + ": " + e.Message; }
        }

        static string Sti(GameObject go)
        {
            var t = go.transform; var s = t.name;
            while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        // =====================================================================
        // 9. Pink materialer inde i modeller (.glb og .fbx, også uden for build)
        // =====================================================================

        static bool ErPink(Material m)
        {
            if (m == null) return false;
            if (m.shader == null) return true;
            var n = m.shader.name;
            return n == "Hidden/InternalErrorShader" || n == "Standard" || n == "Standard (Specular setup)" ||
                   n == "Autodesk Interactive" || n.StartsWith("Legacy Shaders/", StringComparison.Ordinal) ||
                   n.StartsWith("glTF/", StringComparison.Ordinal); // glTFasts Built-in-shadere; URP-udgaven hedder "Shader Graphs/glTF-..."
        }

        static List<string> FilerMedPink()
        {
            return AssetDatabase.FindAssets("t:Material", new[] { "Assets" })
                .Select(g => AssetDatabase.GUIDToAssetPath(g)).Distinct()
                .Where(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Material>().Any(ErPink))
                .OrderBy(p => p, StringComparer.Ordinal).ToList();
        }

        static bool ErMatFil(string p) { return p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase); }

        [MenuItem("Tools/AI/URP/9 · Ret pink modeller (glb og fbx)", false, 408)]
        static void RetPinkModeller()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null || rp.GetType().Name != "UniversalRenderPipelineAsset")
            {
                EditorUtility.DisplayDialog("Ret pink modeller", "URP skal være aktiv først.", "OK");
                return;
            }
            var liste = FilerMedPink().Where(p => !ErMatFil(p)).ToList();
            if (liste.Count > 0 && !EditorUtility.DisplayDialog("Ret pink modeller",
                    liste.Count + " modeller med pink materialer genimporteres.", "Kør", "Annuller"))
                return;
            var sb = new StringBuilder();
            sb.AppendLine("Ret pink modeller  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            try
            {
                for (int i = 0; i < liste.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Ret pink modeller", liste[i], (float)i / liste.Count)) break;
                    try { AssetDatabase.ImportAsset(liste[i], ImportAssetOptions.ForceUpdate); sb.AppendLine("  " + liste[i]); }
                    catch (Exception e) { sb.AppendLine("  FEJL " + liste[i] + ": " + e.Message); }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            var rest = FilerMedPink();
            sb.AppendLine();
            sb.AppendLine("Stadig pink: " + rest.Count);
            foreach (var p in rest)
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Material>().Where(ErPink))
                    sb.AppendLine("  " + p + "  [" + m.name + "]  " + (m.shader != null ? m.shader.name : "ingen shader"));
            File.WriteAllText(AiBridge.PathFor("urp-pink.txt"), sb.ToString());
            Debug.Log("[URP] " + liste.Count + " modeller genimporteret, " + rest.Count + " filer er stadig pink. Se .ai/urp-pink.txt");
        }

        static string F(float f) { return f.ToString("R", Inv); }
        static float P(string s) { return float.Parse(s, NumberStyles.Float, Inv); }
    }
}
