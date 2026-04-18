using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Drives SizePanel — built entirely in code, no prefab required.
/// Uses a VerticalLayoutGroup so everything fits in 100vh with no scrolling.
///
/// Hierarchy:
///   SizePanel
///   ├── Header          (absolute, top, 80px) — BackZone + Name + Price
///   └── ContentVLG      (fills below header, VerticalLayoutGroup)
///       ├── ImageSection        280px
///       ├── NameSection          50px
///       ├── PriceSection         40px
///       ├── QtyLabel             30px
///       ├── QtyRow              100px  ← HLG: MINUS | NUM | PLUS
///       ├── SizeLabel            30px  (hidden if single price)
///       ├── SizeRow             120px  (hidden if single price, HLG: S|M|L)
///       ├── PinchBar             40px  (hidden if single price)
///       ├── Spacer             flex=1  (pushes confirm to bottom)
///       └── ConfirmZone         100px
/// </summary>
public class SizeController : MonoBehaviour
{
    // ── Heights (px) ──────────────────────────────────────────────────────────
    private const float H_HEADER   =  80f;
    private const float H_IMAGE    = 280f;
    private const float H_NAME     =  50f;
    private const float H_PRICE    =  40f;
    private const float H_LABEL    =  30f;
    private const float H_QTY      = 100f;
    private const float H_SIZE     = 120f;
    private const float H_PINCH    =  40f;
    private const float H_CONFIRM  = 100f;
    private const float VLG_PAD    =  16f;
    private const float VLG_SPACE  =  12f;

    private const float CONFIRM_DWELL = 3f;

    // ── Design colours ────────────────────────────────────────────────────────
    private static readonly Color C_BG        = Hex("EDE8DF");
    private static readonly Color C_DARK      = Hex("1C1A17");
    private static readonly Color C_CARD      = Hex("E4DDD2");
    private static readonly Color C_BORDER    = Hex("C8BFB0");
    private static readonly Color C_TEXT      = Hex("1C1A17");
    private static readonly Color C_LIGHT     = Hex("EDE8DF");
    private static readonly Color C_GOLD      = Hex("B8976A");
    private static readonly Color C_PLACE     = Hex("D5CEBE");
    private static readonly Color C_MUTED     = Hex("8A7E6F");

    // ── Runtime refs ──────────────────────────────────────────────────────────
    private TextMeshProUGUI  _headerNameTMP;
    private TextMeshProUGUI  _headerPriceTMP;
    private Image            _productImg;
    private TextMeshProUGUI  _nameTMP;
    private TextMeshProUGUI  _priceTMP;

    // Size row
    private GameObject       _sizeLabelGO;
    private GameObject       _sizeRowGO;
    private RectTransform[]  _sizeRTs;
    private Image[]          _sizeBGs;
    private TextMeshProUGUI[]_sizeTMPs;

    // Pinch bar
    private GameObject       _pinchBarGO;
    private Image[]          _pinchDotBGs;   // 3: S M L

    // Qty
    private RectTransform    _minusRT;
    private RectTransform    _plusRT;
    private Image            _minusBG;
    private Image            _plusBG;
    private TextMeshProUGUI  _qtyTMP;

    // Confirm
    private RectTransform    _confirmRT;
    private Image            _confirmBG;
    private Image            _confirmFill;
    private TextMeshProUGUI  _confirmTMP;

    // ── State ─────────────────────────────────────────────────────────────────
    private MenuItem _item;
    private int      _sizeIdx   = 0;
    private int      _qty       = 1;
    private bool     _multiSize;
    private bool     _layoutBuilt;

    private bool  _confirmHovered;
    private float _confirmTimer;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void OnEnable()
    {
        _item = AppState.SelectedItem;
        if (_item == null) return;

        _multiSize = _item.HasMultipleSizes;
        _sizeIdx   = 0;
        _qty       = 1;
        _confirmTimer   = 0f;
        _confirmHovered = false;

        if (!_layoutBuilt) { BuildLayout(); _layoutBuilt = true; }

        Refresh();

        GestureManager.OnCursorMove    += HandleCursorMove;
        GestureManager.OnDwellComplete += HandleAction;
        GestureManager.OnIndexPoint    += HandleAction;
        if (_multiSize) GestureManager.OnPinchSize += HandlePinchSize;
    }

    private void OnDisable()
    {
        GestureManager.OnCursorMove    -= HandleCursorMove;
        GestureManager.OnDwellComplete -= HandleAction;
        GestureManager.OnIndexPoint    -= HandleAction;
        GestureManager.OnPinchSize     -= HandlePinchSize;

        _confirmTimer   = 0f;
        _confirmHovered = false;
        if (_confirmFill != null) _confirmFill.fillAmount = 0f;
        if (_confirmBG   != null) _confirmBG.color = C_DARK;
    }

    private void Update()
    {
        if (AppState.CurrentPanel != KioskPanel.Size) return;
        if (!_confirmHovered) return;

        _confirmTimer += Time.deltaTime;
        float t = Mathf.Clamp01(_confirmTimer / CONFIRM_DWELL);
        if (_confirmFill != null) _confirmFill.fillAmount = t;

        if (_confirmTimer >= CONFIRM_DWELL)
        {
            _confirmTimer   = 0f;
            _confirmHovered = false;
            if (_confirmFill != null) _confirmFill.fillAmount = 0f;
            if (_confirmBG   != null) _confirmBG.color = C_DARK;
            ConfirmAddToCart();
        }
    }

    // ── Layout (once) ─────────────────────────────────────────────────────────

    private void BuildLayout()
    {
        Image panelBg = gameObject.GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        panelBg.color = C_BG;

        BuildHeader();

        // ContentVLG — fills the space below the header
        GameObject vlgGO = MakeGO("ContentVLG", transform);
        RectTransform vlgRT = vlgGO.GetComponent<RectTransform>();
        vlgRT.anchorMin = Vector2.zero; vlgRT.anchorMax = Vector2.one;
        vlgRT.offsetMin = Vector2.zero; vlgRT.offsetMax = new Vector2(0f, -H_HEADER);

        VerticalLayoutGroup vlg    = vlgGO.AddComponent<VerticalLayoutGroup>();
        vlg.childControlHeight     = true;
        vlg.childForceExpandHeight = false;
        vlg.childControlWidth      = true;
        vlg.childForceExpandWidth  = true;
        vlg.spacing                = VLG_SPACE;
        vlg.padding                = new RectOffset(
            (int)VLG_PAD, (int)VLG_PAD, (int)VLG_PAD, (int)VLG_PAD);

        BuildImageSection(vlgGO);
        BuildNameSection(vlgGO);
        BuildPriceSection(vlgGO);
        BuildQtyLabelSection(vlgGO);
        BuildQtyRow(vlgGO);
        BuildSizeLabelSection(vlgGO);
        BuildSizeRow(vlgGO);
        BuildPinchBar(vlgGO);
        BuildSpacer(vlgGO);
        BuildConfirmZone(vlgGO);
    }

    // ── Header ────────────────────────────────────────────────────────────────

    private void BuildHeader()
    {
        GameObject hGO = MakeGO("Header", transform);
        RectTransform hRT = hGO.GetComponent<RectTransform>();
        hRT.anchorMin = new Vector2(0f, 1f); hRT.anchorMax = new Vector2(1f, 1f);
        hRT.pivot     = new Vector2(0.5f, 1f);
        hRT.sizeDelta = new Vector2(0f, H_HEADER);
        hRT.anchoredPosition = Vector2.zero;
        Image hImg = hGO.AddComponent<Image>(); hImg.color = C_BG; hImg.raycastTarget = false;

        // Product name (center, offset for back zone and price)
        GameObject nameGO = MakeGO("HdrName", hGO.transform);
        _headerNameTMP = nameGO.AddComponent<TextMeshProUGUI>();
        _headerNameTMP.fontSize = 20f; _headerNameTMP.fontStyle = FontStyles.Bold;
        _headerNameTMP.color = C_TEXT; _headerNameTMP.alignment = TextAlignmentOptions.Center;
        _headerNameTMP.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform nRT = nameGO.GetComponent<RectTransform>();
        nRT.anchorMin = Vector2.zero; nRT.anchorMax = Vector2.one;
        nRT.offsetMin = new Vector2(160f, 0f); nRT.offsetMax = new Vector2(-120f, 0f);

        // Price (right side)
        GameObject prGO = MakeGO("HdrPrice", hGO.transform);
        _headerPriceTMP = prGO.AddComponent<TextMeshProUGUI>();
        _headerPriceTMP.fontSize = 18f; _headerPriceTMP.fontStyle = FontStyles.Bold;
        _headerPriceTMP.color = C_GOLD; _headerPriceTMP.alignment = TextAlignmentOptions.Right;
        RectTransform prRT = prGO.GetComponent<RectTransform>();
        prRT.anchorMin = new Vector2(1f, 0f); prRT.anchorMax = Vector2.one;
        prRT.offsetMin = new Vector2(-116f, 0f); prRT.offsetMax = new Vector2(-12f, 0f);

        // Back zone (left strip of header)
        GameObject backGO = MakeGO("BackZone", transform); // child of panel, not header, so it stays on top
        RectTransform bRT = backGO.GetComponent<RectTransform>();
        bRT.anchorMin = new Vector2(0f, 1f); bRT.anchorMax = new Vector2(0f, 1f);
        bRT.pivot     = new Vector2(0f, 1f);
        bRT.sizeDelta = new Vector2(160f, H_HEADER);
        bRT.anchoredPosition = Vector2.zero;
        Image bBorder = MakeChild<Image>(backGO, "Border"); bBorder.color = C_BORDER; StretchFull(bBorder.rectTransform);
        Image bBG     = MakeChild<Image>(backGO, "BG");     bBG.color = C_CARD;       StretchInset(bBG.rectTransform, 2f);
        TextMeshProUGUI bLbl = MakeChild<TextMeshProUGUI>(backGO, "Lbl");
        bLbl.text = "\u2190 BACK"; bLbl.fontSize = 14f; bLbl.color = C_MUTED;
        bLbl.alignment = TextAlignmentOptions.Center;
        StretchFull(bLbl.GetComponent<RectTransform>());
        BackZoneController bzc = backGO.AddComponent<BackZoneController>();
        bzc.Init(bBG, bBorder, bLbl);
    }

    // ── Image section ─────────────────────────────────────────────────────────

    private void BuildImageSection(GameObject parent)
    {
        GameObject go = MakeGO("ImageSection", parent.transform);
        LE(go, H_IMAGE);
        _productImg = go.AddComponent<Image>();
        _productImg.color = C_PLACE; _productImg.preserveAspect = true;
    }

    // ── Name ─────────────────────────────────────────────────────────────────

    private void BuildNameSection(GameObject parent)
    {
        GameObject go = MakeGO("NameSection", parent.transform);
        LE(go, H_NAME);
        _nameTMP = go.AddComponent<TextMeshProUGUI>();
        _nameTMP.fontSize = 24f; _nameTMP.fontStyle = FontStyles.Bold;
        _nameTMP.color = C_TEXT; _nameTMP.alignment = TextAlignmentOptions.Center;
        _nameTMP.overflowMode = TextOverflowModes.Ellipsis;
    }

    // ── Price ─────────────────────────────────────────────────────────────────

    private void BuildPriceSection(GameObject parent)
    {
        GameObject go = MakeGO("PriceSection", parent.transform);
        LE(go, H_PRICE);
        _priceTMP = go.AddComponent<TextMeshProUGUI>();
        _priceTMP.fontSize = 20f; _priceTMP.color = C_GOLD;
        _priceTMP.alignment = TextAlignmentOptions.Center;
    }

    // ── Qty label ─────────────────────────────────────────────────────────────

    private void BuildQtyLabelSection(GameObject parent)
    {
        GameObject go = MakeGO("QtyLabel", parent.transform);
        LE(go, H_LABEL);
        TextMeshProUGUI lbl = go.AddComponent<TextMeshProUGUI>();
        lbl.text = "── QUANTITY ──"; lbl.fontSize = 12f;
        lbl.color = C_MUTED; lbl.alignment = TextAlignmentOptions.Center;
        lbl.fontStyle = FontStyles.Bold;
    }

    // ── Quantity row ──────────────────────────────────────────────────────────

    private void BuildQtyRow(GameObject parent)
    {
        GameObject row = MakeGO("QtyRow", parent.transform);
        LE(row, H_QTY);
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment        = TextAnchor.MiddleCenter;
        hlg.childControlHeight    = true;
        hlg.childForceExpandHeight = false;
        hlg.childControlWidth     = false;
        hlg.childForceExpandWidth  = false;
        hlg.spacing               = 20f;

        // MINUS
        _minusRT = BuildQtyButton(row, "\u2212", out _minusBG); // −
        // NUM
        GameObject numGO = MakeGO("QtyNum", row.transform);
        LayoutElement numLE = numGO.AddComponent<LayoutElement>();
        numLE.preferredWidth = 120f; numLE.preferredHeight = H_QTY;
        numLE.minHeight      = H_QTY;
        _qtyTMP = numGO.AddComponent<TextMeshProUGUI>();
        _qtyTMP.text = "1"; _qtyTMP.fontSize = 48f; _qtyTMP.fontStyle = FontStyles.Bold;
        _qtyTMP.color = C_TEXT; _qtyTMP.alignment = TextAlignmentOptions.Center;
        // PLUS
        _plusRT = BuildQtyButton(row, "+", out _plusBG);
    }

    private RectTransform BuildQtyButton(GameObject parent, string symbol, out Image bgImg)
    {
        GameObject go = MakeGO("Btn_" + symbol, parent.transform);
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.preferredWidth  = 100f; le.preferredHeight = 100f;
        le.minWidth        = 100f; le.minHeight       = 100f;
        Image border = MakeChild<Image>(go, "Border"); border.color = C_BORDER; StretchFull(border.rectTransform);
        bgImg = MakeChild<Image>(go, "BG"); bgImg.color = C_CARD; StretchInset(bgImg.rectTransform, 2f);
        TextMeshProUGUI lbl = MakeChild<TextMeshProUGUI>(go, "Lbl");
        lbl.text = symbol; lbl.fontSize = 40f; lbl.fontStyle = FontStyles.Bold;
        lbl.color = C_TEXT; lbl.alignment = TextAlignmentOptions.Center;
        StretchFull(lbl.GetComponent<RectTransform>());
        return go.GetComponent<RectTransform>();
    }

    // ── Size label ────────────────────────────────────────────────────────────

    private void BuildSizeLabelSection(GameObject parent)
    {
        _sizeLabelGO = MakeGO("SizeLabel", parent.transform);
        LE(_sizeLabelGO, H_LABEL);
        TextMeshProUGUI lbl = _sizeLabelGO.AddComponent<TextMeshProUGUI>();
        lbl.text = "── SIZE ──"; lbl.fontSize = 12f;
        lbl.color = C_MUTED; lbl.alignment = TextAlignmentOptions.Center;
        lbl.fontStyle = FontStyles.Bold;
    }

    // ── Size row ──────────────────────────────────────────────────────────────

    private void BuildSizeRow(GameObject parent)
    {
        _sizeRowGO = MakeGO("SizeRow", parent.transform);
        LE(_sizeRowGO, H_SIZE);
        HorizontalLayoutGroup hlg = _sizeRowGO.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment        = TextAnchor.MiddleCenter;
        hlg.childControlHeight    = true;
        hlg.childForceExpandHeight = false;
        hlg.childControlWidth     = false;
        hlg.childForceExpandWidth  = false;
        hlg.spacing               = 16f;

        int count = _item != null ? Mathf.Min(_item.prices.Length, 3) : 3;
        _sizeRTs  = new RectTransform[count];
        _sizeBGs  = new Image[count];
        _sizeTMPs = new TextMeshProUGUI[count];
        string[] defaults = { "S", "M", "L" };

        for (int i = 0; i < count; i++)
        {
            GameObject zone = MakeGO("SizeZone_" + i, _sizeRowGO.transform);
            LayoutElement le = zone.AddComponent<LayoutElement>();
            le.preferredWidth  = 180f; le.preferredHeight = H_SIZE;
            le.minWidth        = 180f; le.minHeight       = H_SIZE;
            _sizeRTs[i] = zone.GetComponent<RectTransform>();

            Image border = MakeChild<Image>(zone, "Border"); border.color = C_BORDER; StretchFull(border.rectTransform);
            _sizeBGs[i]  = MakeChild<Image>(zone, "BG");     _sizeBGs[i].color = C_CARD; StretchInset(_sizeBGs[i].rectTransform, 2f);

            _sizeTMPs[i] = MakeChild<TextMeshProUGUI>(zone, "Lbl");
            string lbl = _item != null ? _item.GetSizeLabel(i) : "";
            if (string.IsNullOrEmpty(lbl)) lbl = i < defaults.Length ? defaults[i] : i.ToString();
            string price = _item != null ? "\u20ac" + _item.prices[i].ToString("F2") : "";
            _sizeTMPs[i].text = lbl + "\n" + price;
            _sizeTMPs[i].fontSize = 18f; _sizeTMPs[i].fontStyle = FontStyles.Bold;
            _sizeTMPs[i].color = C_TEXT; _sizeTMPs[i].alignment = TextAlignmentOptions.Center;
            StretchFull(_sizeTMPs[i].GetComponent<RectTransform>());
        }
    }

    // ── Pinch bar ─────────────────────────────────────────────────────────────

    private void BuildPinchBar(GameObject parent)
    {
        _pinchBarGO = MakeGO("PinchBar", parent.transform);
        LE(_pinchBarGO, H_PINCH);
        HorizontalLayoutGroup hlg = _pinchBarGO.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment        = TextAnchor.MiddleCenter;
        hlg.childControlHeight    = true;
        hlg.childForceExpandHeight = true;
        hlg.childControlWidth     = false;
        hlg.childForceExpandWidth  = false;
        hlg.spacing               = 4f;
        hlg.padding               = new RectOffset(8, 8, 6, 6);

        _pinchDotBGs = new Image[3];
        string[] labels = { "S", "M", "L" };
        for (int i = 0; i < 3; i++)
        {
            GameObject dot = MakeGO("Dot_" + labels[i], _pinchBarGO.transform);
            LayoutElement le = dot.AddComponent<LayoutElement>();
            le.preferredWidth = 80f; le.minWidth = 80f;
            _pinchDotBGs[i] = dot.AddComponent<Image>();
            _pinchDotBGs[i].color = C_BORDER;
            TextMeshProUGUI lbl = MakeChild<TextMeshProUGUI>(dot, "Lbl");
            lbl.text = labels[i]; lbl.fontSize = 11f; lbl.fontStyle = FontStyles.Bold;
            lbl.color = C_MUTED; lbl.alignment = TextAlignmentOptions.Center;
            StretchFull(lbl.GetComponent<RectTransform>());
        }
    }

    // ── Spacer ────────────────────────────────────────────────────────────────

    private void BuildSpacer(GameObject parent)
    {
        GameObject go = MakeGO("Spacer", parent.transform);
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.flexibleHeight = 1f;
        le.minHeight      = 8f;
    }

    // ── Confirm zone ──────────────────────────────────────────────────────────

    private void BuildConfirmZone(GameObject parent)
    {
        GameObject go = MakeGO("ConfirmZone", parent.transform);
        LE(go, H_CONFIRM);
        _confirmRT = go.GetComponent<RectTransform>();

        _confirmBG = go.AddComponent<Image>();
        _confirmBG.color = C_DARK;

        // Gold fill bar — sits behind text
        GameObject fillGO = MakeGO("ConfirmFill", go.transform);
        _confirmFill = fillGO.AddComponent<Image>();
        _confirmFill.color      = C_GOLD;
        _confirmFill.type       = Image.Type.Filled;
        _confirmFill.fillMethod = Image.FillMethod.Horizontal;
        _confirmFill.fillAmount = 0f;
        _confirmFill.raycastTarget = false;
        StretchFull(_confirmFill.rectTransform);

        _confirmTMP = MakeChild<TextMeshProUGUI>(go, "Label");
        _confirmTMP.text      = "HOLD TO CONFIRM — ADD TO BAG";
        _confirmTMP.fontSize  = 16f; _confirmTMP.fontStyle = FontStyles.Bold;
        _confirmTMP.color     = C_LIGHT;
        _confirmTMP.alignment = TextAlignmentOptions.Center;
        StretchFull(_confirmTMP.GetComponent<RectTransform>());
    }

    // ── Refresh ───────────────────────────────────────────────────────────────

    private void Refresh()
    {
        if (_item == null) return;

        // Header
        if (_headerNameTMP  != null) _headerNameTMP.text = _item.itemName?.ToUpper() ?? "";

        // Image
        if (_productImg != null)
        {
            if (_item.itemImage != null) { _productImg.sprite = _item.itemImage; _productImg.color = Color.white; }
            else                          { _productImg.sprite = null;            _productImg.color = C_PLACE; }
        }

        // Name
        if (_nameTMP != null) _nameTMP.text = _item.itemName?.ToUpper() ?? "";

        // Size section visibility
        if (_sizeLabelGO != null) _sizeLabelGO.SetActive(_multiSize);
        if (_sizeRowGO   != null) _sizeRowGO.SetActive(_multiSize);
        if (_pinchBarGO  != null) _pinchBarGO.SetActive(_multiSize);

        RefreshSizeVisuals();
        RefreshPriceDisplay();
    }

    private void RefreshSizeVisuals()
    {
        if (_sizeBGs == null) return;
        for (int i = 0; i < _sizeBGs.Length; i++)
        {
            bool sel = i == _sizeIdx;
            _sizeBGs[i].color  = sel ? C_DARK : C_CARD;
            _sizeTMPs[i].color = sel ? C_LIGHT : C_TEXT;
        }
    }

    private void RefreshPriceDisplay()
    {
        float price = GetPrice();
        string priceStr = "\u20ac" + price.ToString("F2");
        if (_priceTMP     != null) _priceTMP.text     = priceStr;
        if (_headerPriceTMP != null) _headerPriceTMP.text = priceStr;
        if (_qtyTMP       != null) _qtyTMP.text       = _qty.ToString();
        if (_confirmTMP   != null)
            _confirmTMP.text = $"HOLD TO CONFIRM — ADD TO BAG  ({_qty}\u00d7 \u20ac{price:F2})";
    }

    private float GetPrice()
    {
        if (_item == null) return 0f;
        return _item.GetPrice(_sizeIdx) * _qty;
    }

    // ── Gesture handlers ──────────────────────────────────────────────────────

    private void HandleCursorMove(Vector2 pos)
    {
        if (AppState.CurrentPanel != KioskPanel.Size) return;

        // Confirm hover
        bool onConfirm = Hit(_confirmRT, pos);
        if (onConfirm != _confirmHovered)
        {
            _confirmHovered = onConfirm;
            if (!_confirmHovered) { _confirmTimer = 0f; if (_confirmFill != null) _confirmFill.fillAmount = 0f; }
            if (_confirmBG != null) _confirmBG.color = _confirmHovered ? C_GOLD : C_DARK;
        }

        // Qty button tints
        if (_minusBG != null) _minusBG.color = Hit(_minusRT, pos) ? C_DARK : C_CARD;
        if (_plusBG  != null) _plusBG.color  = Hit(_plusRT,  pos) ? C_DARK : C_CARD;
    }

    private void HandleAction(Vector2 pos)
    {
        if (AppState.CurrentPanel != KioskPanel.Size) return;

        // Size zones
        if (_sizeRTs != null && _multiSize)
        {
            for (int i = 0; i < _sizeRTs.Length; i++)
            {
                if (Hit(_sizeRTs[i], pos))
                {
                    _sizeIdx = i;
                    RefreshSizeVisuals();
                    RefreshPriceDisplay();
                    return;
                }
            }
        }

        // Minus
        if (Hit(_minusRT, pos))
        {
            _qty = Mathf.Max(1, _qty - 1);
            RefreshPriceDisplay(); return;
        }

        // Plus
        if (Hit(_plusRT, pos))
        {
            _qty = Mathf.Min(9, _qty + 1);
            RefreshPriceDisplay(); return;
        }
    }

    private void HandlePinchSize(string size)
    {
        if (AppState.CurrentPanel != KioskPanel.Size) return;
        if (_sizeRTs == null) return;

        string[] defaults = { "S", "M", "L" };
        for (int i = 0; i < _sizeRTs.Length; i++)
        {
            string lbl = _item.GetSizeLabel(i);
            if (string.IsNullOrEmpty(lbl) && i < defaults.Length) lbl = defaults[i];
            if (lbl == size) { _sizeIdx = i; RefreshSizeVisuals(); RefreshPriceDisplay(); break; }
        }

        // Highlight matching pinch dot
        if (_pinchDotBGs != null)
        {
            string[] ds = { "S", "M", "L" };
            for (int i = 0; i < _pinchDotBGs.Length; i++)
                _pinchDotBGs[i].color = ds[i] == size ? C_GOLD : C_BORDER;
        }
    }

    // ── Cart confirm ──────────────────────────────────────────────────────────

    private void ConfirmAddToCart()
    {
        if (_item == null) return;

        float  unit  = _item.GetPrice(_sizeIdx);
        string size  = _item.GetSizeLabel(_sizeIdx);
        if (string.IsNullOrEmpty(size))
        {
            string[] d = { "S", "M", "L" };
            size = _sizeIdx < d.Length ? d[_sizeIdx] : _sizeIdx.ToString();
        }

        AppState.CartItems.Add(new CartItem(_item, size, unit, _qty));
        AppState.SelectedItem = null;
        UIFlowController.Instance.ShowCategory();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>Sets a LayoutElement with preferredHeight and minHeight on go.</summary>
    private static void LE(GameObject go, float h)
    {
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.preferredHeight = h;
        le.minHeight       = h;
    }

    private static bool Hit(RectTransform rt, Vector2 screenPos)
    {
        if (rt == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null);
    }

    private static GameObject MakeGO(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static T MakeChild<T>(GameObject parent, string name) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        return go.AddComponent<T>();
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

    private static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString("#" + h, out Color c); return c;
    }
}
