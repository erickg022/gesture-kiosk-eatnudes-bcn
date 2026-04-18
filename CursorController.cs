using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives the on-screen gesture cursor visual.
///
/// Attach to the GestureCursor GameObject (child of CursorCanvas).
/// CursorCanvas must be Screen Space – Overlay.
/// The RectTransform anchor should be bottom-left (0,0) so anchoredPosition
/// maps directly to screen-space pixel coordinates.
/// </summary>
public class CursorController : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Visuals")]
    [SerializeField] private Image dwellRing;   // Radial360 fill, color #B8976A
    [SerializeField] private Image innerDot;    // Circle, 16x16, color #1C1A17

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip   tickSound;     // played at ~1.0 s
    [SerializeField] private AudioClip   tick2Sound;    // higher pitch, played at ~1.3 s
    [SerializeField] private AudioClip   confirmSound;  // played on dwell complete

    // ── Private state ─────────────────────────────────────────────────────────
    private RectTransform _rt;
    private Vector2       _currentPos;   // smoothed position driven toward GestureManager.CurrentScreenPos
    private bool          _visible;

    // Dwell audio flags — reset each dwell cycle
    private bool _tick1Played;
    private bool _tick2Played;

    // Progress thresholds
    private const float Tick1Threshold = 0.667f;  // 1.0 s / 1.5 s
    private const float Tick2Threshold = 0.867f;  // 1.3 s / 1.5 s

    // Lerp smoothing (frame-rate corrected)
    private const float SmoothBase = 0.25f;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        _rt = GetComponent<RectTransform>();
        SetVisible(false);

        // Subscribe here, not in OnEnable/OnDisable.
        // SetVisible() hides by disabling Images (not SetActive), so these
        // subscriptions survive visibility changes without ever unsubscribing.
        GestureManager.OnCursorMove       += OnCursorMove;
        GestureManager.OnDwellProgress    += OnDwellProgress;
        GestureManager.OnDwellComplete    += OnDwellComplete;
        GestureReceiver.OnGestureReceived += OnGestureReceived;
    }

    private void OnDestroy()
    {
        GestureManager.OnCursorMove       -= OnCursorMove;
        GestureManager.OnDwellProgress    -= OnDwellProgress;
        GestureManager.OnDwellComplete    -= OnDwellComplete;
        GestureReceiver.OnGestureReceived -= OnGestureReceived;
    }

    private void Update()
    {
        if (!_visible) return;

        // Always track the authoritative screen position stored by GestureManager.
        // Using transform.position (not anchoredPosition) maps raw screen pixels
        // directly regardless of how the RectTransform anchor is configured, so the
        // cursor dot sits at exactly the same pixel used by RectangleContainsScreenPoint.
        Vector2 target = GestureManager.CurrentScreenPos;

        // Frame-rate corrected lerp for smooth visual motion.
        float factor = 1f - Mathf.Pow(1f - SmoothBase, Time.deltaTime * 60f);
        _currentPos  = Vector2.Lerp(_currentPos, target, factor);

        _rt.position = new Vector3(_currentPos.x, _currentPos.y, 0f);
    }

    // ── Event handlers ────────────────────────────────────────────────────────

    private void OnCursorMove(Vector2 screenPos)
    {
        if (!_visible)
        {
            _currentPos = screenPos;  // snap on first appearance — no lerp lag
            _rt.position = new Vector3(screenPos.x, screenPos.y, 0f);
            SetVisible(true);
        }
    }

    private void OnGestureReceived(string gestureName, Vector2 screenPos, float confidence)
    {
        bool isOpenPalm = string.Equals(gestureName, "open_palm", StringComparison.OrdinalIgnoreCase);
        SetVisible(isOpenPalm);

        if (!isOpenPalm)
            ResetDwellAudio();
    }

    private void OnDwellProgress(float progress)
    {
        if (dwellRing == null) return;

        dwellRing.fillAmount = progress;

        // Pulse scale on the ring (sine curve, max 1.1×)
        float pulse = 1f + 0.1f * Mathf.Sin(progress * Mathf.PI);
        dwellRing.transform.localScale = Vector3.one * pulse;

        // Audio cues — played once per dwell cycle
        if (progress >= Tick1Threshold && !_tick1Played)
        {
            _tick1Played = true;
            PlayClip(tickSound);
        }

        if (progress >= Tick2Threshold && !_tick2Played)
        {
            _tick2Played = true;
            PlayClip(tick2Sound);
        }

        // Reset flags when progress is reset to near-zero
        if (progress < 0.01f)
            ResetDwellAudio();
    }

    private void OnDwellComplete(Vector2 screenPos)
    {
        PlayClip(confirmSound);
        StartCoroutine(FlashComplete());
        ResetDwellAudio();

        if (dwellRing != null)
            dwellRing.fillAmount = 0f;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SetVisible(bool visible)
    {
        _visible = visible;
        // Toggle child images only — never SetActive(false) on this GO because
        // that would fire OnDisable and unsubscribe all events permanently.
        if (dwellRing != null) dwellRing.enabled = visible;
        if (innerDot  != null) innerDot.enabled  = visible;
    }

    private void ResetDwellAudio()
    {
        _tick1Played = false;
        _tick2Played = false;
    }

    private void PlayClip(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }

    /// <summary>
    /// 0.1 s white flash on innerDot and dwellRing, then restore original colours.
    /// </summary>
    private IEnumerator FlashComplete()
    {
        Color ringOriginal = dwellRing  != null ? dwellRing.color  : Color.white;
        Color dotOriginal  = innerDot   != null ? innerDot.color   : Color.white;

        if (dwellRing != null) dwellRing.color = Color.white;
        if (innerDot  != null) innerDot.color  = Color.white;

        yield return new WaitForSeconds(0.1f);

        if (dwellRing != null) dwellRing.color = ringOriginal;
        if (innerDot  != null) innerDot.color  = dotOriginal;

        // Reset ring scale after flash
        if (dwellRing != null)
            dwellRing.transform.localScale = Vector3.one;
    }
}
