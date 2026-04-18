using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Reusable "← BACK" navigation zone. Attach to any panel's back zone GO.
/// Responds to open_palm hover + 1.5 s dwell OR index_point → UIFlowController.GoBack().
/// Canvas-camera-aware hit detection works for both Overlay and Camera canvas modes.
/// </summary>
public class BackZoneController : MonoBehaviour
{
    // ── Visual refs (injected via Init) ───────────────────────────────────────
    private Image           _bg;
    private Image           _border;
    private TextMeshProUGUI _label;

    // ── Design colours ────────────────────────────────────────────────────────
    private static readonly Color BG_NORMAL     = Hex("E4DDD2");
    private static readonly Color BG_HOVER      = Hex("1C1A17");
    private static readonly Color BORDER_NORMAL = Hex("C8BFB0");
    private static readonly Color BORDER_HOVER  = Hex("1C1A17");
    private static readonly Color TEXT_NORMAL   = Hex("8A7E6F");
    private static readonly Color TEXT_HOVER    = Hex("EDE8DF");

    // ── Private state ─────────────────────────────────────────────────────────
    private RectTransform _rt;
    private Canvas        _rootCanvas;
    private bool          _isHovered;

    // ── Public Init ───────────────────────────────────────────────────────────

    /// <summary>Called by panel controllers after building the back zone GO.</summary>
    public void Init(Image bg, Image border, TextMeshProUGUI label)
    {
        _bg     = bg;
        _border = border;
        _label  = label;
        SetHover(false);
    }

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        _rt = GetComponent<RectTransform>();
        Canvas c = GetComponentInParent<Canvas>();
        _rootCanvas = c != null ? c.rootCanvas : null;
    }

    private void OnEnable()
    {
        GestureManager.OnCursorMove    += OnCursorMove;
        GestureManager.OnDwellComplete += OnDwellComplete;
        GestureManager.OnIndexPoint    += OnIndexPoint;
        _isHovered = false;
        SetHover(false);
    }

    private void OnDisable()
    {
        GestureManager.OnCursorMove    -= OnCursorMove;
        GestureManager.OnDwellComplete -= OnDwellComplete;
        GestureManager.OnIndexPoint    -= OnIndexPoint;
        _isHovered = false;
        SetHover(false);
    }

    // ── Gesture handlers ──────────────────────────────────────────────────────

    private void OnCursorMove(Vector2 pos)
    {
        bool inside = Contains(pos);
        if (inside == _isHovered) return;
        _isHovered = inside;
        SetHover(_isHovered);
    }

    private void OnDwellComplete(Vector2 pos)
    {
        if (_isHovered && Contains(pos)) TriggerBack();
    }

    private void OnIndexPoint(Vector2 pos)
    {
        if (Contains(pos)) TriggerBack();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void TriggerBack()
    {
        if (UIFlowController.Instance != null)
            UIFlowController.Instance.GoBack();
    }

    private bool Contains(Vector2 screenPos)
    {
        if (_rt == null) return false;
        Camera cam = (_rootCanvas != null &&
                      _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                     ? _rootCanvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(_rt, screenPos, cam);
    }

    private void SetHover(bool hover)
    {
        if (_bg     != null) _bg.color     = hover ? BG_HOVER     : BG_NORMAL;
        if (_border != null) _border.color = hover ? BORDER_HOVER : BORDER_NORMAL;
        if (_label  != null) _label.color  = hover ? TEXT_HOVER   : TEXT_NORMAL;
    }

    private static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString("#" + h, out Color c);
        return c;
    }
}
