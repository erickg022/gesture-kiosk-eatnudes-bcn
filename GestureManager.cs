using System;
using UnityEngine;

/// <summary>
/// Singleton. Subscribes to GestureReceiver and emits high-level typed gesture events.
/// Gesture vocabulary: open_palm (cursor), index_point, dwell, two_finger_scroll, thumbs_up.
/// Swipe gestures are permanently removed — back navigation uses dedicated back zones.
/// </summary>
public class GestureManager : MonoBehaviour
{
    // ── Singleton ─────────────────────────────────────────────────────────────
    public static GestureManager Instance { get; private set; }

    // ── Public static events ──────────────────────────────────────────────────
    /// <summary>Fired every frame open_palm cursor moves (screen pixels).</summary>
    public static event Action<Vector2> OnCursorMove;

    /// <summary>Dwell progress 0-1 while cursor is held still.</summary>
    public static event Action<float> OnDwellProgress;

    /// <summary>Fired when dwell timer reaches DwellDuration.</summary>
    public static event Action<Vector2> OnDwellComplete;

    /// <summary>index_point gesture — position in screen pixels.</summary>
    public static event Action<Vector2> OnIndexPoint;

    /// <summary>two_finger_scroll — raw scroll_delta from Python server.</summary>
    public static event Action<float> OnScrollDelta;

    /// <summary>thumbs_up — only fires when AppState.CurrentPanel == Cart.</summary>
    public static event Action OnThumbsUp;

    /// <summary>
    /// Fires when pinch-derived size changes: "S", "M", or "L".
    /// Only fires on change (debounced) to avoid spamming.
    /// </summary>
    public static event Action<string> OnPinchSize;

    // ── Public read-only state ────────────────────────────────────────────────
    /// <summary>
    /// Last screen-pixel position reported by the open_palm cursor.
    /// Updated synchronously before OnCursorMove fires, so every subscriber
    /// and RectangleContainsScreenPoint call reads the same coordinates as the
    /// cursor visual uses.
    /// </summary>
    public static Vector2 CurrentScreenPos  { get; private set; }

    /// <summary>Backward-compat alias — prefer CurrentScreenPos.</summary>
    public static Vector2 CurrentCursorPos  => CurrentScreenPos;

    // ── Constants ─────────────────────────────────────────────────────────────
    public const float DwellDuration = 1.5f;
    public const float DwellRadius   = 80f;

    // ── Private state ─────────────────────────────────────────────────────────
    private Vector2 _dwellAnchor;
    private float   _dwellTimer;
    private bool    _isDwelling;
    private bool    _dwellCompleted;
    private string  _currentGesture  = "none";
    private string  _lastPinchSize   = "";

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable()
    {
        GestureReceiver.OnGestureReceived    += HandleGesture;
        GestureReceiver.OnCursorMoved        += HandleCursorMoved;
        GestureReceiver.OnScrollReceived     += HandleScroll;
        GestureReceiver.OnPinchDistanceReceived += HandlePinchDistance;
    }

    private void OnDisable()
    {
        GestureReceiver.OnGestureReceived    -= HandleGesture;
        GestureReceiver.OnCursorMoved        -= HandleCursorMoved;
        GestureReceiver.OnScrollReceived     -= HandleScroll;
        GestureReceiver.OnPinchDistanceReceived -= HandlePinchDistance;
    }

    private void Update()
    {
        if (_isDwelling && !_dwellCompleted)
        {
            _dwellTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(_dwellTimer / DwellDuration);
            OnDwellProgress?.Invoke(progress);

            if (_dwellTimer >= DwellDuration)
            {
                _dwellCompleted = true;
                _isDwelling     = false;
                OnDwellProgress?.Invoke(1f);
                OnDwellComplete?.Invoke(CurrentScreenPos);
            }
        }
    }

    // ── Gesture handlers ──────────────────────────────────────────────────────

    private void HandleGesture(string gestureName, Vector2 screenPos, float confidence)
    {
        _currentGesture = gestureName;

        switch (gestureName.ToLowerInvariant())
        {
            case "open_palm":
                HandleOpenPalm(screenPos);
                break;

            case "index_point":
                ResetDwell();
                OnIndexPoint?.Invoke(screenPos);
                break;

            case "two_finger_scroll":
                ResetDwell();
                // scroll delta handled via GestureReceiver.OnScrollReceived → HandleScroll
                break;

            case "thumbs_up":
                ResetDwell();
                if (AppState.CurrentPanel == KioskPanel.Cart)
                    OnThumbsUp?.Invoke();
                break;

            case "none":
                ResetDwell();
                OnDwellProgress?.Invoke(0f);
                break;

            // swipe_left / swipe_right intentionally omitted — no swipe navigation
        }
    }

    private void HandleCursorMoved(Vector2 screenPos)
    {
        CurrentScreenPos = screenPos;
        if (string.Equals(_currentGesture, "open_palm", StringComparison.OrdinalIgnoreCase))
            HandleOpenPalm(screenPos);
    }

    private void HandleOpenPalm(Vector2 screenPos)
    {
        CurrentScreenPos = screenPos;
        OnCursorMove?.Invoke(screenPos);

        float dist = Vector2.Distance(screenPos, _dwellAnchor);
        if (!_isDwelling && !_dwellCompleted)
        {
            _dwellAnchor = screenPos;
            _dwellTimer  = 0f;
            _isDwelling  = true;
        }
        else if (dist > DwellRadius)
        {
            _dwellAnchor    = screenPos;
            _dwellTimer     = 0f;
            _isDwelling     = true;
            _dwellCompleted = false;
            OnDwellProgress?.Invoke(0f);
        }
    }

    private void HandleScroll(float delta)
    {
        OnScrollDelta?.Invoke(delta);
    }

    private void HandlePinchDistance(float dist)
    {
        // Map normalized thumb↔index distance to S / M / L
        string size;
        if      (dist < 0.03f) size = "S";
        else if (dist < 0.08f) size = "M";
        else                   size = "L";

        if (size != _lastPinchSize)
        {
            _lastPinchSize = size;
            OnPinchSize?.Invoke(size);
        }
    }

    private void ResetDwell()
    {
        _isDwelling     = false;
        _dwellCompleted = false;
        _dwellTimer     = 0f;
    }
}
