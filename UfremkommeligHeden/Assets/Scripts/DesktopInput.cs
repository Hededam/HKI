using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using BNG;

/// <summary>
/// Ekstra tastatur og mus i desktop-tilstand (uden headset), oven paa BNG's
/// VREmulator:
///
///   Shift        loeb    (skrives som A-knap,  = SprintInput fra Tools -> AI -> Spiller)
///   Space        hop     (skrives som B-tryk,  = JumpInput)
///   Venstre mus  klik paa det du peger paa:
///                  - en knap paa et lærred (klipbordet, skilte)   -> trykkes
///                  - en fysisk BNG-knap                           -> ned, og op naar musen slippes
///                  - noget der kan gribes                         -> holdes til musen slippes
///
/// En lille prik viser kort hvor man klikkede: groen = ramte noget, hvid = intet.
///
/// Opretter sig selv ved opstart - skal ikke saettes paa noget objekt. Goer
/// INTET medmindre der findes en aktiv VREmulator, der ikke er headset paa, og
/// emulatoren maa koere her (EditorOnly slaaet fra, eller vi er i editoren).
/// Med headset er VR-spillet altsaa uroert.
///
/// Himlen: hop og loeb staar paa None dér, saa Space og Shift goer intet. Med vilje.
///
/// Raekkefoelge: InputBridge har executionOrder -50 og laver sit input (inkl.
/// VREmulators) i Update. Grabber og SmoothLocomotion har 0 og laeser det.
/// Vi ligger imellem (-40), saa det vi skriver ikke bliver overskrevet foer
/// det bliver laest.
/// </summary>
[DefaultExecutionOrder(-40)]
public class DesktopInput : MonoBehaviour
{
    [Tooltip("Hvor langt vaek man kan klikke og tage fat (meter)")]
    public float Reach = 5f;

    [Tooltip("Hvor laenge prikken bliver staaende (sekunder)")]
    public float DotSeconds = 0.5f;

    [Tooltip("Prikkens diameter i pixels")]
    public float DotSize = 14f;

    VREmulator emulator;
    Transform rigRoot;
    Camera cam;
    Grabber grabber;
    Grabbable mouseHeld;
    BNG.Button pressedButton;
    float nextLookup;
    bool active;

    // prik
    Vector2 dotScreen;
    float dotTime = -10f;
    bool dotHit;
    static Texture2D dotTex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindAnyObjectByType<DesktopInput>() != null) return;
        var go = new GameObject("DesktopInput (auto)");
        DontDestroyOnLoad(go);
        go.AddComponent<DesktopInput>();
    }

    bool Active()
    {
        if (emulator == null || !emulator.isActiveAndEnabled)
        {
            if (Time.unscaledTime < nextLookup) return false;
            nextLookup = Time.unscaledTime + 1f;
            FindRig();
            if (emulator == null) return false;
        }
        if (!emulator.EmulatorEnabled) return false;
        if (emulator.EditorOnly && !Application.isEditor) return false;
        var bridge = InputBridge.Instance;
        return bridge != null && !bridge.HMDActive;
    }

    void FindRig()
    {
        emulator = FindAnyObjectByType<VREmulator>();
        rigRoot = null; cam = null; grabber = null;
        if (emulator == null) return;

        rigRoot = emulator.transform.root;

        foreach (var c in rigRoot.GetComponentsInChildren<Camera>())
        {
            if (!c.isActiveAndEnabled) continue;
            if (cam == null || c.CompareTag("MainCamera")) cam = c;
        }
        if (cam == null) cam = Camera.main;

        foreach (var g in rigRoot.GetComponentsInChildren<Grabber>())
        {
            if (g.HandSide != ControllerHand.Right || !g.isActiveAndEnabled) continue;
            if (grabber == null || g.name.Contains("Grabber")) grabber = g;
        }
    }

    void Update()
    {
        active = Active();
        if (!active) { mouseHeld = null; ReleaseButton(); return; }

        var bridge = InputBridge.Instance;
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        // Loeb og hop. Uden headset kommer der intet fra controllerne, saa vi
        // kan skrive feltet direkte uden at overtrumfe noget.
        if (kb != null)
        {
            bridge.AButton = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            bridge.BButtonDown = kb.spaceKey.wasPressedThisFrame;
        }

        if (mouse == null) return;

        if (mouse.leftButton.wasPressedThisFrame && (grabber == null || grabber.HeldGrabbable == null))
            Click(mouse);

        if (!mouse.leftButton.isPressed) ReleaseButton();

        // Mens musen holdes: hold den knap nede som genstanden gribes med,
        // ellers giver BNG slip i naeste frame (HoldType HoldDown).
        if (mouseHeld != null && grabber != null)
        {
            if (grabber.HeldGrabbable != mouseHeld) { mouseHeld = null; return; }

            if (mouse.leftButton.isPressed)
            {
                var btn = grabber.GetGrabButton(mouseHeld);
                if (btn == GrabButton.Trigger) bridge.RightTrigger = Mathf.Max(bridge.RightTrigger, 1f);
                else bridge.RightGrip = Mathf.Max(bridge.RightGrip, 1f);
            }
            else
            {
                grabber.TryRelease();   // ogsaa for Toggle-genstande
                mouseHeld = null;
            }
        }
    }

    void ReleaseButton()
    {
        if (pressedButton == null) return;
        try { pressedButton.OnButtonUp(); } catch (Exception e) { Debug.LogWarning("[DesktopInput] knap op: " + e.Message); }
        pressedButton = null;
    }

    // ------------------------------------------------------------------

    void Click(Mouse mouse)
    {
        if (cam == null) return;

        Vector2 screen = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            : mouse.position.ReadValue();
        var ray = cam.ScreenPointToRay(screen);

        dotScreen = screen;
        dotTime = Time.unscaledTime;
        dotHit = false;

        // 1) Naermeste knap paa et lærred. Klipbordet sidder i venstre haand,
        //    altsaa INDE i riget - derfor springes riget ikke over her.
        float uiDist;
        var ui = FindUiButton(ray, out uiDist);

        // 2) Naermeste fysiske ting der ikke er en del af riget selv.
        var hits = Physics.RaycastAll(ray, Reach, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var h in hits)
        {
            if (ui != null && h.distance > uiDist) break;          // lærredet er nærmere
            var col = h.collider;
            if (rigRoot != null && col.transform.IsChildOf(rigRoot)) continue;   // egne haender, hylstre

            try
            {
                if (TryPhysical(col)) { dotHit = true; return; }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DesktopInput] klik paa " + col.name + " fejlede: " + e.Message);
                return;
            }

            // En fast ting der ikke kan bruges, skygger for det bagved
            if (!col.isTrigger) { if (ui == null || h.distance < uiDist) return; break; }
        }

        if (ui != null)
        {
            dotHit = true;
            var es = EventSystem.current;
            if (es != null)
                ExecuteEvents.Execute(ui.gameObject, new PointerEventData(es), ExecuteEvents.pointerClickHandler);
            else if (ui is UnityEngine.UI.Button b)
                b.onClick.Invoke();
        }
    }

    bool TryPhysical(Collider col)
    {
        // Fysisk BNG-knap: ned nu, op naar musen slippes
        var pb = col.GetComponentInParent<BNG.Button>();
        if (pb != null && pb.isActiveAndEnabled)
        {
            pb.OnButtonDown();
            pressedButton = pb;
            return true;
        }

        if (grabber == null) return false;

        // Noget der staar i en SnapZone (sokkel, baelte): tag det ud
        // samme vej som en haand i VR goer.
        var zone = col.GetComponentInParent<SnapZone>();
        if (zone != null && zone.HeldItem != null)
        {
            zone.GrabEquipped(grabber);
            mouseHeld = grabber.HeldGrabbable;
            return mouseHeld != null;
        }

        var g = col.GetComponentInParent<Grabbable>();
        if (g == null) return false;

        if (g.IsGrabbable())
        {
            grabber.GrabGrabbable(g);
            mouseHeld = grabber.HeldGrabbable;
            return mouseHeld != null;
        }
        // Staar den i en zone uden at vaere barn af den?
        foreach (var z in FindObjectsByType<SnapZone>(FindObjectsSortMode.None))
        {
            if (z.HeldItem == g)
            {
                z.GrabEquipped(grabber);
                mouseHeld = grabber.HeldGrabbable;
                return mouseHeld != null;
            }
        }
        return false;
    }

    /// UI-elementer har ingen collidere, saa vi skyder selv strålen mod hver
    /// knaps plan og tjekker om ramtepunktet ligger inden for dens rektangel.
    Selectable FindUiButton(Ray ray, out float bestDist)
    {
        Selectable best = null;
        bestDist = float.MaxValue;
        foreach (var s in FindObjectsByType<Selectable>(FindObjectsSortMode.None))
        {
            if (!s.isActiveAndEnabled || !s.IsInteractable()) continue;
            if (!(s is IPointerClickHandler)) continue;            // knapper og toggles
            var canvas = s.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace) continue;

            var rt = (RectTransform)s.transform;
            var plane = new Plane(rt.forward, rt.position);
            if (!plane.Raycast(ray, out float d) || d > Reach || d >= bestDist) continue;

            Vector3 local = rt.InverseTransformPoint(ray.GetPoint(d));
            if (!rt.rect.Contains(new Vector2(local.x, local.y))) continue;

            best = s;
            bestDist = d;
        }
        return best;
    }

    // ------------------------------------------------------------------

    void OnGUI()
    {
        if (!active) return;
        float age = Time.unscaledTime - dotTime;
        if (age > DotSeconds) return;

        if (dotTex == null) dotTex = MakeDot(64);

        float alpha = 0.6f * (1f - age / DotSeconds);
        var c = dotHit ? new Color(0.3f, 1f, 0.4f, alpha) : new Color(1f, 1f, 1f, alpha);

        // OnGUI har y nedad, Input System har y opad
        var r = new Rect(dotScreen.x - DotSize * 0.5f, Screen.height - dotScreen.y - DotSize * 0.5f, DotSize, DotSize);
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, dotTex);
        GUI.color = old;
    }

    static Texture2D MakeDot(int size)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        float rad = size * 0.5f;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - rad, dy = y + 0.5f - rad;
                float a = Mathf.Clamp01(rad - Mathf.Sqrt(dx * dx + dy * dy));   // blød kant
                px[y * size + x] = new Color(1, 1, 1, a);
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }
}
