using UnityEngine;

/// <summary>
/// Gaar spilleren ind i spejlet, rejser man til en anden scene. Det man holder i haenderne,
/// kommer med. Bruges i TroldeStudiet og TroldeHulen, og i de verdener eleverne selv laver.
/// </summary>
public class TroldeSpejl : MonoBehaviour
{
    [Tooltip("Navnet paa scenen paa den anden side. Den skal ligge i Build Settings")]
    public string til;

    /// Scenen man lige er kommet fra gennem et spejl. Saa kan man lande foran det rigtige spejl.
    public static string fra;

    float ready;
    bool used;

    // Staar man taet paa spejlet, naar man ankommer, maa man ikke ryge direkte tilbage
    void Start() { ready = Time.time + 1.5f; }

    void OnTriggerEnter(Collider other)
    {
        if (used || Time.time < ready || !other.CompareTag("Player")) return;
        fra = gameObject.scene.name;
        used = SwarmPlayer.Travel(gameObject.scene, til);
        if (!used) fra = null;
    }

    public static string HentFra()
    {
        var f = fra;
        fra = null;
        return f;
    }
}
