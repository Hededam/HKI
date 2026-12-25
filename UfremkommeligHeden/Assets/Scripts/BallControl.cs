using UnityEngine;
using UnityEngine.InputSystem;
using BNG;

/// <summary>
/// Styrer kuglen i RollMyBall.
///
///   Tastatur       W/S eller pil op/ned: frem og bremse, A/D eller pil venstre/hoejre: til siden
///   VR-controller  venstre thumbstick
///
/// Retningerne er faste i verden og foelger banen, ikke kameraet: rampen gaar
/// ned langs +X.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BallControl : MonoBehaviour
{
    [Tooltip("Hvor haardt kuglen skubbes")]
    public float speed = 10f;

    [Tooltip("Hvilken vej der er 'frem' paa banen (verdensretning, vandret)")]
    public Vector3 forward = Vector3.right;

    private Rigidbody rb;
    private Vector2 input;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Update()
    {
        input = ReadInput();
    }

    // Fysik hoerer til i FixedUpdate, ellers afhaenger farten af framerate.
    void FixedUpdate()
    {
        Vector3 fwd = new Vector3(forward.x, 0f, forward.z).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        rb.AddForce((fwd * input.y + right * input.x) * speed);
    }

    static Vector2 ReadInput()
    {
        Vector2 v = Vector2.zero;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
        }

        var bridge = InputBridge.Instance;
        if (bridge != null) v += bridge.LeftThumbstickAxis;

        // BNG's emulator kan ogsaa oversaette WASD til thumbsticken. Uden loftet
        // ville tastaturet saa taelle dobbelt.
        return Vector2.ClampMagnitude(v, 1f);
    }
}
