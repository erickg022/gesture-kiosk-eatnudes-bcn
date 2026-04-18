using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Drives the ItemPanel — builds a scrollable 2-column product grid entirely in code.
/// No prefabs required. Hierarchy is built once on first OnEnable; cards are
/// destroyed and recreated on every subsequent show.
///
/// Header layout (80 px tall, full width):
///   ┌──────────────┬───────────────────────────────────────┐
///   │  ← BACK      │        CATEGORY NAME (centred)        │
///   │  160 × 80    │       fills remaining width           │
///   └──────────────┴───────────────────────────────────────┘
///
/// Grid fills exactly 2 × 2 cards in the viewport at any resolution.
/// Cell size is derived from the Canvas RectTransform (not Screen.width/height).
///
/// Scroll hint bar (40 px, bottom of panel) appears when there are > 4 items and
/// the user has not yet scrolled to the bottom.
/// </summary>
public class ItemController : MonoBehaviour
{
    // ── Layout constants ──────────────────────────────────────────────────────
    private const float HEADER_H   = 80f;
    private const float HINTBAR_H  = 60f;   // bottom reserved zone
    private const float PAD_SIDE   = 8f;
    private const float PAD_VERT   = 8f;
    private const float GAP_X      = 10f;
    private const float GAP_Y      = 10f;
    private const float MIN_CELL_W = 280f;
    private const float MIN_CELL_H = 420f;

    // ── Design tokens ─────────────────────────────────────────────────────────
    private static readonly Color PANEL_BG    = Hex("EDE8DF");
    private static readonly Color HEADER_BG   = Hex("EDE8DF");
    private static readonly Color HEADER_TEXT = Hex("1C1A17");

    // ── Private refs ──────────────────────────────────────────────────────────
    private Canvas           _rootCanvas;
    private GridLayoutGroup  _glg;
    private RectTransform    _contentRT;
    private ScrollRect       _scrollRect;
    private Transform        _cardContent;
    private TextMeshProUGUI  _titleText;
    private CanvasGroup      _hintBarCG;     // scroll hint bar visibility
    private bool             _showScrollHint; // true when category has > 4 items
    private Coroutine        _buildCoroutine;
    private bool             _layoutBuilt;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void OnEnable()
    {
        _rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;

        if (!_layoutBuilt)
        {
            BuildLayout();
            _layoutBuilt = true;
        }

        UpdateTitle();

        if (_buildCoroutine != null) StopCoroutine(_buildCoroutine);
        _buildCoroutine = StartCoroutine(BuildCardsDelayed());

        GestureManager.OnScrollDelta += HandleScroll;
    }

    private void OnDisable()
    {
        GestureManager.OnScrollDelta -= HandleScroll;

        if (_buildCoroutine != null)
        {
            StopCoroutine(_buildCoroutine);
            _buildCoroutine = null;
        }

        ClearCards();

        // Reset hint so it doesn't flash stale state next show.
        if (_hintBarCG != null) _hintBarCG.alpha = 0f;
        _showScrollHint = false;
    }

    private void Update()
    {
        // Update scroll hint visibility every frame while panel is active.
        if (_hintBarCG == null || _scrollRect == null) return;

        bool show = _showScrollHint
                    && _scrollRect.verticalNormalizedPosition > 0.05f;
        _hintBarCG.alpha = show ? 1f : 0f;
    }

    // ── Gesture: two-finger scroll ────────────────────────────────────────────

    private const float SCROLL_SPEED = 1200f;   // px/s injected into ScrollRect velocity
    private const float SCROLL_NOISE = 0.08f;   // ignore deltas below this (hand jitter)

    private void HandleScroll(float delta)
    {
        if (AppState.CurrentPanel != KioskPanel.Item) return;
        if (_scrollRect == null) return;
        if (Mathf.Abs(delta) < SCROLL_NOISE) return;

        // Inject velocity — ScrollRect's inertia (decelerationRate=0.5) carries it forward,
        // so one deliberate finger movement keeps scrolling without needing to repeat.
        // Negative delta (fingers move up) → positive Y velocity → content scrolls up → reveals items below.
        _scrollRect.velocity = new Vector2(0f, -delta * SCROLL_SPEED);
    }

    // ── Delayed card builder ──────────────────────────────────────────────────

    private IEnumerator BuildCardsDelayed()
    {
        yield return null;  // frame 1 — Canvas begins layout pass
        yield return null;  // frame 2 — Canvas finishes layout pass

        ApplyCellSize();
        BuildCards();

        _buildCoroutine = null;
    }

    // ── Cell-size calculation ─────────────────────────────────────────────────

    private void ApplyCellSize()
    {
        if (_glg == null) return;

        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas == null)
        {
            Debug.LogWarning("[ItemController] ApplyCellSize: no parent Canvas found.");
            return;
        }

        RectTransform canvasRect = parentCanvas.GetComponent<RectTransform>();
        float canvasW = canvasRect.rect.width;
        float canvasH = canvasRect.rect.height;

        float cellW = (canvasW - PAD_SIDE * 2 - GAP_X) / 2f;
        float cellH = (canvasH - HEADER_H - HINTBAR_H - PAD_VERT * 2 - GAP_Y) / 2f;

        cellW = Mathf.Max(cellW, MIN_CELL_W);
        cellH = Mathf.Max(cellH, MIN_CELL_H);

        _glg.cellSize = new Vector2(cellW, cellH);

        Debug.Log($"[ItemController] Canvas: {canvasW:F0}×{canvasH:F0}  " +
                  $"Cell: {cellW:F0}×{cellH:F0}");
    }

    // ── Layout construction (runs once) ───────────────────────────────────────

    private void BuildLayout()
    {
        // ── Panel background ──────────────────────────────────────────────────
        Image panelBg = gameObject.GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        panelBg.color = PANEL_BG;

        // ── Header bar ────────────────────────────────────────────────────────
        GameObject headerGO = new GameObject("ItemHeader", typeof(RectTransform));
        headerGO.transform.SetParent(transform, false);
        RectTransform headerRT = headerGO.GetComponent<RectTransform>();
        headerRT.anchorMin        = new Vector2(0f, 1f);
        headerRT.anchorMax        = new Vector2(1f, 1f);
        headerRT.pivot            = new Vector2(0.5f, 1f);
        headerRT.sizeDelta        = new Vector2(0f, HEADER_H);
        headerRT.anchoredPosition = Vector2.zero;
        Image headerImg = headerGO.AddComponent<Image>();
        headerImg.color         = HEADER_BG;
        headerImg.raycastTarget = false;

        BuildBackZone(headerGO);

        GameObject titleGO = new GameObject("CategoryTitle", typeof(RectTransform));
        titleGO.transform.SetParent(headerGO.transform, false);
        _titleText = titleGO.AddComponent<TextMeshProUGUI>();
        _titleText.fontSize     = 26f;
        _titleText.fontStyle    = FontStyles.Bold;
        _titleText.color        = HEADER_TEXT;
        _titleText.alignment    = TextAlignmentOptions.Center;
        _titleText.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform titleRT = titleGO.GetComponent<RectTransform>();
        titleRT.anchorMin = Vector2.zero;
        titleRT.anchorMax = Vector2.one;
        titleRT.offsetMin = new Vector2(160f,  0f);
        titleRT.offsetMax = new Vector2(-12f,  0f);

        // ── Scroll area ───────────────────────────────────────────────────────
        GameObject scrollGO = new GameObject("ScrollArea", typeof(RectTransform));
        scrollGO.transform.SetParent(transform, false);
        RectTransform scrollRT = scrollGO.GetComponent<RectTransform>();
        scrollRT.anchorMin = Vector2.zero;
        scrollRT.anchorMax = Vector2.one;
        scrollRT.offsetMin = new Vector2(0f,  HINTBAR_H);
        scrollRT.offsetMax = new Vector2(0f, -HEADER_H);

        // ── Viewport (mask) ───────────────────────────────────────────────────
        GameObject vpGO = new GameObject("Viewport", typeof(RectTransform));
        vpGO.transform.SetParent(scrollGO.transform, false);
        RectTransform vpRT = vpGO.GetComponent<RectTransform>();
        vpRT.anchorMin = Vector2.zero; vpRT.anchorMax = Vector2.one;
        vpRT.offsetMin = Vector2.zero; vpRT.offsetMax = Vector2.zero;
        Image vpImg = vpGO.AddComponent<Image>();
        vpImg.color = new Color(1f, 1f, 1f, 0.01f);
        Mask mask = vpGO.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        // ── Content (grid) ────────────────────────────────────────────────────
        GameObject contentGO = new GameObject("Content", typeof(RectTransform));
        contentGO.transform.SetParent(vpGO.transform, false);
        _contentRT           = contentGO.GetComponent<RectTransform>();
        _contentRT.anchorMin = new Vector2(0f, 1f);
        _contentRT.anchorMax = new Vector2(1f, 1f);
        _contentRT.pivot     = new Vector2(0.5f, 1f);
        _contentRT.sizeDelta = Vector2.zero;

        _glg                 = contentGO.AddComponent<GridLayoutGroup>();
        _glg.constraint      = GridLayoutGroup.Constraint.FixedColumnCount;
        _glg.constraintCount = 2;
        _glg.startCorner     = GridLayoutGroup.Corner.UpperLeft;
        _glg.startAxis       = GridLayoutGroup.Axis.Horizontal;
        _glg.cellSize        = new Vector2(MIN_CELL_W, MIN_CELL_H); // overwritten by ApplyCellSize
        _glg.spacing         = new Vector2(GAP_X, GAP_Y);
        _glg.padding         = new RectOffset(
                                   (int)PAD_SIDE, (int)PAD_SIDE,
                                   (int)PAD_VERT, (int)PAD_VERT);
        _glg.childAlignment  = TextAnchor.UpperCenter;

        ContentSizeFitter csf = contentGO.AddComponent<ContentSizeFitter>();
        csf.verticalFit       = ContentSizeFitter.FitMode.PreferredSize;

        // ── ScrollRect ────────────────────────────────────────────────────────
        _scrollRect                  = scrollGO.AddComponent<ScrollRect>();
        _scrollRect.viewport         = vpRT;
        _scrollRect.content          = _contentRT;
        _scrollRect.horizontal       = false;
        _scrollRect.vertical         = true;
        _scrollRect.movementType     = ScrollRect.MovementType.Clamped;
        _scrollRect.inertia          = true;
        _scrollRect.decelerationRate = 0.5f;
        _scrollRect.scrollSensitivity = 30f;
        // No scrollbar components added — scrollbar UI is disabled by omission.

        _cardContent = contentGO.transform;

        // ── Scroll hint bar ───────────────────────────────────────────────────
        BuildScrollHint();
    }

    // ── Scroll hint bar ───────────────────────────────────────────────────────

    /// <summary>
    /// 40 px bar sitting inside the bottom reserved zone (HINTBAR_H = 60 px).
    /// Visibility driven by Update() — shown only when items > 4 AND not at bottom.
    /// </summary>
    private void BuildScrollHint()
    {
        GameObject hintGO = new GameObject("ScrollHint", typeof(RectTransform));
        hintGO.transform.SetParent(transform, false);

        // Anchored to the bottom of the panel, inside the HINTBAR_H zone.
        RectTransform hintRT = hintGO.GetComponent<RectTransform>();
        hintRT.anchorMin        = new Vector2(0f, 0f);
        hintRT.anchorMax        = new Vector2(1f, 0f);
        hintRT.pivot            = new Vector2(0.5f, 0f);
        hintRT.sizeDelta        = new Vector2(0f, 40f);
        hintRT.anchoredPosition = new Vector2(0f, 10f);  // 10 px above panel bottom

        Image hintBg = hintGO.AddComponent<Image>();
        hintBg.color         = Hex("D5CEBE");
        hintBg.raycastTarget = false;

        TextMeshProUGUI hintText = MakeChild<TextMeshProUGUI>(hintGO, "HintText");
        hintText.text      = "\u270c SCROLL FOR MORE";   // ✌ SCROLL FOR MORE
        hintText.fontSize  = 11f;
        hintText.color     = Hex("8A7E6F");
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.raycastTarget = false;
        StretchFull(hintText.GetComponent<RectTransform>());

        // CanvasGroup drives alpha — no SetActive calls needed.
        _hintBarCG                = hintGO.AddComponent<CanvasGroup>();
        _hintBarCG.alpha          = 0f;
        _hintBarCG.blocksRaycasts = false;
        _hintBarCG.interactable   = false;
    }

    // ── Back zone ─────────────────────────────────────────────────────────────

    private void BuildBackZone(GameObject parent)
    {
        GameObject zoneGO = new GameObject("BackZone", typeof(RectTransform));
        zoneGO.transform.SetParent(parent.transform, false);

        RectTransform rt = zoneGO.GetComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0f, 0f);
        rt.anchorMax        = new Vector2(0f, 1f);
        rt.pivot            = new Vector2(0f, 0.5f);
        rt.sizeDelta        = new Vector2(160f, 0f);
        rt.anchoredPosition = Vector2.zero;

        Image border = MakeChild<Image>(zoneGO, "Border");
        border.color = Hex("C8BFB0");
        StretchFull(border.rectTransform);

        Image bg = MakeChild<Image>(zoneGO, "Background");
        bg.color = Hex("E4DDD2");
        StretchInset(bg.rectTransform, 2f);

        TextMeshProUGUI label = MakeChild<TextMeshProUGUI>(zoneGO, "Label");
        label.text      = "\u2190 BACK";   // ← BACK
        label.fontSize  = 14f;
        label.color     = Hex("8A7E6F");
        label.alignment = TextAlignmentOptions.Center;
        StretchFull(label.GetComponent<RectTransform>());

        BackZoneController bzc = zoneGO.AddComponent<BackZoneController>();
        bzc.Init(bg, border, label);
    }

    // ── Title (immediate, no layout dependency) ───────────────────────────────

    private void UpdateTitle()
    {
        if (_titleText == null) return;
        MenuCategory cat = AppState.SelectedCategory;
        _titleText.text = cat != null && cat.categoryName != null
                          ? cat.categoryName.ToUpper() : "";
    }

    // ── Card building (runs after 2-frame delay) ──────────────────────────────

    private void BuildCards()
    {
        MenuCategory cat = AppState.SelectedCategory;
        ClearCards();

        if (cat == null || cat.items == null || cat.items.Length == 0)
        {
            Debug.LogWarning("[ItemController] No items in selected category.");
            _showScrollHint = false;
            return;
        }

        foreach (MenuItem item in cat.items)
        {
            if (item == null) continue;
            CreateCard(item);
        }

        // Append 2 placeholder cards for every category except Acai,
        // so the grid always has enough content to scroll.
        bool isAcai = cat.categoryName != null &&
                      cat.categoryName.IndexOf("acai", System.StringComparison.OrdinalIgnoreCase) >= 0;
        if (!isAcai)
        {
            CreatePlaceholderCard();
            CreatePlaceholderCard();
        }

        int totalCards = cat.items.Length + (!isAcai ? 2 : 0);

        // Show hint bar only when there are more cards than the 2×2 visible rows.
        _showScrollHint = totalCards > 4;

        Canvas.ForceUpdateCanvases();
        if (_scrollRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(
                _scrollRect.GetComponent<RectTransform>());

        if (_scrollRect != null)
            _scrollRect.verticalNormalizedPosition = 1f;

        Debug.Log($"[ItemController] Built {totalCards} cards (real={cat.items.Length})  " +
                  $"hint={_showScrollHint}");
    }

    private void CreateCard(MenuItem item)
    {
        if (_cardContent == null) return;

        GameObject root = new GameObject("Card_" + item.itemName, typeof(RectTransform));
        root.transform.SetParent(_cardContent, false);

        ItemCard card = root.AddComponent<ItemCard>();

        Image border = MakeChild<Image>(root, "Border");
        border.color = Hex("C8BFB0");
        StretchFull(border.rectTransform);

        Image bg = MakeChild<Image>(root, "Background");
        bg.color = Hex("E4DDD2");
        StretchInset(bg.rectTransform, 2f);

        // Product image — top 55 % of card
        GameObject imgGO = new GameObject("ProductImage", typeof(RectTransform));
        imgGO.transform.SetParent(root.transform, false);
        Image productImg = imgGO.AddComponent<Image>();
        productImg.color = Hex("D5CEBE");
        if (item.itemImage != null)
        {
            productImg.sprite         = item.itemImage;
            productImg.color          = Color.white;
            productImg.preserveAspect = true;
        }
        RectTransform imgRT = imgGO.GetComponent<RectTransform>();
        imgRT.anchorMin = new Vector2(0.04f, 0.44f);
        imgRT.anchorMax = new Vector2(0.96f, 0.97f);
        imgRT.offsetMin = Vector2.zero; imgRT.offsetMax = Vector2.zero;

        // Name
        TextMeshProUGUI nameTmp = MakeChild<TextMeshProUGUI>(root, "NameText");
        nameTmp.text         = item.itemName != null ? item.itemName.ToUpper() : "";
        nameTmp.fontSize     = 18f;
        nameTmp.fontStyle    = FontStyles.Bold;
        nameTmp.color        = Hex("1C1A17");
        nameTmp.alignment    = TextAlignmentOptions.Center;
        nameTmp.overflowMode = TextOverflowModes.Ellipsis;
        RectTransform nameRT = nameTmp.GetComponent<RectTransform>();
        nameRT.anchorMin = new Vector2(0.04f, 0.30f);
        nameRT.anchorMax = new Vector2(0.96f, 0.44f);
        nameRT.offsetMin = Vector2.zero; nameRT.offsetMax = Vector2.zero;

        // Description
        TextMeshProUGUI descTmp = MakeChild<TextMeshProUGUI>(root, "DescText");
        descTmp.text            = item.shortDescription ?? "";
        descTmp.fontSize        = 13f;
        descTmp.color           = Hex("8A7E6F");
        descTmp.alignment       = TextAlignmentOptions.Center;
        descTmp.overflowMode    = TextOverflowModes.Ellipsis;
        descTmp.maxVisibleLines = 1;
        RectTransform descRT = descTmp.GetComponent<RectTransform>();
        descRT.anchorMin = new Vector2(0.04f, 0.18f);
        descRT.anchorMax = new Vector2(0.96f, 0.30f);
        descRT.offsetMin = Vector2.zero; descRT.offsetMax = Vector2.zero;

        // Price container
        GameObject priceGO = new GameObject("PriceContainer", typeof(RectTransform));
        priceGO.transform.SetParent(root.transform, false);
        HorizontalLayoutGroup hlg = priceGO.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing               = 8f;
        hlg.childAlignment        = TextAnchor.MiddleCenter;
        hlg.childForceExpandWidth  = false;
        hlg.childForceExpandHeight = false;
        hlg.padding = new RectOffset(8, 8, 4, 4);
        RectTransform priceRT = priceGO.GetComponent<RectTransform>();
        priceRT.anchorMin = new Vector2(0.04f, 0.02f);
        priceRT.anchorMax = new Vector2(0.96f, 0.18f);
        priceRT.offsetMin = Vector2.zero; priceRT.offsetMax = Vector2.zero;

        if (item.prices != null)
        {
            for (int i = 0; i < item.prices.Length; i++)
            {
                bool isDark = (i == 0);
                GameObject pillGO = new GameObject("Pill" + i, typeof(RectTransform));
                pillGO.transform.SetParent(priceGO.transform, false);
                Image pillBg = pillGO.AddComponent<Image>();
                pillBg.color = isDark ? Hex("1C1A17") : Hex("C8BFB0");
                LayoutElement le = pillGO.AddComponent<LayoutElement>();
                le.preferredWidth = 90f; le.preferredHeight = 28f;

                TextMeshProUGUI pillTmp = MakeChild<TextMeshProUGUI>(pillGO, "PillLabel");
                pillTmp.fontSize  = 12f;
                pillTmp.color     = isDark ? Hex("EDE8DF") : Hex("1C1A17");
                pillTmp.alignment = TextAlignmentOptions.Center;
                string sz = item.GetSizeLabel(i);
                pillTmp.text = string.IsNullOrEmpty(sz)
                               ? "\u20ac" + item.prices[i].ToString("F2")
                               : sz + " \u20ac" + item.prices[i].ToString("F2");
                StretchFull(pillTmp.GetComponent<RectTransform>());
            }
        }

        card.Init(bg, border, productImg, nameTmp, descTmp, priceGO.transform, _rootCanvas);
        card.Setup(item, OnItemSelected);
    }

    private void CreatePlaceholderCard()
    {
        if (_cardContent == null) return;

        GameObject root = new GameObject("Card_Placeholder", typeof(RectTransform));
        root.transform.SetParent(_cardContent, false);

        Image border = MakeChild<Image>(root, "Border");
        border.color = Hex("C8BFB0");
        StretchFull(border.rectTransform);

        Image bg = MakeChild<Image>(root, "Background");
        bg.color = Hex("E4DDD2");
        StretchInset(bg.rectTransform, 2f);

        // Placeholder image area
        GameObject imgGO = new GameObject("ProductImage", typeof(RectTransform));
        imgGO.transform.SetParent(root.transform, false);
        Image productImg = imgGO.AddComponent<Image>();
        productImg.color = Hex("D5CEBE");
        RectTransform imgRT = imgGO.GetComponent<RectTransform>();
        imgRT.anchorMin = new Vector2(0.04f, 0.44f);
        imgRT.anchorMax = new Vector2(0.96f, 0.97f);
        imgRT.offsetMin = Vector2.zero; imgRT.offsetMax = Vector2.zero;
    }

    private void ClearCards()
    {
        if (_cardContent == null) return;
        for (int i = _cardContent.childCount - 1; i >= 0; i--)
            Destroy(_cardContent.GetChild(i).gameObject);
    }

    // ── Selection callback ────────────────────────────────────────────────────

    private void OnItemSelected(MenuItem item)
    {
        if (UIFlowController.Instance != null)
            UIFlowController.Instance.ShowSize(item);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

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
