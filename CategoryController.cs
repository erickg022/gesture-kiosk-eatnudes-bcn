using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Populates and manages the category selection grid on CategoryPanel.
/// Builds all cell UI in code — no prefab required.
/// Attach to the CategoryPanel GameObject.
/// </summary>
public class CategoryController : MonoBehaviour
{
    // ── Inspector ─────────────────────────────────────────────────────────────
    [Header("Data")]
    [SerializeField] private MenuCategory[] categories;

    [Header("Header")]
    [SerializeField] private TextMeshProUGUI titleText;

    // ── Private state ─────────────────────────────────────────────────────────
    private Transform _zoneGrid;

    // Design tokens
    private static readonly Color NORMAL_BG        = Hex("E4DDD2");
    private static readonly Color NORMAL_BORDER    = Hex("C8BFB0");
    private static readonly Color NORMAL_TEXT      = Hex("1C1A17");
    private static readonly Color ICON_PLACEHOLDER = Hex("D5CEBE");

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void OnEnable()  => BuildGrid();
    private void OnDisable() => ClearGrid();

    // ── Grid building ─────────────────────────────────────────────────────────

    private void BuildGrid()
    {
        ClearGrid();

        if (titleText != null)
            titleText.text = "WHAT WOULD YOU LIKE?";

        if (categories == null || categories.Length == 0)
            TryAutoLoadCategories();

        Debug.Log("BuildGrid called, categories count: " +
                  (categories != null ? categories.Length : 0));

        if (categories == null || categories.Length == 0)
        {
            Debug.LogWarning("[CategoryController] No categories found. Run NUDES > Create Menu Data.");
            return;
        }

        // ── Build a fresh ZoneGrid ────────────────────────────────────────────
        GameObject gridGO = new GameObject("ZoneGrid", typeof(RectTransform));
        gridGO.transform.SetParent(transform, false);
        ConfigureGridLayout(gridGO);
        _zoneGrid = gridGO.transform;

        // ── Spawn cells ───────────────────────────────────────────────────────
        int count = 0;
        for (int i = 0; i < categories.Length; i++)
        {
            if (categories[i] == null) continue;
            CreateCell(categories[i], i);
            Debug.Log("Created cell: " + categories[i].categoryName);
            count++;
        }

        Canvas.ForceUpdateCanvases();
        Debug.Log("Grid built with " + count + " cells");

        // ── Back zone ─────────────────────────────────────────────────────────
        BuildBackZone();
    }

    // ── Grid layout ───────────────────────────────────────────────────────────

    private static void ConfigureGridLayout(GameObject gridGO)
    {
        RectTransform rt = gridGO.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        GridLayoutGroup glg = gridGO.AddComponent<GridLayoutGroup>();
        glg.constraint      = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        glg.startCorner     = GridLayoutGroup.Corner.UpperLeft;
        glg.startAxis       = GridLayoutGroup.Axis.Horizontal;
        glg.cellSize        = new Vector2(500f, 530f);
        glg.spacing         = new Vector2(16f,  16f);
        glg.padding         = new RectOffset(20, 20, 120, 80);
        glg.childAlignment  = TextAnchor.MiddleCenter;
    }

    // ── Cell building ─────────────────────────────────────────────────────────

    private void CreateCell(MenuCategory cat, int index)
    {
        GameObject root = new GameObject("ZoneCell_" + cat.categoryName, typeof(RectTransform));
        root.transform.SetParent(_zoneGrid, false);
        ZoneCell cell = root.AddComponent<ZoneCell>();

        Image border = CreateChild<Image>(root, "Border");
        border.color = NORMAL_BORDER;
        StretchFull(border.rectTransform);

        Image bg = CreateChild<Image>(root, "Background");
        bg.color = NORMAL_BG;
        StretchInset(bg.rectTransform, 2f);

        // Category image
        GameObject imgGO = new GameObject("CategoryImage", typeof(RectTransform));
        imgGO.transform.SetParent(root.transform, false);
        Image catImg = imgGO.AddComponent<Image>();
        catImg.color = ICON_PLACEHOLDER;
        if (cat.icon != null) { catImg.sprite = cat.icon; catImg.color = Color.white; catImg.preserveAspect = true; }
        RectTransform imgRT = imgGO.GetComponent<RectTransform>();
        imgRT.anchorMin = new Vector2(0.5f, 1f); imgRT.anchorMax = new Vector2(0.5f, 1f);
        imgRT.pivot     = new Vector2(0.5f, 1f);
        imgRT.sizeDelta = new Vector2(120f, 120f);
        imgRT.anchoredPosition = new Vector2(0f, -60f);

        TextMeshProUGUI nameTmp = CreateChild<TextMeshProUGUI>(root, "NameText");
        nameTmp.fontSize  = 20f; nameTmp.fontStyle = FontStyles.Bold;
        nameTmp.color     = NORMAL_TEXT; nameTmp.alignment = TextAlignmentOptions.Center;
        nameTmp.text      = cat.categoryName != null ? cat.categoryName.ToUpper() : "";
        RectTransform nameRT = nameTmp.GetComponent<RectTransform>();
        nameRT.anchorMin = new Vector2(0.05f, 0.08f); nameRT.anchorMax = new Vector2(0.95f, 0.32f);
        nameRT.offsetMin = Vector2.zero; nameRT.offsetMax = Vector2.zero;

        Image progressImg = CreateChild<Image>(root, "DwellProgress");
        progressImg.type         = Image.Type.Filled;
        progressImg.fillMethod   = Image.FillMethod.Radial360;
        progressImg.fillOrigin   = (int)Image.Origin360.Bottom;
        progressImg.fillAmount   = 0f;
        progressImg.color        = new Color(0.722f, 0.592f, 0.416f, 0.75f);
        progressImg.raycastTarget = false;
        StretchFull(progressImg.rectTransform);

        cell.Init(bg, border, catImg, nameTmp, progressImg);
        cell.Setup(cat, index, OnCategorySelected);
    }

    // ── Back zone ─────────────────────────────────────────────────────────────

    private void BuildBackZone()
    {
        // Remove stale back zone from previous build
        Transform existing = transform.Find("BackZone");
        if (existing != null) { existing.SetParent(null); Destroy(existing.gameObject); }

        GameObject zoneGO = new GameObject("BackZone", typeof(RectTransform));
        zoneGO.transform.SetParent(transform, false);

        // Top-left corner, 200×80 px
        RectTransform rt = zoneGO.GetComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0f, 1f);
        rt.anchorMax        = new Vector2(0f, 1f);
        rt.pivot            = new Vector2(0f, 1f);
        rt.sizeDelta        = new Vector2(200f, 80f);
        rt.anchoredPosition = new Vector2(16f, -16f);

        // Border
        Image border = CreateChild<Image>(zoneGO, "Border");
        border.color = Hex("C8BFB0");
        StretchFull(border.rectTransform);

        // Background
        Image bg = CreateChild<Image>(zoneGO, "Background");
        bg.color = Hex("E4DDD2");
        StretchInset(bg.rectTransform, 2f);

        // Label
        TextMeshProUGUI label = CreateChild<TextMeshProUGUI>(zoneGO, "Label");
        label.text      = "← BACK";
        label.fontSize  = 14f;
        label.color     = Hex("8A7E6F");
        label.alignment = TextAlignmentOptions.Center;
        StretchFull(label.GetComponent<RectTransform>());

        BackZoneController bzc = zoneGO.AddComponent<BackZoneController>();
        bzc.Init(bg, border, label);
    }

    // ── Cleanup ───────────────────────────────────────────────────────────────

    private void ClearGrid()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name == "ZoneGrid" || child.name == "BackZone")
            { child.SetParent(null); Destroy(child.gameObject); }
        }
        _zoneGrid = null;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static T CreateChild<T>(GameObject parent, string name) where T : Component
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

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c;
    }

    // ── Auto-load ─────────────────────────────────────────────────────────────

    private void TryAutoLoadCategories()
    {
#if UNITY_EDITOR
        string[] guids = AssetDatabase.FindAssets("t:MenuCategory", new[] { "Assets/MenuData/Categories" });
        var list = new List<MenuCategory>();
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MenuCategory cat = AssetDatabase.LoadAssetAtPath<MenuCategory>(path);
            if (cat != null) list.Add(cat);
        }
        if (list.Count > 0)
        {
            categories = list.ToArray();
            Debug.Log("[CategoryController] Auto-loaded " + categories.Length + " categories.");
        }
#else
        MenuCategory[] loaded = Resources.LoadAll<MenuCategory>("MenuData/Categories");
        if (loaded != null && loaded.Length > 0)
        {
            categories = loaded;
            Debug.Log("[CategoryController] Auto-loaded " + categories.Length + " categories.");
        }
#endif
    }

    private void OnCategorySelected(MenuCategory cat)
    {
        if (UIFlowController.Instance != null)
            UIFlowController.Instance.ShowItem(cat);
    }
}
