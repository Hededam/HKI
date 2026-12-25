using UnityEngine;
using UnityEngine.InputSystem;
using BNG;

/// <summary>
/// Slaar et objekt til og fra med en controller-knap, laest direkte gennem
/// BNG's InputBridge - eller med en tast paa tastaturet, saa klipbordet ogsaa
/// kan aabnes i desktop-tilstand (VREmulator) uden headset.
///
/// Hvorfor ikke ToggleActiveOnInputAction: den gaar gennem en
/// InputActionReference, og bindings er navngivet efter controller-layoutet.
/// Efter skiftet fra Oculus-pluginnet til OpenXR holdt de op med at matche,
/// uden fejl i konsollen. InputBridge laeser i stedet CommonUsages direkte
/// fra XR-enheden og er upaavirket af det.
///
/// Bemaerk navnene: hos BNG er StartButton HOEJRE controllers menu-knap,
/// og BackButton er VENSTRE. Paa Quest er det kun den venstre apps faar.
/// </summary>
public class ToggleObjectOnControllerButton : MonoBehaviour
{
    [Tooltip("BackButtonDown = venstre controllers menu-knap, ét tryk")]
    public ControllerBinding Button = ControllerBinding.BackButtonDown;

    [Tooltip("Ekstra knap der goer det samme. X paa venstre controller: menu-knappen naar ikke altid frem, fx naar SteamVR er aktiv OpenXR-runtime")]
    public ControllerBinding ExtraButton = ControllerBinding.XButtonDown;

    [Tooltip("Tast der goer det samme uden headset. None = ingen tast.")]
    public Key KeyboardKey = Key.Tab;

    [Tooltip("Objektet der skal skiftes mellem synligt og skjult")]
    public GameObject ToggleObject;

    void Update()
    {
        if (ToggleObject == null) return;

        bool pressed = false;

        var bridge = InputBridge.Instance;
        if (bridge != null && (bridge.GetControllerBindingValue(Button) || bridge.GetControllerBindingValue(ExtraButton)))
            pressed = true;

        var kb = Keyboard.current;
        if (!pressed && KeyboardKey != Key.None && kb != null && kb[KeyboardKey].wasPressedThisFrame)
            pressed = true;

        if (pressed)
            ToggleObject.SetActive(!ToggleObject.activeSelf);
    }
}
