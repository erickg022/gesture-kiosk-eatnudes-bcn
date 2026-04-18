using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// MonoBehaviour attached to CartPanel.
/// Renders the current cart, lets the user add more items (dwell/point on
/// addMoreZone) or confirm the order with a thumbs-up gesture.
///
/// IMPORTANT: OnThumbsUp is ONLY subscribed here.  No other controller should
/// subscribe to GestureManager.OnThumbsUp — GestureManager already guards it
/// so it only fires when AppState.CurrentPanel == KioskPanel.Cart.
/// </summary>
public class CartController : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Cart List")]
    [SerializeField] private Transform         cartItemsContent;  // ScrollRect content root
    [SerializeField] private GameObject        cartRowPrefab;     // CartRowController prefab

    [Header("Footer")]
    [SerializeField] private TextMeshProUGUI   totalText;

    [Header("Action Zones")]
    [SerializeField] private RectTransform     addMoreZone;
    [SerializeField] private RectTransform     confirmZone;

    [Header("Labels")]
    [SerializeField] private TextMeshProUGUI   confirmLabel;   // "THUMBS UP TO CONFIRM"

    // ── Colours ───────────────────────────────────────────────────────────────
    private static readonly Color ColCard   = HexColor("E4DDD2");
    private static readonly Color ColActive = HexColor("1C1A17");
    private static readonly Color ColGold   = HexColor("B8976A");
    private static readonly Color ColOnDark = HexColor("EDE8DF");
    private static readonly Color ColBorder = HexColor("C8BFB0");

    // ── Private hover state ───────────────────────────────────────────────────
    private bool _addMoreHovered  = false;
    private bool _confirmHovered  = false;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void OnEnable()
    {
        PopulateCart();

        if (confirmLabel != null)
            confirmLabel.text = "THUMBS UP TO CONFIRM";

        // ── Build back zone (programmatic, top-left corner) ──────────────────
        EnsureBackZone();

        // ── Subscribe gesture events ──────────────────────────────────────────
        GestureManager.OnCursorMove    += CheckZones;
        GestureManager.OnDwellComplete += CheckZoneSelect;
        GestureManager.OnIndexPoint    += CheckZoneSelect;

        // Thumbs-up ONLY subscribed here — confirms the order.
        GestureManager.OnThumbsUp += ConfirmOrder;
    }

    private void OnDisable()
    {
        GestureManager.OnCursorMove    -= CheckZones;
        GestureManager.OnDwellComplete -= CheckZoneSelect;
        GestureManager.OnIndexPoint    -= CheckZoneSelect;

        GestureManager.OnThumbsUp -= ConfirmOrder;
    }

    // ── Back zone ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Spawns a BackZoneController in the top-left corner if one is not already
    /// present. Survives repeated SetActive cycles because OnEnable re-checks.
    /// </summary>
    private void EnsureBackZone()
    {
        if (transform.Find("BackZone") != null) return;

        GameObject zoneGO = new GameObject("BackZone", typeof(RectTransform));
        zoneGO.transform.SetParent(transform, false);

        RectTransform rt    = zoneGO.GetComponent<RectTransform>();
        rt.anchorMin         = new Vector2(0f, 1f);
        rt.anchorMax         = new Vector2(0f, 1f);
        rt.pivot             = new Vector2(0f, 1f);
        rt.sizeDelta         = new Vector2(200f, 80f);
        rt.anchoredPosition  = new Vector2(16f, -16f);

        Image border = MakeImgChild(zoneGO, "Border", HexColor("C8BFB0"));
        StretchFull(border.rectTransform);

        Image bg = MakeImgChild(zoneGO, "Background", HexColor("E4DDD2"));
        StretchInset(bg.rectTransform, 2f);

        TextMeshProUGUI label = MakeTmpChild(zoneGO, "Label");
        label.text      = "← BACK";
        label.fontSize  = 14f;
        label.color     = HexColor("8A7E6F");
        label.alignment = TextAlignmentOptions.Center;
        StretchFull(label.GetComponent<RectTransform>());

        BackZoneController bzc = zoneGO.AddComponent<BackZoneController>();
        bzc.Init(bg, border, label);
    }

    private static Image MakeImgChild(GameObject parent, string n, Color c)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        Image img = go.AddComponent<Image>();
        img.color = c;
        return img;
    }

    private static TextMeshProUGUI MakeTmpChild(GameObject parent, string n)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        return go.AddComponent<TextMeshProUGUI>();
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    private static void StretchInset(RectTransform rt, float px)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(px, px); rt.offsetMax = new Vector2(-px, -px);
    }

    // ── Cart population ───────────────────────────────────────────────────────

    private void PopulateCart()
    {
        // Destroy all existing rows
        if (cartItemsContent != null)
        {
            foreach (Transform child in cartItemsContent)
                Destroy(child.gameObject);

            // Instantiate one row per cart entry
            foreach (CartItem ci in AppState.CartItems)
            {
                GameObject row = Instantiate(cartRowPrefab, cartItemsContent);
                CartRowController rowCtrl = row.GetComponent<CartRowController>();
                if (rowCtrl != null)
                    rowCtrl.Setup(ci);
            }
        }

        // Update total
        if (totalText != null)
            totalText.text = $"TOTAL  €{AppState.CartTotal():F2}";
    }

    // ── Gesture callbacks ─────────────────────────────────────────────────────

    /// <summary>Updates hover highlights as the cursor moves.</summary>
    private void CheckZones(Vector2 pos)
    {
        bool newAddMore  = RectContains(addMoreZone,  pos);
        bool newConfirm  = RectContains(confirmZone,  pos);

        if (newAddMore != _addMoreHovered || newConfirm != _confirmHovered)
        {
            _addMoreHovered = newAddMore;
            _confirmHovered = newConfirm;
            RefreshVisuals();
        }
    }

    /// <summary>
    /// Called on dwell-complete or index-point.
    /// Only addMoreZone is actionable via dwell/point.
    /// confirmZone requires a thumbs-up — no dwell shortcut.
    /// </summary>
    private void CheckZoneSelect(Vector2 pos)
    {
        if (RectContains(addMoreZone, pos))
        {
            UIFlowController.Instance.ShowCategory();
            return;
        }

        // NOTE: confirmZone is intentionally NOT handled here.
        // The user must perform a thumbs_up gesture to confirm.
        // This prevents accidental order confirmation via dwell.
    }

    /// <summary>Confirms the order and advances to the receipt panel.</summary>
    private void ConfirmOrder()
    {
        UIFlowController.Instance.ShowReceipt();
    }

    // ── Visual refresh ────────────────────────────────────────────────────────

    private void RefreshVisuals()
    {
        // ── Add More zone ─────────────────────────────────────────────────────
        if (addMoreZone != null)
        {
            Image bg = addMoreZone.GetComponent<Image>();
            if (bg != null)
                bg.color = _addMoreHovered ? ColGold : ColCard;

            addMoreZone.localScale = _addMoreHovered ? Vector3.one * 1.04f : Vector3.one;

            // Update any label inside addMoreZone
            TextMeshProUGUI label = addMoreZone.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
                label.color = _addMoreHovered ? ColOnDark : ColActive;
        }

        // ── Confirm zone ──────────────────────────────────────────────────────
        // Confirm zone is passive (thumbs-up only); we still highlight on hover
        // to give visual feedback that it exists, but a dwell won't trigger it.
        if (confirmZone != null)
        {
            Image bg = confirmZone.GetComponent<Image>();
            if (bg != null)
                bg.color = _confirmHovered ? new Color(ColActive.r, ColActive.g, ColActive.b, 0.85f) : ColActive;

            confirmZone.localScale = _confirmHovered ? Vector3.one * 1.02f : Vector3.one;

            if (confirmLabel != null)
                confirmLabel.color = ColOnDark;
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static bool RectContains(RectTransform rect, Vector2 screenPos)
    {
        if (rect == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, null);
    }

    private static Color HexColor(string hex)
    {
        if (ColorUtility.TryParseHtmlString("#" + hex, out Color c)) return c;
        return Color.white;
    }
}
