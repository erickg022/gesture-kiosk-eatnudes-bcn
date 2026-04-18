using UnityEngine;

[CreateAssetMenu(fileName = "NewMenuItem", menuName = "NUDES/Menu Item")]
public class MenuItem : ScriptableObject
{
    public string itemName;

    [TextArea]
    public string description;

    [Tooltip("One-line subtitle shown on item cards")]
    public string shortDescription;

    public Sprite itemImage;

    [Tooltip("Parallel to sizeLabels. 1 entry = no size selection. 2-3 entries = size selection.")]
    public float[] prices;

    [Tooltip("e.g. [\"S\",\"M\",\"L\"] or [\"M\",\"XL\"] — must match prices array length")]
    public string[] sizeLabels;

    [Tooltip("Spoken name used for accessibility TTS")]
    public string audioLabel;

    [Tooltip("Whether to show the Extras add-ons screen after size selection")]
    public bool hasExtras;

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>Returns the price at the given size index, or 0 if out of range.</summary>
    public float GetPrice(int sizeIndex)
    {
        return (prices != null && sizeIndex < prices.Length) ? prices[sizeIndex] : 0f;
    }

    /// <summary>True when the item has more than one price / size option.</summary>
    public bool HasMultipleSizes => prices != null && prices.Length > 1;

    /// <summary>Returns the size label at the given index, or empty string if out of range.</summary>
    public string GetSizeLabel(int i)
    {
        return (sizeLabels != null && i < sizeLabels.Length) ? sizeLabels[i] : "";
    }
}
