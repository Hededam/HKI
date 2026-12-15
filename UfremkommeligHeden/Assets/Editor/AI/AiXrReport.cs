// AiXrReport - svarer paa det jeg IKKE kan laese ud af filerne:
// hvilken XR-loader der faktisk startede, hvilken OpenXR-runtime
// Windows leverer, og hvilke enheder headsettet melder ind med.
//
// Tager flere stikproever efter Play (2, 5, 10, 20 og 30 sek), fordi
// controllere foerst melder sig ind naar de bliver roert. Enheder
// huskes paa tvaers af stikproever, saa en controller der vaagner sent
// stadig kommer med i rapporten.
//
// XRGeneralSettings og OpenXRRuntime naas via refleksion, saa denne fil
// ikke kan faa compile-fejl hvis pakkerne skiftes eller fjernes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR;

namespace HKI.AiBridge
{
    public static class AiXrReport
    {
        static readonly double[] SampleTimes = { 2.0, 5.0, 10.0, 20.0, 30.0 };
        static readonly Dictionary<string, string> _seen = new Dictionary<string, string>();
        static readonly List<string> _timeline = new List<string>();
        static int _next;
        static double _dueAt;
        static bool _armed;
        static double _playStart;

        // OpenXRRuntime.name er kun udfyldt mens en session koerer. Rapporten
        // skrives ogsaa efter play mode, og saa stod feltet tomt hver gang -
        // netop det felt der afgoer om maskinen koerer Link eller SteamVR.
        // Derfor fastholdes foerste brugbare laesning her.
        static string _runtimeLatched = "";

        public static void ScheduleReport(double delaySeconds = 2.0)
        {
            _seen.Clear();
            _timeline.Clear();
            _next = 0;
            _runtimeLatched = "";
            _playStart = EditorApplication.timeSinceStartup;
            Arm();
        }

        static void Arm()
        {
            if (_next >= SampleTimes.Length) return;
            _dueAt = _playStart + SampleTimes[_next];
            if (_armed) return;
            _armed = true;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < _dueAt) return;
            EditorApplication.update -= Tick;
            _armed = false;
            _next++;
            try { Write(); } catch (Exception e) { Debug.LogWarning("[AiXrReport] " + e.Message); }
            if (EditorApplication.isPlaying) Arm();
        }

        [MenuItem("Tools/AI/Diagnostik/Skriv XR-rapport nu", false, 401)]
        static void Menu()
        {
            try { Write(); Debug.Log("[AiXrReport] .ai/xr-runtime.txt opdateret"); }
            catch (Exception e) { Debug.LogWarning("[AiXrReport] " + e.Message); }
        }

        static void Write()
        {
            var devices = new List<InputDevice>();
            string err = null;
            try { InputDevices.GetDevices(devices); } catch (Exception e) { err = e.Message; }

            foreach (var d in devices)
            {
                var key = (d.name ?? "(uden navn)") + "  | " + d.characteristics;
                _seen[key] = "producent: " + d.manufacturer + "   gyldig: " + d.isValid +
                             "   karakteristika: " + d.characteristics;
            }
            string eye, stereo;
            try { eye = XRSettings.eyeTextureWidth + "x" + XRSettings.eyeTextureHeight; } catch { eye = "?"; }
            try { stereo = XRSettings.stereoRenderingMode.ToString(); } catch { stereo = "?"; }
            string stamp = EditorApplication.isPlaying
                ? string.Format("t ={0,5:0.0}s", EditorApplication.timeSinceStartup - _playStart)
                : "efter play";
            _timeline.Add(string.Format("  {0}  enheder: {1}  XR aktiv: {2,-5}  eye texture: {3,-10}  stereo: {4}",
                stamp, devices.Count, XRSettings.isDeviceActive, eye, stereo));

            var sb = new StringBuilder();
            sb.Append("XR-rapport  ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append('\n');
            sb.Append("play mode:  ").Append(EditorApplication.isPlaying ? "ja" : "nej").Append('\n');
            sb.Append("target:     ").Append(EditorUserBuildSettings.activeBuildTarget).Append('\n');
            sb.Append('\n');

            sb.Append("== XRSettings (sidste stikproeve - se tidslinjen for forloebet) ==\n");
            sb.Append("  enabled:        ").Append(XRSettings.enabled).Append('\n');
            sb.Append("  isDeviceActive: ").Append(XRSettings.isDeviceActive).Append('\n');
            try
            {
                sb.Append("  stereo mode:    ").Append(XRSettings.stereoRenderingMode).Append('\n');
                sb.Append("  eye texture:    ").Append(XRSettings.eyeTextureWidth).Append(" x ")
                  .Append(XRSettings.eyeTextureHeight).Append('\n');
            }
            catch { sb.Append("  (stereo/eye-info utilgaengelig)\n"); }
            sb.Append('\n');

            sb.Append("== Aktiv loader ==\n").Append(DescribeActiveLoader()).Append('\n');
            LatchRuntime();
            sb.Append("== OpenXR runtime ==\n");
            sb.Append("  AKTIV RUNTIME: ")
              .Append(_runtimeLatched.Length > 0 ? _runtimeLatched
                                                 : "(ikke laest endnu - tryk Play)")
              .Append('\n');
            sb.Append(DescribeOpenXrRuntime()).Append('\n');

            sb.Append("== Stikproever ==\n");
            foreach (var line in _timeline) sb.Append(line).Append('\n');
            sb.Append('\n');

            sb.Append("== Enheder set i denne session ==\n");
            if (err != null) sb.Append("  fejl: ").Append(err).Append('\n');
            if (_seen.Count == 0)
            {
                sb.Append("  INGEN. Headsettet melder sig ikke ind.\n");
                sb.Append("  Typiske aarsager: XR ikke initialiseret, Link ikke forbundet,\n");
                sb.Append("  eller forkert aktiv OpenXR-runtime.\n");
            }
            else
            {
                foreach (var kv in _seen)
                    sb.Append("  - \"").Append(kv.Key).Append("\"\n      ").Append(kv.Value).Append('\n');
                sb.Append('\n');
                bool head = false, left = false, right = false;
                foreach (var kv in _seen)
                {
                    var c = kv.Value;
                    if (c.Contains("HeadMounted")) head = true;
                    if (c.Contains("Left") && c.Contains("HeldInHand")) left = true;
                    if (c.Contains("Right") && c.Contains("HeldInHand")) right = true;
                }
                sb.Append("  Tjekliste:\n");
                sb.Append("    headset (HeadMounted):          ").Append(head ? "OK" : "MANGLER").Append('\n');
                sb.Append("    venstre controller (HeldInHand): ").Append(left ? "OK" : "MANGLER").Append('\n');
                sb.Append("    hoejre controller (HeldInHand):  ").Append(right ? "OK" : "MANGLER").Append('\n');
                if (!left || !right)
                    sb.Append("    (controllere melder sig foerst naar de bevaeges - tag dem i haanden)\n");
            }

            File.WriteAllText(AiBridge.PathFor("xr-runtime.txt"), sb.ToString());
        }

        static string DescribeActiveLoader()
        {
            try
            {
                var t = FindType("UnityEngine.XR.Management.XRGeneralSettings");
                if (t == null) return "  (XR Management-pakken blev ikke fundet)\n";
                var instProp = t.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                var inst = instProp == null ? null : instProp.GetValue(null);
                if (inst == null) return "  (ingen XRGeneralSettings-instans for denne platform)\n";
                var mgrProp = t.GetProperty("Manager", BindingFlags.Public | BindingFlags.Instance);
                var mgr = mgrProp == null ? null : mgrProp.GetValue(inst);
                if (mgr == null) return "  (ingen XRManagerSettings)\n";

                var sb = new StringBuilder();
                var initProp = t.GetProperty("InitManagerOnStart", BindingFlags.Public | BindingFlags.Instance);
                if (initProp != null)
                    sb.Append("  Initialize XR on Startup: ").Append(initProp.GetValue(inst)).Append('\n');
                var activeProp = mgr.GetType().GetProperty("activeLoader", BindingFlags.Public | BindingFlags.Instance);
                var active = activeProp == null ? null : activeProp.GetValue(mgr);
                sb.Append("  activeLoader: ")
                  .Append(active == null ? "INGEN (XR startede ikke)" : active.GetType().FullName).Append('\n');
                var loadersProp = mgr.GetType().GetProperty("activeLoaders", BindingFlags.Public | BindingFlags.Instance);
                var loaders = loadersProp == null ? null : loadersProp.GetValue(mgr) as System.Collections.IEnumerable;
                if (loaders != null)
                {
                    sb.Append("  konfigurerede loaders:\n");
                    foreach (var l in loaders)
                        sb.Append("    - ").Append(l == null ? "(null)" : l.GetType().FullName).Append('\n');
                }
                return sb.ToString();
            }
            catch (Exception e) { return "  (kunne ikke laese: " + e.Message + ")\n"; }
        }

        // Laeser runtimens navn og version, og husker det hvis det er udfyldt.
        static void LatchRuntime()
        {
            if (_runtimeLatched.Length > 0) return;
            try
            {
                var t = FindType("UnityEngine.XR.OpenXR.OpenXRRuntime");
                if (t == null) return;
                var navn = t.GetProperty("name", BindingFlags.Public | BindingFlags.Static);
                var ver = t.GetProperty("version", BindingFlags.Public | BindingFlags.Static);
                var n = navn == null ? null : navn.GetValue(null) as string;
                if (string.IsNullOrEmpty(n)) return;
                var v = ver == null ? null : ver.GetValue(null);
                _runtimeLatched = n + (v == null ? "" : "  version " + v)
                                  + "   (laest " + DateTime.Now.ToString("HH:mm:ss") + ")";
            }
            catch { }
        }

        static string DescribeOpenXrRuntime()
        {
            try
            {
                var t = FindType("UnityEngine.XR.OpenXR.OpenXRRuntime");
                if (t == null) return "  (OpenXR-pakken blev ikke fundet)\n";
                var sb = new StringBuilder();
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Static))
                {
                    if (p.GetIndexParameters().Length != 0) continue;
                    object v; try { v = p.GetValue(null); } catch (Exception e) { v = "<fejl: " + e.Message + ">"; }
                    sb.Append("  ").Append(p.Name).Append(": ").Append(Render(v)).Append('\n');
                }
                foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.GetParameters().Length != 0) continue;
                    if (m.ReturnType == typeof(void)) continue;
                    if (m.Name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    object v; try { v = m.Invoke(null, null); } catch (Exception e) { v = "<fejl: " + e.Message + ">"; }
                    sb.Append("  ").Append(m.Name).Append("(): ").Append(Render(v)).Append('\n');
                }
                if (sb.Length == 0) sb.Append("  (intet offentligt statisk at vise)\n");
                return sb.ToString();
            }
            catch (Exception e) { return "  (kunne ikke laese: " + e.Message + ")\n"; }
        }

        static string Render(object v)
        {
            if (v == null) return "(null)";
            var arr = v as System.Collections.IEnumerable;
            if (arr != null && !(v is string))
            {
                var parts = new List<string>();
                foreach (var o in arr) parts.Add(o == null ? "(null)" : o.ToString());
                return parts.Count == 0 ? "(tom)" : "[" + string.Join(" | ", parts.ToArray()) + "]";
            }
            var s = v.ToString();
            return s.Length == 0 ? "(tom streng)" : s;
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
    }
}
