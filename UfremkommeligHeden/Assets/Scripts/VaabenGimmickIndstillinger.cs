using UnityEngine;

/// <summary>
/// Indstillinger til VaabenGimmick. Filen ligger i Assets/Resources/VaabenGimmick.asset.
/// Kan aendres, mens spillet koerer, og aendringerne bliver gemt bagefter.
/// </summary>
[CreateAssetMenu(menuName = "HKI/Vaaben-gimmick indstillinger")]
public class VaabenGimmickIndstillinger : ScriptableObject
{
    public enum Valg { Tilfaeldig, Banan, Konfetti, Bobler, Flag, Hop }

    [Header("Test")]
    [Tooltip("Vaelg en bestemt, mens du justerer. Husk at saette den tilbage paa Tilfaeldig")]
    public Valg visAltid = Valg.Tilfaeldig;

    [Header("Hvilke er med?")]
    public bool banan = true;
    public bool konfetti = true;
    public bool bobler = true;
    public bool flag = true;
    public bool hop = true;

    [Header("Banan")]
    public float bananSekunder = 10f;
    [Tooltip("Grader. X = vip op/ned, Y = drej til siden, Z = rul")]
    public Vector3 bananDrejning;
    [Tooltip("Meter. X = hoejre, Y = op, Z = frem")]
    public Vector3 bananFlytning;
    public float bananStoerrelse = 1f;

    [Header("Flag")]
    public float flagSekunder = 5f;
    public Vector3 flagDrejning;
    public Vector3 flagFlytning;
    public float flagStoerrelse = 1f;
    public string[] flagTekster = { "NIX!", "PLOP!", "HOV!", "NUL KUGLER", "HA HA" };

    static VaabenGimmickIndstillinger loaded;

    public static VaabenGimmickIndstillinger Hent
    {
        get
        {
            if (loaded == null) loaded = Resources.Load<VaabenGimmickIndstillinger>("VaabenGimmick");
            if (loaded == null) loaded = CreateInstance<VaabenGimmickIndstillinger>();
            return loaded;
        }
    }
}
