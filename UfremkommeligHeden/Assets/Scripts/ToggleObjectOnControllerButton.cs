using UnityEngine;
using BNG;

/// <summary>
/// Slaar et objekt til og fra med en controller-knap, laest direkte gennem
/// BNG's InputBridge.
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

    [Tooltip("Objektet der skal skiftes mellem synligt og skjult")]
    public GameObject ToggleObject;

    void Update()
    {
        if (ToggleObject == null) return;

        var bridge = InputBridge.Instance;
        if (bridge == null) return;

        if (bridge.GetControllerBindingValue(Button))
        {
            ToggleObject.SetActive(!ToggleObject.activeSelf);
        }
    }
}
