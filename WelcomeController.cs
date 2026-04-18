using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives the cinematic intro sequence and idle-advance logic on the WelcomePanel.
/// Attach to the WelcomePanel GameObject.
/// </summary>
public class WelcomeController : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Animated Elements")]
    [SerializeField] private Image         logoImage;
    [SerializeField] private CanvasGroup   headlineGroup;
    [SerializeField] private CanvasGroup   sublineGroup;
    [SerializeField] private CanvasGroup   gestureHintsGroup;

    [Header("Logo Positions")]
    [SerializeField] private Vector2 logoCenterAnchoredPos   = Vector2.zero;
    [SerializeField] private Vector2 logoTopLeftAnchoredPos  = new Vector2(-350f, 750f);

    [Header("Auto-Advance")]
    [SerializeField] private float autoAdvanceDelay = 8f;

    // ── Private state ─────────────────────────────────────────────────────────
    private bool      _introDone      = false;
    private float     _idleTimer      = 0f;
    private bool      _listeningForInput = false;

    private RectTransform _logoRect;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        if (logoImage != null)
            _logoRect = logoImage.GetComponent<RectTransform>();
    }

    private void OnEnable()
    {
        if (_introDone)
        {
            // Skip straight to the listening state when the panel is shown again
            SetIntroEndState();
            StartListening();
        }
        else
        {
            StartCoroutine(PlayIntro());
        }
    }

    private void OnDisable()
    {
        StopListening();
        StopAllCoroutines();
    }

    private void Update()
    {
        if (!_listeningForInput) return;

        _idleTimer += Time.deltaTime;
        if (_idleTimer >= autoAdvanceDelay)
        {
            Advance();
        }
    }

    // ── Intro coroutine ───────────────────────────────────────────────────────

    private IEnumerator PlayIntro()
    {
        // Reset initial state
        if (logoImage  != null) { logoImage.color = new Color(logoImage.color.r, logoImage.color.g, logoImage.color.b, 0f); }
        if (_logoRect  != null) { _logoRect.anchoredPosition = logoCenterAnchoredPos; _logoRect.localScale = Vector3.one * 1.2f; }
        if (headlineGroup     != null) headlineGroup.alpha     = 0f;
        if (sublineGroup      != null) sublineGroup.alpha      = 0f;
        if (gestureHintsGroup != null) gestureHintsGroup.alpha = 0f;

        // ── Phase 1: 0 – 1.5 s  logo fade-in + scale 1.2 → 1.0 ──────────────
        float phase1Duration = 1.5f;
        float elapsed        = 0f;
        while (elapsed < phase1Duration)
        {
            elapsed += Time.deltaTime;
            float t  = Mathf.Clamp01(elapsed / phase1Duration);
            float st = Mathf.SmoothStep(0f, 1f, t);   // ease-out

            if (logoImage != null)
            {
                Color c  = logoImage.color;
                c.a      = st;
                logoImage.color = c;
            }
            if (_logoRect != null)
                _logoRect.localScale = Vector3.one * Mathf.Lerp(1.2f, 1.0f, st);

            yield return null;
        }

        // Snap
        if (logoImage != null) { Color c = logoImage.color; c.a = 1f; logoImage.color = c; }
        if (_logoRect != null) _logoRect.localScale = Vector3.one;

        // ── Phase 2: 1.5 – 2.5 s  hold ──────────────────────────────────────
        yield return new WaitForSeconds(1.0f);

        // ── Phase 3: 2.5 – 3.5 s  logo moves to top-left + scale 1.0 → 0.6 ─
        float phase3Duration = 1.0f;
        elapsed = 0f;
        Vector2 startPos   = _logoRect != null ? _logoRect.anchoredPosition : logoCenterAnchoredPos;
        Vector3 startScale = _logoRect != null ? _logoRect.localScale : Vector3.one;

        while (elapsed < phase3Duration)
        {
            elapsed += Time.deltaTime;
            float t  = Mathf.Clamp01(elapsed / phase3Duration);
            float st = Mathf.SmoothStep(0f, 1f, t);   // ease-in-out

            if (_logoRect != null)
            {
                _logoRect.anchoredPosition = Vector2.Lerp(startPos, logoTopLeftAnchoredPos, st);
                _logoRect.localScale       = Vector3.Lerp(startScale, Vector3.one * 0.6f, st);
            }
            yield return null;
        }

        if (_logoRect != null)
        {
            _logoRect.anchoredPosition = logoTopLeftAnchoredPos;
            _logoRect.localScale       = Vector3.one * 0.6f;
        }

        // ── Phase 4: 3.5 – 4.5 s  headline fade-in ───────────────────────────
        yield return StartCoroutine(FadeGroup(headlineGroup, 0f, 1f, 1.0f));

        // ── Phase 5: 4.5 – 5.0 s  subline fade-in ────────────────────────────
        yield return StartCoroutine(FadeGroup(sublineGroup, 0f, 1f, 0.5f));

        // ── Phase 6: 5.0 – 5.5 s  gesture hints fade-in ──────────────────────
        yield return StartCoroutine(FadeGroup(gestureHintsGroup, 0f, 1f, 0.5f));

        // ── Listening state ───────────────────────────────────────────────────
        _introDone = true;
        StartListening();
    }

    // ── Listening helpers ─────────────────────────────────────────────────────

    private void OnDestroy()
    {
        GestureManager.OnIndexPoint -= OnIndexPoint;
    }

    private void StartListening()
    {
        _idleTimer         = 0f;
        _listeningForInput = true;

        GestureManager.OnIndexPoint += OnIndexPoint;
    }

    private void StopListening()
    {
        _listeningForInput = false;

        GestureManager.OnIndexPoint -= OnIndexPoint;
    }

    private void OnIndexPoint(Vector2 pos)
    {
        if (AppState.CurrentPanel != KioskPanel.Welcome) return;
        Advance();
    }

    private void Advance()
    {
        if (!_listeningForInput) return;
        StopListening();

        if (UIFlowController.Instance != null)
            UIFlowController.Instance.ShowCategory();
    }

    // ── State helpers ─────────────────────────────────────────────────────────

    /// <summary>
    /// Snaps all elements to the end-of-intro state without animation
    /// (used when the panel re-enables after _introDone is true).
    /// </summary>
    private void SetIntroEndState()
    {
        if (logoImage != null)
        {
            Color c = logoImage.color;
            c.a = 1f;
            logoImage.color = c;
        }
        if (_logoRect != null)
        {
            _logoRect.anchoredPosition = logoTopLeftAnchoredPos;
            _logoRect.localScale       = Vector3.one * 0.6f;
        }
        if (headlineGroup     != null) headlineGroup.alpha     = 1f;
        if (sublineGroup      != null) sublineGroup.alpha      = 1f;
        if (gestureHintsGroup != null) gestureHintsGroup.alpha = 1f;
    }

    // ── Utility coroutine ─────────────────────────────────────────────────────

    private IEnumerator FadeGroup(CanvasGroup cg, float from, float to, float duration)
    {
        if (cg == null) { yield break; }

        float elapsed = 0f;
        cg.alpha = from;
        while (elapsed < duration)
        {
            elapsed  += Time.deltaTime;
            cg.alpha  = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        cg.alpha = to;
    }
}
