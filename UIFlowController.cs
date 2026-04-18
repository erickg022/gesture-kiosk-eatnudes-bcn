using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Singleton flow controller for the NUDES BCN kiosk.
/// Maintains a navigation stack so GoBack() always returns to the correct previous panel.
///
/// Transition order (fully synchronous before any coroutine):
///   1. SetActive(false)  on EVERY panel
///   2. SetActive(true)   on the incoming panel  (alpha = 0)
///   3. FadeIn coroutine  ramps alpha 0 → 1
///
/// This guarantees that in no rendered frame can two panels be active at the
/// same time, eliminating all ghost-text / panel-bleed artefacts.
/// </summary>
public class UIFlowController : MonoBehaviour
{
    // ── Singleton ─────────────────────────────────────────────────────────────
    public static UIFlowController Instance { get; private set; }

    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Panels")]
    [SerializeField] private CanvasGroup welcomePanel;
    [SerializeField] private CanvasGroup categoryPanel;
    [SerializeField] private CanvasGroup itemPanel;
    [SerializeField] private CanvasGroup sizePanel;
    [SerializeField] private CanvasGroup cartPanel;
    [SerializeField] private CanvasGroup receiptPanel;

    // ── Navigation cooldown ───────────────────────────────────────────────────
    private float       _lastNavTime = -10f;
    private const float NAV_COOLDOWN = 0.5f;

    private bool NavAllowed()
    {
        if (Time.time - _lastNavTime < NAV_COOLDOWN)
        {
            Debug.Log("[UIFlowController] Navigation blocked by cooldown.");
            return false;
        }
        return true;
    }

    // ── Navigation stack ──────────────────────────────────────────────────────
    private readonly Stack<KioskPanel> _navStack = new Stack<KioskPanel>();

    // ── Private state ─────────────────────────────────────────────────────────
    private CanvasGroup _currentPanel;
    private Coroutine   _fadeCoroutine;

    // Cached array — allocated once, reused on every transition.
    private CanvasGroup[] _allPanels;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        AutoFindPanels();
        _allPanels = new CanvasGroup[]
        {
            welcomePanel, categoryPanel, itemPanel,
            sizePanel, cartPanel, receiptPanel
        };
        SetAllInactive();
        ShowWelcome();
    }

    // ── Panel discovery ───────────────────────────────────────────────────────

    private void AutoFindPanels()
    {
        if (welcomePanel  == null) welcomePanel  = FindCG("WelcomePanel");
        if (categoryPanel == null) categoryPanel = FindCG("CategoryPanel");
        if (itemPanel     == null) itemPanel     = FindCG("ItemPanel");
        if (sizePanel     == null) sizePanel     = FindCG("SizePanel");
        if (cartPanel     == null) cartPanel     = FindCG("CartPanel");
        if (receiptPanel  == null) receiptPanel  = FindCG("ReceiptPanel");

        Debug.Log("[UIFlowController] Panels — " +
                  $"welcome={welcomePanel != null} category={categoryPanel != null} " +
                  $"item={itemPanel != null} size={sizePanel != null} " +
                  $"cart={cartPanel != null} receipt={receiptPanel != null}");
    }

    private static CanvasGroup FindCG(string goName)
    {
        var go = GameObject.Find(goName);
        if (go == null) { Debug.LogWarning($"[UIFlowController] Could not find '{goName}'"); return null; }
        var cg = go.GetComponent<CanvasGroup>();
        if (cg == null) Debug.LogWarning($"[UIFlowController] '{goName}' has no CanvasGroup");
        return cg;
    }

    // ── Public navigation API ─────────────────────────────────────────────────

    public void ShowWelcome()
    {
        if (!NavAllowed()) return;
        _navStack.Clear();
        AppState.CurrentPanel = KioskPanel.Welcome;
        TransitionTo(welcomePanel);
    }

    public void ShowCategory()
    {
        if (!NavAllowed()) return;
        _navStack.Push(AppState.CurrentPanel);
        AppState.CurrentPanel = KioskPanel.Category;
        TransitionTo(categoryPanel);
    }

    public void ShowItem(MenuCategory cat)
    {
        if (!NavAllowed()) return;
        AppState.SelectedCategory = cat;
        _navStack.Push(AppState.CurrentPanel);
        AppState.CurrentPanel = KioskPanel.Item;
        TransitionTo(itemPanel);
    }

    public void ShowSize(MenuItem item)
    {
        if (!NavAllowed()) return;
        AppState.SelectedItem = item;

        if (item.HasMultipleSizes)
        {
            _navStack.Push(AppState.CurrentPanel);
            AppState.CurrentPanel = KioskPanel.Size;
            TransitionTo(sizePanel);
        }
        else
        {
            AppState.SelectedSize = item.GetSizeLabel(0);
            AddCurrentItemToCart();
            _navStack.Push(AppState.CurrentPanel);
            AppState.CurrentPanel = KioskPanel.Cart;
            TransitionTo(cartPanel);
        }
    }

    public void ShowCart()
    {
        if (!NavAllowed()) return;
        _navStack.Push(AppState.CurrentPanel);
        AppState.CurrentPanel = KioskPanel.Cart;
        TransitionTo(cartPanel);
    }

    public void ShowReceipt()
    {
        if (!NavAllowed()) return;
        _navStack.Push(AppState.CurrentPanel);
        AppState.CurrentPanel = KioskPanel.Receipt;
        TransitionTo(receiptPanel);
    }

    /// <summary>
    /// Pops the navigation stack and transitions to the previous panel.
    /// </summary>
    public void GoBack()
    {
        if (!NavAllowed()) return;
        if (_navStack.Count == 0) return;

        KioskPanel target = _navStack.Pop();
        if (target == KioskPanel.Welcome) AppState.Reset();
        AppState.CurrentPanel = target;
        TransitionTo(PanelToCG(target));
    }

    // ── Transition internals ──────────────────────────────────────────────────

    private CanvasGroup PanelToCG(KioskPanel panel)
    {
        switch (panel)
        {
            case KioskPanel.Welcome:  return welcomePanel;
            case KioskPanel.Category: return categoryPanel;
            case KioskPanel.Item:     return itemPanel;
            case KioskPanel.Size:     return sizePanel;
            case KioskPanel.Cart:     return cartPanel;
            case KioskPanel.Receipt:  return receiptPanel;
            default:                  return welcomePanel;
        }
    }

    /// <summary>
    /// Transition sequence (all synchronous, zero coroutine involvement):
    ///   1. Stop any running fade coroutine.
    ///   2. SetActive(false) on EVERY panel — no panel is active.
    ///   3. SetActive(true)  on <paramref name="target"/> at alpha 0.
    ///   4. Start FadeIn coroutine — only animates alpha, nothing else.
    ///
    /// Because steps 1-3 happen in the same call stack (before the next
    /// rendered frame), it is physically impossible for two panels to be
    /// visible at the same time.
    /// </summary>
    private void TransitionTo(CanvasGroup target)
    {
        if (target == null) return;
        _lastNavTime = Time.time;

        // ── Step 1: kill any running fade ─────────────────────────────────────
        if (_fadeCoroutine != null)
        {
            StopCoroutine(_fadeCoroutine);
            _fadeCoroutine = null;
        }

        // ── Step 2: hide ALL panels synchronously ─────────────────────────────
        if (_allPanels != null)
        {
            foreach (CanvasGroup cg in _allPanels)
            {
                if (cg == null) continue;
                cg.alpha          = 0f;
                cg.interactable   = false;
                cg.blocksRaycasts = false;
                cg.gameObject.SetActive(false);  // triggers OnDisable immediately
            }
        }

        // ── Step 3: activate the incoming panel at alpha 0 ────────────────────
        target.alpha          = 0f;
        target.interactable   = false;
        target.blocksRaycasts = false;
        target.gameObject.SetActive(true);       // triggers OnEnable immediately

        _currentPanel = target;

        // ── Step 4: animate alpha 0 → 1 ──────────────────────────────────────
        _fadeCoroutine = StartCoroutine(FadeIn(target));
    }

    /// <summary>Pure alpha tween. SetActive is already handled by TransitionTo.</summary>
    private IEnumerator FadeIn(CanvasGroup to, float duration = 0.25f)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed  += Time.deltaTime;
            to.alpha  = Mathf.Lerp(0f, 1f, elapsed / duration);
            yield return null;
        }

        to.alpha          = 1f;
        to.interactable   = true;
        to.blocksRaycasts = true;
        _fadeCoroutine    = null;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SetAllInactive()
    {
        if (_allPanels == null) return;
        foreach (CanvasGroup cg in _allPanels)
        {
            if (cg == null) continue;
            cg.alpha          = 0f;
            cg.interactable   = false;
            cg.blocksRaycasts = false;
            cg.gameObject.SetActive(false);
        }
        _currentPanel = null;
    }

    private void AddCurrentItemToCart()
    {
        if (AppState.SelectedItem == null) return;
        string size = string.IsNullOrEmpty(AppState.SelectedSize)
                      ? AppState.SelectedItem.GetSizeLabel(0)
                      : AppState.SelectedSize;
        float unitPrice = AppState.SelectedItem.GetPrice(0);
        if (!string.IsNullOrEmpty(AppState.SelectedSize) && AppState.SelectedItem.sizeLabels != null)
        {
            for (int i = 0; i < AppState.SelectedItem.sizeLabels.Length; i++)
            {
                if (AppState.SelectedItem.sizeLabels[i] == AppState.SelectedSize)
                { unitPrice = AppState.SelectedItem.GetPrice(i); break; }
            }
        }
        AppState.CartItems.Add(new CartItem(AppState.SelectedItem, size, unitPrice, AppState.SelectedQuantity));
        AppState.SelectedQuantity = 1;
    }
}
