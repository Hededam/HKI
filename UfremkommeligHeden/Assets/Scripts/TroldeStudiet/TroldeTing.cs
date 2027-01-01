using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// En ting paa hylderne i TroldeStudiet. Ret felterne i Inspector: navn, hvem der har
/// lavet den, og evt. en film og en replik til anmeldelsen.
/// </summary>
public class TroldeTing : MonoBehaviour
{
    [Tooltip("Det der staar paa skiltet og paa storskaermen")]
    public string titel;
    [Tooltip("Elevens navn")]
    public string lavetAf;
    [Tooltip("Filmen der koerer, naar tingen stilles paa anmelderbordet. Tom = standardfilmen")]
    public VideoClip film;
    [Tooltip("Det trolden siger om tingen. Tom = trolden finder selv paa noget")]
    [TextArea] public string anmeldelse;

    [HideInInspector] public bool elevTing;     // bevares naar studiet bygges igen
    [HideInInspector] public string plads;      // fx "Fantasy 3"
}
