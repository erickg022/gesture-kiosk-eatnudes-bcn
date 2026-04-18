using UnityEngine;
using TMPro;

/// <summary>
/// Populates a single row inside the cart ScrollRect.
/// Attach to the cartRowPrefab. Wire up the four TextMeshPro references
/// in the Inspector.
/// </summary>
public class CartRowController : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [SerializeField] private TextMeshProUGUI itemNameText;
    [SerializeField] private TextMeshProUGUI sizeText;
    [SerializeField] private TextMeshProUGUI qtyText;
    [SerializeField] private TextMeshProUGUI priceText;

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>
    /// Fills the row with data from <paramref name="cartItem"/>.
    /// Call this immediately after Instantiate.
    /// </summary>
    public void Setup(CartItem cartItem)
    {
        if (cartItem == null) return;

        if (itemNameText != null)
            itemNameText.text = cartItem.item != null
                                ? cartItem.item.itemName.ToUpper()
                                : "UNKNOWN ITEM";

        if (sizeText != null)
            sizeText.text = cartItem.size;

        if (qtyText != null)
            qtyText.text = "x" + cartItem.quantity;

        if (priceText != null)
            priceText.text = "€" + cartItem.LineTotal.ToString("F2");
    }
}
