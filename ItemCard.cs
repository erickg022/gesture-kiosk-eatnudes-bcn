using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Represents a single product card in the item grid.
/// Visual references are injected by ItemController.CreateCard() via Init().
/// Selection: GestureManager.OnDwellComplete (1.5 s) OR OnIndexPoint (immediate).
/// Hit-testing uses the parent canvas camera for correct Overlay vs Camera mode detection.
/// </summary>
public class ItemCard : MonoBehaviour
{
    // ── Design colours ────────────────────────────────────────────────────────
    private static readonly Color BG_NORMAL     = Hex("E4DDD2");
    private static readonly Color BG_HOVER      = Hex("D4CEC4");
    private static readonly Color BORDER_NORMAL = Hex("C8BFB0");
    private static readonly Color BORDER_HOVER  = Hex("1C1A17");

    // ── Visual refs (injected via Init) ───────────────────────────────────────
    private Image           _bg;
    private Image           _border;
    private Image           _productImage;
    private TextMeshProUGUI _nameText;
    private TextMeshProUGUI _descText;
    private Transform       _priceContainer;

    // ── Private state ─────────────────────────────────────────────────────────
    private MenuItem         _item;
    private Action<MenuItem> _onSelect;
    private bool             _isHovered;
    private RectTransform    _rt;
    private Canvas           _rootCanvas;

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>Called by ItemController after building the card hierarchy.</summary>
    public void Init(Image bg, Image border, Image productImage,
                     TextMeshProUGUI nameText, TextMeshProUGUI descText,
                     Transform priceContainer, Canvas rootCanvas)
    {
        _bg             = bg;
        _border         = border;
        _productImage   = productImage;
        _nameText       = nameText;
        _descText       = descText;
        _priceContainer = priceContainer;
        _rootCanvas     = rootCanvas;
        ApplyVisual(false);
    }

    /// <summary>Set item data and selection callback. Called after Init().</summary>
    public void Setup(MenuItem item, Action<MenuItem> onSelect)
    {
        _item     = item;
        _onSelect = onSelect;
    }

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        _rt = GetComponent<RectTransform>();
        if (_rootCanvas == null)
        {
            Canvas c = GetComponentInParent<Canvas>();
            _rootCanvas = c != null ? c.rootCanvas : null;
        }
    }

    private void OnEnable()
    {
        GestureManager.OnCursorMove    += OnCursorMove;
        GestureManager.OnDwellComplete += OnDwellComplete;
        GestureManager.OnIndexPoint    += OnIndexPoint;
    }

    private void OnDisable()
    {
        GestureManager.OnCursorMove    -= OnCursorMove;
        GestureManager.OnDwellComplete -= OnDwellComplete;
        GestureManager.OnIndexPoint    -= OnIndexPoint;
        _isHovered = false;
        ApplyVisual(false);
    }

    // ── Gesture handlers ──────────────────────────────────────────────────────

    private void OnCursorMove(Vector2 pos)
    {
        bool inside = Contains(pos);
        if (inside == _isHovered) return;
        _isHovered = inside;
        ApplyVisual(_isHovered);

        // Audio hint — trigger TTS on hover enter if AudioZoneManager is present
        if (_isHovered && _item != null)
            Debug.Log("[ItemCard] Hover: " + _item.itemName);  // replace with TTS hook
    }

    private void OnDwellComplete(Vector2 pos)
    {
        if (_isHovered && Contains(pos))
            SelectItem();
    }

    private void OnIndexPoint(Vector2 pos)
    {
        if (Contains(pos))
            SelectItem();
    }

    // ── Selection ─────────────────────────────────────────────────────────────

    private void SelectItem()
    {
        if (_item == null) return;
        AppState.SelectedItem = _item;
        _onSelect?.Invoke(_item);
    }

    // ── Visual helpers ────────────────────────────────────────────────────────

    private void ApplyVisual(bool hover)
    {
        if (_bg     != null) _bg.color     = hover ? BG_HOVER     : BG_NORMAL;
        if (_border != null) _border.color = hover ? BORDER_HOVER : BORDER_NORMAL;
    }

    // ── Hit detection ─────────────────────────────────────────────────────────

    private bool Contains(Vector2 screenPos)
    {
        if (_rt == null) return false;
        Camera cam = (_rootCanvas != null &&
                      _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                     ? _rootCanvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(_rt, screenPos, cam);
    }

    private static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString("#" + h, out Color c); return c;
    }
}
