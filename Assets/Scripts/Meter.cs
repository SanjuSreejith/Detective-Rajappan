using UnityEngine;
using UnityEngine.UI;

public class EvidenceMeter : MonoBehaviour
{
    [Header("Manual Debug Input (change these to test)")]
    public int mainClueCount = 0;      // number of M_MC items
    public int fillerClueCount = 0;    // number of M_C items

    [Header("Tag Configuration (mutable for prefabs)")]
    public string tagMainClue = "M_MC";
    public string tagFillerClue = "M_C";

    [Header("UI References")]
    [SerializeField] private Slider meterSlider;
    [SerializeField] private Image fillImage;

    [Header("Threshold Settings")]
    [Range(0, 100)]
    public float thresholdPercent = 75f;
    public Color normalColor = Color.white;
    public Color accusableColor = Color.green;

    [Header("Debug Read-Only")]
    [SerializeField] private int currentMain;
    [SerializeField] private int currentFiller;
    [SerializeField] private float currentPercent;
    [SerializeField] private bool isAccusable;

    public bool IsAccusable => isAccusable;

    private const int MAX_MAIN = 5;
    private const int MAX_FILLER = 6;
    private int[,] percentTable;

    // Called when values change in the Inspector (even in Edit Mode)
    private void OnValidate()
    {
        mainClueCount = Mathf.Clamp(mainClueCount, 0, MAX_MAIN);
        fillerClueCount = Mathf.Clamp(fillerClueCount, 0, MAX_FILLER);
        if (percentTable == null) InitializeTable();
        UpdateMeterWithCounts(mainClueCount, fillerClueCount);
    }

    private void Awake()
    {
        InitializeTable();

        if (meterSlider == null) meterSlider = GetComponent<Slider>();
        if (meterSlider != null)
        {
            meterSlider.minValue = 0f;
            meterSlider.maxValue = 1f;
        }

        if (fillImage == null && meterSlider != null)
        {
            Transform fill = meterSlider.transform.Find("Fill Area/Fill");
            if (fill != null) fillImage = fill.GetComponent<Image>();
            if (fillImage == null && meterSlider.fillRect != null)
                fillImage = meterSlider.fillRect.GetComponent<Image>();
        }
    }

    private void Start()
    {
        // On first start, use the manual input values
        OnValidate();
    }

    /// <summary>
    /// Call this from your pickup script with the actual inventory counts.
    /// </summary>
    public void SetCounts(int mainCount, int fillerCount)
    {
        mainClueCount = Mathf.Clamp(mainCount, 0, MAX_MAIN);
        fillerClueCount = Mathf.Clamp(fillerCount, 0, MAX_FILLER);
        UpdateMeterWithCounts(mainClueCount, fillerClueCount);
    }

    private void UpdateMeterWithCounts(int mainCount, int fillerCount)
    {
        mainCount = Mathf.Clamp(mainCount, 0, MAX_MAIN);
        fillerCount = Mathf.Clamp(fillerCount, 0, MAX_FILLER);

        currentMain = mainCount;
        currentFiller = fillerCount;

        int percent = percentTable[mainCount, fillerCount];
        currentPercent = percent;

        if (meterSlider != null)
            meterSlider.value = percent / 100f;

        isAccusable = percent >= thresholdPercent;
        if (fillImage != null)
            fillImage.color = isAccusable ? accusableColor : normalColor;
    }

    private void InitializeTable()
    {
        percentTable = new int[MAX_MAIN + 1, MAX_FILLER + 1];

        // Row 0
        percentTable[0, 0] = 0; percentTable[0, 1] = 2;  percentTable[0, 2] = 8;
        percentTable[0, 3] = 14; percentTable[0, 4] = 19; percentTable[0, 5] = 23;
        percentTable[0, 6] = 29;

        // Row 1
        percentTable[1, 0] = 10; percentTable[1, 1] = 12; percentTable[1, 2] = 18;
        percentTable[1, 3] = 24; percentTable[1, 4] = 29; percentTable[1, 5] = 33;
        percentTable[1, 6] = 39;

        // Row 2
        percentTable[2, 0] = 20; percentTable[2, 1] = 22; percentTable[2, 2] = 28;
        percentTable[2, 3] = 34; percentTable[2, 4] = 39; percentTable[2, 5] = 43;
        percentTable[2, 6] = 49;

        // Row 3
        percentTable[3, 0] = 30; percentTable[3, 1] = 32; percentTable[3, 2] = 38;
        percentTable[3, 3] = 44; percentTable[3, 4] = 49; percentTable[3, 5] = 53;
        percentTable[3, 6] = 59;

        // Row 4
        percentTable[4, 0] = 40; percentTable[4, 1] = 42; percentTable[4, 2] = 48;
        percentTable[4, 3] = 54; percentTable[4, 4] = 59; percentTable[4, 5] = 63;
        percentTable[4, 6] = 69;

        // Row 5
        percentTable[5, 0] = 50; percentTable[5, 1] = 62; percentTable[5, 2] = 75;
        percentTable[5, 3] = 79; percentTable[5, 4] = 83; percentTable[5, 5] = 89;
        percentTable[5, 6] = 99;
    }

    // Optional: reset the meter (clear inventory) – call from elsewhere if needed.
    public void ResetMeter()
    {
        SetCounts(0, 0);
    }
}