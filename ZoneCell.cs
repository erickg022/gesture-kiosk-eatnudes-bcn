using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// A single category tile in the category grid.
///
/// COORDINATE NOTES
/// ─────────────────
/// screenPos received from GestureManager.OnCursorMove is already in Unity screen
/// pixels (origin bottom-left) — GestureReceiver.NormToScreen applies the Y
/// inversion:  screenY = (1 − normY) × Screen.height
///
/// RectTransformUtility.RectangleContainsScreenPoint requires:
///   • Screen Space Overlay canvas  → camera = null
///   • Screen Space Camera canvas   → camera = canvas.worldCamera
/// We resolve this at runtime from the root Canvas so the hit-test is always in
/// the same coordinate space as the cursor visual.
///
/// SELECTION
/// ──────────
/// Selection uses a LOCAL 3.5 s dwell timer — independent of GestureManager's
/// global dwell. OnDwellComplete and OnIndexPoint are intentionally NOT subscribed,
/// preventing the panel-entry gesture from triggering an immediate selection.
/// </summary>
public class ZoneCell : MonoBehaviour
{
    // ── Dwell constants ───────────────────────────────────────────────────────
    private const float CELL_DWELL_TIME    = 3.5f;   // seconds to confirm selection
    private const float DRIFT_RESET_RADIUS = 100f;   // px — drift resets timer

    // ── Visual refs (injected via Init) ───────────────────────────────────────
    private Image           _background;
    private Image           _borderImage;
    private Image           _categoryImage;
    private TextMeshProUGUI _nameText;
    private Image           _progressOverlay;

    // ── Design colours ────────────────────────────────────────────────────────
    private static readonly Color NORMAL_BG        = Hex("E4DDD2");
    private static readonly Color HOVER_BG         = Hex("1C1A17");
    private static readonly Color NORMAL_BORDER    = Hex("C8BFB0");
    private static readonly Color HOVER_BORDER     = Hex("1C1A17");
    private static readonly Color NORMAL_TEXT      = Hex("1C1A17");
    private static readonly Color HOVER_TEXT       = Hex("EDE8DF");
    private static readonly Color ICON_TINT_NORM   = Color.white;
    private static readonly Color ICON_TINT_HOVER  = Hex("EDE8DF");
    private static readonly Color ICON_PLACEHOLDER = Hex("D5CEBE");

    // ── Private state ─────────────────────────────────────────────────────────
    private MenuCategory         _category;
    private Action<MenuCategory> _onSelect;
    private bool                 _isHovered;
    private bool                 _hasSprite;
    private RectTransform        _rectTransform;
    private Canvas               _rootCanvas;     // resolved once in Awake

    // Local dwell tracking
    private float   _dwellTimer  = 0f;
    private Vector2 _dwellAnchor = Vector2.zero;

    // ── Public API ────────────────────────────────────────────────────────────

    public void Init(Image bg, Image border, Image categoryImage,
                     TextMeshProUGUI name, Image progressOverlay)
    {
        _background      = bg;
        _borderImage     = border;
        _categoryImage   = categoryImage;
        _nameText        = name;
        _progressOverlay = progressOverlay;
        _hasSprite       = categoryImage != null && categoryImage.sprite != null;
        SetProgress(0f);
    }

    public void Setup(MenuCategory cat, int index, Action<MenuCategory> onSelect)
    {
        _category = cat;
        _onSelect = onSelect;
        if (_nameText != null)
            _nameText.text = cat.categoryName != null ? cat.categoryName.ToUpper() : "";
        SetHoverState(false);
    }

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();

        // Walk up to root canvas so we know which camera to use for hit-tests.
        Canvas c = GetComponentInParent<Canvas>();
        _rootCanvas = c != null ? c.rootCanvas : null;

        if (_rootCanvas == null)
            Debug.LogWarning("[ZoneCell] Could not find root Canvas — hit-tests may be wrong.");
    }

    private void OnEnable()
    {
        GestureManager.OnCursorMove += CheckHover;
    }

    private void OnDisable()
    {
        GestureManager.OnCursorMove -= CheckHover;
        _isHovered = false;
        ResetDwell();
        SetHoverState(false);
    }

    // ── Local dwell timer ─────────────────────────────────────────────────────

    private void Update()
    {
        if (AppState.CurrentPanel != KioskPanel.Category) return;
        if (!_isHovered)
        {
            if (_dwellTimer > 0f) ResetDwell();
            return;
        }

        _dwellTimer += Time.deltaTime;
        SetProgress(Mathf.Clamp01(_dwellTimer / CELL_DWELL_TIME));

        if (_dwellTimer >= CELL_DWELL_TIME)
        {
            ResetDwell();
            _onSelect?.Invoke(_category);
        }
    }

    // ── Hover / drift detection ───────────────────────────────────────────────

    private void CheckHover(Vector2 _)
    {
        if (AppState.CurrentPanel != KioskPanel.Category) return;
        if (_rectTransform == null) return;

        // Always use GestureManager.CurrentScreenPos — the single source of truth
        // that both the cursor visual (CursorController) and this hit-test read.
        // This guarantees the hover zone and the visible dot use identical coordinates.
        Vector2 pos = GestureManager.CurrentScreenPos;

        bool inside = Contains(pos);

        if (inside && !_isHovered)
        {
            _isHovered   = true;
            _dwellAnchor = pos;
            _dwellTimer  = 0f;
            SetHoverState(true);
        }
        else if (!inside && _isHovered)
        {
            _isHovered = false;
            ResetDwell();
            SetHoverState(false);
        }
        else if (inside && _isHovered)
        {
            // Still inside — reset timer if hand drifted too far from entry point
            if (Vector2.Distance(pos, _dwellAnchor) > DRIFT_RESET_RADIUS)
            {
                _dwellAnchor = pos;
                _dwellTimer  = 0f;
                SetProgress(0f);
            }
        }
    }

    // ── Visual helpers ────────────────────────────────────────────────────────

    private void ResetDwell()
    {
        _dwellTimer = 0f;
        SetProgress(0f);
    }

    private void SetProgress(float t)
    {
        if (_progressOverlay != null)
            _progressOverlay.fillAmount = t;
    }

    private void SetHoverState(bool hover)
    {
        if (_background  != null) _background.color = hover ? HOVER_BG     : NORMAL_BG;
        if (_borderImage != null) _borderImage.color = hover ? HOVER_BORDER : NORMAL_BORDER;
        if (_nameText    != null) _nameText.color     = hover ? HOVER_TEXT   : NORMAL_TEXT;

        if (_categoryImage != null)
        {
            _categoryImage.color = _hasSprite
                ? (hover ? ICON_TINT_HOVER : ICON_TINT_NORM)
                : (hover ? Hex("A09585")   : ICON_PLACEHOLDER);
        }

        if (!hover) SetProgress(0f);
        transform.localScale = hover ? Vector3.one * 1.02f : Vector3.one;
    }

    // ── Coordinate helpers ────────────────────────────────────────────────────

    /// <summary>
    /// Returns the camera to pass to RectTransformUtility based on how the
    /// root canvas is rendered:
    ///   ScreenSpaceOverlay → null  (coords are raw screen pixels)
    ///   ScreenSpaceCamera  → canvas.worldCamera
    ///   WorldSpace         → canvas.worldCamera
    /// </summary>
    private Camera CanvasCamera()
    {
        if (_rootCanvas == null)
            return null;

        if (_rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        // Camera mode or World Space — must supply the canvas's render camera.
        Camera cam = _rootCanvas.worldCamera;
        if (cam == null)
        {
            Debug.LogWarning("[ZoneCell] Canvas is not Overlay but worldCamera is null — " +
                             "assign a camera to the Canvas component.");
        }
        return cam;
    }

    /// <summary>Hit-test screenPos against this cell's RectTransform.</summary>
    private bool Contains(Vector2 screenPos)
    {
        return RectTransformUtility.RectangleContainsScreenPoint(
            _rectTransform, screenPos, CanvasCamera());
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }
}
