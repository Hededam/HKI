using TMPro;
using UnityEngine;

/// <summary>En podie i TroldeHulen til de store ting, der ikke kan staa paa en hylde.</summary>
public class TroldePodie : MonoBehaviour
{
    public TroldeTing ting;
    public TMP_Text skilt;
    [TextArea] public string opgave;

    void Start() { Opdater(); }

    public void Opdater()
    {
        if (skilt == null) return;
        if (ting == null) skilt.text = opgave;
        else skilt.text = string.IsNullOrEmpty(ting.lavetAf) ? ting.titel : ting.titel + "\n<size=75%>af " + ting.lavetAf + "</size>";
    }
}
