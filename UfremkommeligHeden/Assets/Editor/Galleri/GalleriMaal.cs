// GalleriMaal - maaler hvad en mappe koster at tegne, FOER den stilles op.
//
// Baggrund: Assets/Models er 1,7 GB. Enkelte mapper er ekstremt tunge
// (Hede-modeller: 11 modeller, 802 MB). Stiller man saadan en mappe op i
// VR, leverer appen ikke frames, og kompositoren bliver ved med at vise
// den sidste. Det ser ud som et frosset billede med forkerte oejne, og
// det er let at tro det er en fejl i stereo-opsaetningen.
//
// Brug: vaelg en mappe i Project-vinduet, kør
// Tools -> AI -> Galleri -> Maal vaegten af valgt mappe.
// Rapporten lander i .ai/galleri-vaegt.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HKI.Galleri
{
    public static class GalleriMaal
    {
        // Rettesnore, ikke love. Link tegner paa pc-gpu'en, saa der er mere
        // raad end paa headsettet selv. MultiPass tegner alt to gange.
        const int TungModel = 200000;      // trekanter pr. model
        const int SamletAdvarsel = 5000000;
        const int SamletKritisk = 15000000;

        class Post
        {
            public string Sti, Navn;
            public long Trekanter, Vertices, Bytes;
            public int Renderere, Materialer;
            public bool HarLod, HarAnimator, HarSkinned;
            public int Collidere;
            public Vector3 Maal;        // modellens udstraekning
            public float Afstand;       // hvor langt den fjerneste renderer ligger fra origo
        }

        [MenuItem("Tools/AI/Galleri/Maal vaegten af det valgte", false, 11)]
        public static void Maal()
        {
            // Samme udvalg som byggeren: enten markerede modeller eller en
            // hel mappe. Ellers ville "af det valgte" vaere et loefte
            // vaerktoejet ikke holdt.
            string mappe, filnavn;
            var stier = ValgteModeller();

            if (stier.Count > 0)
            {
                mappe = stier.Count + " valgte model(ler)";
                var m = Path.GetFileName(Path.GetDirectoryName(stier[0]));
                filnavn = stier.Count == 1
                    ? Path.GetFileNameWithoutExtension(stier[0])
                    : m + "-udvalg";
            }
            else
            {
                var valgt = ValgtMappe();
                if (valgt == null)
                {
                    EditorUtility.DisplayDialog("Galleri",
                        "Vaelg foerst noget i Project-vinduet.\n\n"
                        + "Enten en eller flere modeller (ctrl-klik for flere),\n"
                        + "eller en hel mappe.", "OK");
                    return;
                }
                stier = FindModeller(valgt);
                if (stier.Count == 0)
                {
                    EditorUtility.DisplayDialog("Galleri",
                        "Fandt ingen modeller i " + valgt, "OK");
                    return;
                }
                mappe = valgt;
                filnavn = Path.GetFileName(valgt);
            }

            var poster = new List<Post>();
            try
            {
                for (int i = 0; i < stier.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Maaler " + mappe,
                            stier[i], (float)i / stier.Count)) break;
                    var p = Maal(stier[i]);
                    if (p != null) poster.Add(p);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            poster.Sort((a, b) => b.Trekanter.CompareTo(a.Trekanter));
            Skriv(mappe, filnavn, poster);
        }

        static Post Maal(string sti)
        {
            var rod = AssetDatabase.LoadAssetAtPath<GameObject>(sti);
            if (rod == null) return null;

            var p = new Post { Sti = sti, Navn = Path.GetFileName(sti) };
            try { p.Bytes = new FileInfo(sti).Length; } catch { }
            p.HarLod = rod.GetComponentInChildren<LODGroup>(true) != null;
            p.HarAnimator = rod.GetComponentInChildren<Animator>(true) != null;
            p.Collidere = rod.GetComponentsInChildren<Collider>(true).Length;

            // Bounds i modellens eget rum. En vildfaren renderer langt fra
            // origo giver en kasse paa hundredvis af meter, og saa
            // eksploderer fysikken naar modellen stilles op.
            var tilRod = rod.transform.worldToLocalMatrix;
            bool harB = false;
            Bounds samlet = new Bounds();

            var materialer = new HashSet<string>();

            foreach (var r in rod.GetComponentsInChildren<Renderer>(true))
            {
                p.Renderere++;
                foreach (var m in r.sharedMaterials)
                    if (m != null) materialer.Add(m.name);

                Mesh mesh = null;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) mesh = smr.sharedMesh;
                else
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                if (mesh == null) continue;
                if (smr != null) p.HarSkinned = true;

                var mtx = tilRod * r.transform.localToWorldMatrix;
                var mb = mesh.bounds;
                for (int hx = 0; hx < 2; hx++)
                for (int hy = 0; hy < 2; hy++)
                for (int hz = 0; hz < 2; hz++)
                {
                    var hjoerne = new Vector3(
                        hx == 0 ? mb.min.x : mb.max.x,
                        hy == 0 ? mb.min.y : mb.max.y,
                        hz == 0 ? mb.min.z : mb.max.z);
                    var pt = mtx.MultiplyPoint3x4(hjoerne);
                    if (!harB) { samlet = new Bounds(pt, Vector3.zero); harB = true; }
                    else samlet.Encapsulate(pt);
                }

                p.Vertices += mesh.vertexCount;
                // GetIndexCount undgaar at allokere hele trekantlisten
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    try { p.Trekanter += (long)(mesh.GetIndexCount(s) / 3); }
                    catch { }
                }
            }

            p.Materialer = materialer.Count;
            if (harB)
            {
                p.Maal = samlet.size;
                p.Afstand = samlet.center.magnitude + samlet.extents.magnitude;
            }
            return p;
        }

        static void Skriv(string mappe, string filnavn, List<Post> poster)
        {
            long trekanter = 0, vertices = 0, bytes = 0;
            int renderere = 0;
            foreach (var p in poster)
            {
                trekanter += p.Trekanter; vertices += p.Vertices;
                bytes += p.Bytes; renderere += p.Renderere;
            }

            var sb = new StringBuilder();
            sb.Append("Gallerivaegt  ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
            sb.Append("kilde: ").Append(mappe).Append('\n');
            sb.Append("modeller: ").Append(poster.Count).Append("\n\n");

            sb.Append("== I alt, hvis hele mappen stilles op ==\n");
            sb.Append("  trekanter:  ").Append(Tal(trekanter)).Append('\n');
            sb.Append("  vertices:   ").Append(Tal(vertices)).Append('\n');
            sb.Append("  renderere:  ").Append(Tal(renderere))
              .Append("   (hver er mindst ét draw call pr. oeje)\n");
            sb.Append("  paa disken: ").Append((bytes / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture)).Append(" MB\n\n");

            sb.Append("  Vurdering: ");
            if (trekanter >= SamletKritisk)
                sb.Append("FOR TUNGT. Det her leverer ikke frames i VR.\n");
            else if (trekanter >= SamletAdvarsel)
                sb.Append("tungt. Virker nok paa en kraftig pc over Link, men ikke paa headsettet selv.\n");
            else
                sb.Append("rimeligt.\n");
            sb.Append("  (MultiPass tegner alt to gange. Single Pass Instanced er billigere.)\n\n");

            sb.Append("== Pr. model, tungeste foerst ==\n");
            sb.Append(string.Format("{0,12}  {1,9}  {2,5}  {3,22}  {4,9}  {5}\n",
                "trekanter", "vertices", "rend/col", "udstraekning (x,y,z)", "raekkevidde", "navn"));
            foreach (var p in poster)
            {
                var flag = (p.HarLod ? " [LOD]" : "") + (p.HarAnimator ? " [Animator]" : "")
                         + (p.HarSkinned ? " [Skinned]" : "");
                sb.Append(string.Format("{0,12}  {1,9}  {2,5}  {3,22}  {4,9}  {5}{6}\n",
                    Tal(p.Trekanter), Tal(p.Vertices), p.Renderere + "/" + p.Collidere,
                    p.Maal.ToString("0.####"),
                    p.Afstand.ToString("0.##", CultureInfo.InvariantCulture),
                    p.Navn, flag));
            }

            sb.Append("\n== Mistaenkelige modeller ==\n");
            bool mis = false;
            foreach (var p in poster)
            {
                string hvorfor = null;
                // Samme regel som byggeren bruger til at springe en model over.
                float stoerst = Mathf.Max(p.Maal.x, Mathf.Max(p.Maal.y, p.Maal.z));
                int flade = 0;
                if (p.Maal.x < stoerst * 0.01f) flade++;
                if (p.Maal.y < stoerst * 0.01f) flade++;
                if (p.Maal.z < stoerst * 0.01f) flade++;

                if (stoerst < 0.0005f)
                    hvorfor = "bounds er nul i alle akser - kan ikke skaleres, SPRINGES OVER";
                else if (flade >= 2)
                    hvorfor = "bounds er en linje, ikke et rumfang (" + p.Maal.ToString("0.###")
                            + ") - meshet passer ikke til sine bounds, SPRINGES OVER";
                else if (p.Afstand > 500f) hvorfor = "rakker " + p.Afstand.ToString("0") + " enheder fra origo";
                else if (p.Maal.magnitude > 2000f) hvorfor = "kaempestor udstraekning";
                if (hvorfor == null && p.Collidere > 20)
                    hvorfor = p.Collidere + " collidere - ét fysiklegeme med saa mange kontaktpunkter fryser billedet";
                if (hvorfor == null) continue;
                mis = true;
                sb.Append("  ").Append(p.Navn).Append(": ").Append(hvorfor).Append('\n');
            }
            if (!mis) sb.Append("  ingen\n");
            sb.Append("\nEn vildfaren renderer langt fra origo giver en collider paa\n");
            sb.Append("hundredvis af meter. Fysikken eksploderer, billedet fryser, og\n");
            sb.Append("oejnene ser byttet om - det ligner et stereo-problem, men er det ikke.\n");

            sb.Append("\n== Tunge nok til at skulle udelades ==\n");
            bool nogen = false;
            foreach (var p in poster)
            {
                if (p.Trekanter < TungModel) continue;
                nogen = true;
                sb.Append("  ").Append(Tal(p.Trekanter)).Append("  ").Append(p.Sti).Append('\n');
            }
            if (!nogen) sb.Append("  ingen over ").Append(Tal(TungModel)).Append(" trekanter\n");
            sb.Append("\n[LOD] betyder at modellen har LODGroup. Tallet ovenfor taeller\n");
            sb.Append("alle niveauer, saa den tegner mindre end her paa afstand.\n");

            // Een fil pr. mappe. Foer skrev alle maalinger til samme fil, saa
            // maalte man tre mapper, stod kun den sidste tilbage - og man kan
            // ikke sammenligne en mappe der virker med en der ikke gor.
            var ud = Sti("galleri-vaegt-" + Rent(filnavn) + ".txt");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ud));
                File.WriteAllText(ud, sb.ToString());
                Debug.Log("[GalleriMaal] " + poster.Count + " modeller, "
                          + Tal(trekanter) + " trekanter. Se " + ud);
            }
            catch (Exception e) { Debug.LogWarning("[GalleriMaal] kunne ikke skrive: " + e.Message); }
        }

        // Samme assembly som AI-broen, saa et direkte kald er fint her.
        static string Sti(string navn)
        {
            try { return HKI.AiBridge.AiBridge.PathFor(navn); }
            catch { return Path.Combine(".ai", navn); }
        }

        // Filnavnsvenligt: elevmapper har mellemrum, komma og udraabstegn.
        static string Rent(string navn)
        {
            var sb = new StringBuilder();
            foreach (var c in navn)
                sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
            return sb.ToString().Trim('-');
        }

        static string Tal(long v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }

        static string ValgtMappe()
        {
            foreach (var o in Selection.GetFiltered<UnityEngine.Object>(SelectionMode.Assets))
            {
                var p = AssetDatabase.GetAssetPath(o);
                if (!string.IsNullOrEmpty(p) && AssetDatabase.IsValidFolder(p)) return p;
            }
            return null;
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

        static List<string> FindModeller(string mappe)
        {
            var r = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { mappe }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(p)) r.Add(p);
            }
            r.Sort(StringComparer.OrdinalIgnoreCase);
            return r;
        }
    }
}
