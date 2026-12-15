// AiProjectAudit - gennemgaar HELE projektet og skriver rapporter til .ai/
//
// 1) Manglende scripts: finder MonoBehaviours i scener og prefabs hvis
//    script-reference ikke kan oploeses. Det er det klassiske brud efter
//    en pakke- eller Unity-opgradering: objektet ligger der, men goer intet.
//    Scenerne laeses som tekst i stedet for at blive aabnet - hurtigere,
//    og det roerer ikke din aktuelle scene.
//
// 2) Ubrugte assets: krydsreference mellem hvad der ligger i Assets og
//    hvad build-scenerne faktisk afhaenger af.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace HKI.AiBridge
{
    public static class AiProjectAudit
    {
        static readonly Regex GuidRx = new Regex("guid: ([a-f0-9]{32})", RegexOptions.Compiled);
        static readonly Regex AnchorRx = new Regex(@"^--- !u!(\d+) &(-?\d+)", RegexOptions.Compiled);

        // ---------------------------------------------------------------
        // 1) MANGLENDE SCRIPTS
        // ---------------------------------------------------------------

        [MenuItem("Tools/AI/Audit/Manglende scripts i hele projektet", false, 300)]
        public static void AuditMissingScripts()
        {
            var sb = new StringBuilder();
            sb.Append("Manglende scripts  ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("\n\n");

            var files = new List<string>();
            foreach (var p in AssetDatabase.GetAllAssetPaths())
                if (p.StartsWith("Assets/") && (p.EndsWith(".unity") || p.EndsWith(".prefab")))
                    files.Add(p);
            files.Sort();

            int totalBroken = 0, filesWithBreaks = 0, scanned = 0;
            var perFile = new StringBuilder();

            try
            {
                for (int i = 0; i < files.Count; i++)
                {
                    var path = files[i];
                    if (EditorUtility.DisplayCancelableProgressBar(
                            "AI Audit - manglende scripts",
                            Path.GetFileName(path) + "   (" + (i + 1) + "/" + files.Count + ")",
                            (float)i / Mathf.Max(1, files.Count)))
                        break;

                    scanned++;
                    List<string> broken;
                    try { broken = FindBrokenIn(path); }
                    catch (Exception e) { perFile.Append("  ").Append(path).Append("  <kunne ikke laeses: ").Append(e.Message).Append(">\n"); continue; }

                    if (broken.Count == 0) continue;
                    filesWithBreaks++;
                    totalBroken += broken.Count;
                    perFile.Append(path).Append("   (").Append(broken.Count).Append(")\n");
                    foreach (var b in broken) perFile.Append("    ").Append(b).Append('\n');
                    perFile.Append('\n');
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            sb.Append("Gennemgaaet: ").Append(scanned).Append(" af ").Append(files.Count).Append(" scener og prefabs\n");
            sb.Append("Filer med brud: ").Append(filesWithBreaks).Append('\n');
            sb.Append("Manglende scripts i alt: ").Append(totalBroken).Append("\n\n");

            if (totalBroken == 0)
                sb.Append("Ingen fundet. Alle script-referencer kan oploeses.\n");
            else
            {
                sb.Append("Et 'manglende script' er en komponent hvis .cs-fil ikke findes laengere.\n");
                sb.Append("Objektet ligger i scenen, men goer ingenting. Typisk aarsag: en pakke\n");
                sb.Append("eller et asset er fjernet eller har skiftet assembly.\n\n");
                sb.Append(perFile);
            }

            var outPath = AiBridge.PathFor("audit-missing-scripts.txt");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[AiProjectAudit] " + totalBroken + " manglende script(s) i " + filesWithBreaks + " filer. Skrevet til " + outPath);
        }

        // Laeser YAML som tekst. Kobler hver MonoBehaviour til sit GameObject-navn,
        // saa rapporten siger hvor i hierarkiet bruddet er.
        static List<string> FindBrokenIn(string assetPath)
        {
            var result = new List<string>();
            var names = new Dictionary<long, string>();
            var monos = new List<KeyValuePair<long, string>>(); // gameObjectId -> guid ("" = fileID 0)

            long curAnchor = 0; int curClass = 0;
            long pendingGo = 0; string pendingGuid = null; bool sawScript = false;

            foreach (var raw in File.ReadLines(assetPath))
            {
                var m = AnchorRx.Match(raw);
                if (m.Success)
                {
                    if (curClass == 114 && sawScript) monos.Add(new KeyValuePair<long, string>(pendingGo, pendingGuid ?? ""));
                    curClass = int.Parse(m.Groups[1].Value);
                    curAnchor = long.Parse(m.Groups[2].Value);
                    pendingGo = 0; pendingGuid = null; sawScript = false;
                    continue;
                }

                if (curClass == 1 && raw.StartsWith("  m_Name: "))
                {
                    names[curAnchor] = raw.Substring(10).Trim();
                }
                else if (curClass == 114)
                {
                    if (raw.StartsWith("  m_GameObject: {fileID: "))
                    {
                        var s = raw.Substring(25);
                        int end = s.IndexOf('}');
                        if (end > 0) long.TryParse(s.Substring(0, end).Trim(), out pendingGo);
                    }
                    else if (raw.StartsWith("  m_Script: "))
                    {
                        sawScript = true;
                        var g = GuidRx.Match(raw);
                        pendingGuid = g.Success ? g.Groups[1].Value : null;
                    }
                }
            }
            if (curClass == 114 && sawScript) monos.Add(new KeyValuePair<long, string>(pendingGo, pendingGuid ?? ""));

            foreach (var mb in monos)
            {
                var guid = mb.Value;
                bool missing = string.IsNullOrEmpty(guid) || string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid));
                if (!missing) continue;
                string owner;
                if (!names.TryGetValue(mb.Key, out owner)) owner = "(ukendt objekt, fileID " + mb.Key + ")";
                result.Add(owner + (string.IsNullOrEmpty(guid) ? "   [script-reference er tom]" : "   [guid " + guid + " findes ikke]"));
            }
            return result;
        }

        // ---------------------------------------------------------------
        // 2) UBRUGTE ASSETS
        // ---------------------------------------------------------------

        [MenuItem("Tools/AI/Audit/Hvad bruges ikke?", false, 301)]
        public static void AuditUnused()
        {
            var sb = new StringBuilder();
            sb.Append("Ubrugte assets  ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("\n\n");

            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);
            if (scenes.Count == 0) { Debug.LogWarning("[AiProjectAudit] ingen scener i Build Settings"); return; }

            sb.Append("Udgangspunkt: de ").Append(scenes.Count).Append(" scener i Build Settings.\n");
            foreach (var s in scenes) sb.Append("  - ").Append(s).Append('\n');
            sb.Append('\n');

            HashSet<string> used;
            try
            {
                EditorUtility.DisplayProgressBar("AI Audit - ubrugte assets", "Foelger afhaengigheder...", 0.3f);
                used = new HashSet<string>(AssetDatabase.GetDependencies(scenes.ToArray(), true));
            }
            finally { EditorUtility.ClearProgressBar(); }

            var usedBytes = new Dictionary<string, long>();
            var unusedBytes = new Dictionary<string, long>();
            var unusedCount = new Dictionary<string, int>();
            long totalUnused = 0, totalUsed = 0;
            int skipped = 0;

            foreach (var p in AssetDatabase.GetAllAssetPaths())
            {
                if (!p.StartsWith("Assets/")) continue;
                if (AssetDatabase.IsValidFolder(p)) continue;
                // kan ikke afgoeres statisk - loades ved navn eller er vaerktoej
                if (p.Contains("/Editor/") || p.Contains("/Resources/") || p.Contains("/StreamingAssets/")
                    || p.EndsWith(".cs") || p.EndsWith(".asmdef") || p.EndsWith(".dll")) { skipped++; continue; }

                long size = 0;
                try { var fi = new FileInfo(p); if (fi.Exists) size = fi.Length; } catch { }

                var top = TopFolder(p);
                if (used.Contains(p)) { Add(usedBytes, top, size); totalUsed += size; }
                else
                {
                    Add(unusedBytes, top, size); totalUnused += size;
                    int c; unusedCount.TryGetValue(top, out c); unusedCount[top] = c + 1;
                }
            }

            sb.Append("I brug:  ").Append(Mb(totalUsed)).Append('\n');
            sb.Append("Ubrugt:  ").Append(Mb(totalUnused)).Append('\n');
            sb.Append("Udeladt (Editor, Resources, StreamingAssets, kode): ").Append(skipped).Append(" filer\n\n");

            var rows = new List<KeyValuePair<string, long>>(unusedBytes);
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));

            sb.Append("Fordelt paa mapper, stoerste ubrugte foerst:\n\n");
            sb.Append(string.Format("{0,-42} {1,12} {2,12} {3,8}", "", "ubrugt", "i brug", "filer")).Append('\n');
            foreach (var r in rows)
            {
                long u; usedBytes.TryGetValue(r.Key, out u);
                int c; unusedCount.TryGetValue(r.Key, out c);
                sb.Append(string.Format("{0,-42} {1,12} {2,12} {3,8}", Trim(r.Key, 42), Mb(r.Value), Mb(u), c)).Append('\n');
            }

            sb.Append("\nBemaerk: 'ubrugt' betyder kun at ingen scene i Build Settings afhaenger\n");
            sb.Append("af filen. Assets der loades ved navn fra Resources, via Addressables\n");
            sb.Append("eller fra kode taelles ikke med - derfor er Resources udeladt helt.\n");
            sb.Append("Brug listen som pejling, ikke som sletteliste.\n");

            var outPath = AiBridge.PathFor("audit-unused.txt");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[AiProjectAudit] " + Mb(totalUnused) + " ser ubrugt ud. Skrevet til " + outPath);
        }

        [MenuItem("Tools/AI/Audit/Koer begge", false, 320)]
        public static void AuditAll() { AuditMissingScripts(); AuditUnused(); }

        // ---------------------------------------------------------------

        static void Add(Dictionary<string, long> d, string k, long v) { long c; d.TryGetValue(k, out c); d[k] = c + v; }

        static string TopFolder(string assetPath)
        {
            var parts = assetPath.Split('/');
            return parts.Length >= 2 ? parts[1] : "(roden)";
        }

        static string Trim(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1) + "~"; }

        static string Mb(long bytes)
        {
            if (bytes >= 1073741824L) return (bytes / 1073741824.0).ToString("0.00") + " GB";
            if (bytes >= 1048576L) return (bytes / 1048576.0).ToString("0.0") + " MB";
            if (bytes >= 1024L) return (bytes / 1024.0).ToString("0") + " KB";
            return bytes + " B";
        }
    }
}
