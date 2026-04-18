using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// MonoBehaviour attached to ReceiptPanel.
/// Displays a post-order summary and automatically returns to the Welcome
/// screen after <see cref="autoReturnDelay"/> seconds.
///
/// No gesture subscriptions — this panel is fully passive.
/// </summary>
public class ReceiptController : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Receipt UI")]
    [SerializeField] private TextMeshProUGUI thankYouText;
    [SerializeField] private TextMeshProUGUI orderSummaryText;
    [SerializeField] private TextMeshProUGUI totalText;

    [Header("Branding")]
    [SerializeField] private Image logoImage;

    [Header("Timing")]
    [SerializeField] private float autoReturnDelay = 8f;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void OnEnable()
    {
        // ── Thank-you header ──────────────────────────────────────────────────
        if (thankYouText != null)
            thankYouText.text = "THANK YOU!";

        // ── Order summary ─────────────────────────────────────────────────────
        if (orderSummaryText != null)
            orderSummaryText.text = BuildOrderSummary();

        // ── Total ─────────────────────────────────────────────────────────────
        if (totalText != null)
            totalText.text = $"TOTAL  €{AppState.CartTotal():F2}";

        // ── Auto-return ───────────────────────────────────────────────────────
        StartCoroutine(AutoReturnCoroutine());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
    }

    // ── Coroutine ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Waits <see cref="autoReturnDelay"/> seconds, resets the session and
    /// navigates back to the Welcome panel.
    /// </summary>
    private IEnumerator AutoReturnCoroutine()
    {
        yield return new WaitForSeconds(autoReturnDelay);

        AppState.Reset();

        if (UIFlowController.Instance != null)
            UIFlowController.Instance.ShowWelcome();
        else
            Debug.LogError("[ReceiptController] UIFlowController.Instance is null — cannot navigate to Welcome.");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a plain-text order summary with one line per cart item.
    /// Example line:  "ESPRESSO  M  x2  —  €6.00"
    /// </summary>
    private static string BuildOrderSummary()
    {
        if (AppState.CartItems == null || AppState.CartItems.Count == 0)
            return "—";

        StringBuilder sb = new StringBuilder();

        foreach (CartItem ci in AppState.CartItems)
        {
            string name  = ci.item != null ? ci.item.itemName.ToUpper() : "ITEM";
            string size  = string.IsNullOrEmpty(ci.size) ? "" : $"  {ci.size}";
            string qty   = $"  x{ci.quantity}";
            string price = $"  —  €{ci.LineTotal:F2}";

            sb.AppendLine($"{name}{size}{qty}{price}");
        }

        return sb.ToString().TrimEnd();
    }
}
