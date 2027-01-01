using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A full-screen menu in the battle menu's style: a see-through slanted gold panel with a name tab,
// a diagonal stack of options, an ink bar on the selected one, a description strip and a hint.
// Used by the title, pause, victory, game over and game clear screens. Built entirely from code.
// Everything animates on unscaled time, so it works while the game is paused.
public class StyledMenuScreen : MonoBehaviour
{
    public class Item
    {
        public string label;
        public string detail = "";          // small text on the right of the row (slot info, percentages)
        public string description = "";     // shown in the strip under the panel
        public bool enabled = true;
        public Action onSubmit;
        public bool isSlider;               // a 0..1 slider: left/right or drag to change
        public float value;
        public Action<float> onValueChanged;
    }

    public const float StageW = 1280f, StageH = 720f;
    const float Tilt = 6f, Slant = 0.09f, RowTop = 34f, RowStep = 66f, ShadowOffset = 14f;
    public const float SliderStep = 0.05f;

    public static Color Gold => StyledBattleMenu.Gold;
    public static Color Ink => StyledBattleMenu.Ink;
    public static Color Bone => StyledBattleMenu.Bone;

    [Tooltip("Top-left of the gold panel, in 1280x720 stage pixels")]
    public Vector2 panelPos = new Vector2(690, 196);
    public float panelWidth = 520f;

    public float PanelOpacity
    {
        get => panelOpacity;
        set { panelOpacity = Mathf.Clamp01(value); if (panelFill != null) panelFill.color = WithAlpha(Gold, panelOpacity); }
    }
    float panelOpacity = 0.65f;

    public RectTransform Stage { get; private set; }
    public RectTransform Decor { get; private set; }     // behind the menu: logos, banners, cards
    public bool IsOpen { get; private set; }
    public bool Locked { get; set; }                      // ignore choices (e.g. a scene is loading)
    public int SelectedIndex { get; private set; }
    public IReadOnlyList<Item> Items => items;
    public string Header => headerText != null ? headerText.text : "";
    public string Description => descText != null ? descText.text : "";
    public string Hint => hintText != null ? hintText.text : "";
    public string ToastText => toastText != null ? toastText.text : "";
    public bool ToastShowing { get; private set; }
    public UIPolygon PanelFill => panelFill;

    RectTransform menuRoot, panel, rowsRoot, descBox, toast;
    UIPolygon panelFill, dim;
    TextMeshProUGUI headerText, descText, hintText, toastText;
    CanvasGroup menuGroup, toastGroup;
    readonly List<Item> items = new List<Item>();
    readonly List<Row> rows = new List<Row>();
    Action onBack;
    Coroutine toastRoutine;

    class Row
    {
        public GameObject go;
        public RectTransform rt;
        public Button button;
        public UIPolygon glow, bar, cursor, track, fill;
        public TextMeshProUGUI label, detail;
        public CanvasGroup group;
        public float trackWidth;
    }

    // =====================================================================

    public static StyledMenuScreen Create(string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(StageW, StageH);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        go.AddComponent<GraphicRaycaster>();
        var screen = go.AddComponent<StyledMenuScreen>();
        screen.Build();
        return screen;
    }

    void Build()
    {
        // a dimmer that covers the whole screen, not just the 16:9 stage
        var dimRt = NewRect("Dim", (RectTransform)transform);
        dimRt.anchorMin = Vector2.zero; dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = dimRt.offsetMax = Vector2.zero;
        dim = dimRt.gameObject.AddComponent<UIPolygon>();
        dim.raycastTarget = false;
        dim.color = WithAlpha(Ink, 0f);
        dim.SetNormalizedPoints(new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));

        Stage = NewRect("Stage", (RectTransform)transform);
        Stage.anchorMin = Stage.anchorMax = new Vector2(0.5f, 0.5f);
        Stage.pivot = new Vector2(0.5f, 0.5f);
        Stage.sizeDelta = new Vector2(StageW, StageH);
        Stage.anchoredPosition = Vector2.zero;

        Decor = NewRect("Decor", Stage);
        Place(Decor, 0, 0, StageW, StageH);
        menuRoot = NewRect("Menu", Stage);
        Place(menuRoot, 0, 0, StageW, StageH);
        menuGroup = menuRoot.gameObject.AddComponent<CanvasGroup>();

        hintText = NewText("Hint", Stage, StageW - 560, StageH - 56, 520, 30, BattleMenuFonts.Anton, 17, Bone, TextAlignmentOptions.MidlineRight);
        hintText.characterSpacing = 6;

        // small "toast" message (e.g. GAME SAVED)
        toast = NewRect("Toast", Stage);
        Place(toast, StageW / 2f - 190, 36, 380, 54);
        toast.localEulerAngles = new Vector3(0, 0, Tilt * 0.5f);
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        NewPolygon("Bg", toast, 0, 0, 380, 54, Ink).SetSkewedRect(14);
        NewPolygon("Stripe", toast, 0, 0, 10, 54, Gold).SetSkewedRect(14);
        toastText = NewText("Text", toast, 24, 0, 340, 54, BattleMenuFonts.Anton, 28, Gold, TextAlignmentOptions.Center);
        toastText.characterSpacing = 4;
    }

    // =====================================================================
    // Public API

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
        if (!visible) IsOpen = false;
    }

    public void SetDim(float alpha) => dim.color = WithAlpha(Ink, alpha);
    public float DimAlpha => dim.color.a;

    public void ClearDecor()
    {
        for (int i = Decor.childCount - 1; i >= 0; i--) DestroyGameObject(Decor.GetChild(i).gameObject);
    }

    public void ShowMenu(string header, List<Item> newItems, Action back, int select = 0, string hint = null)
    {
        ClearMenu();
        items.AddRange(newItems);
        onBack = back;
        Locked = false;
        BuildPanel(header);
        hintText.text = hint ?? (back != null ? "ENTER  SELECT      ESC  BACK" : "ENTER  SELECT");
        IsOpen = true;
        menuRoot.gameObject.SetActive(true);
        Select(Mathf.Clamp(select, 0, Mathf.Max(0, items.Count - 1)));
        if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(PopIn());
    }

    public void HideMenu()
    {
        IsOpen = false;
        menuRoot.gameObject.SetActive(false);
        hintText.text = "";
    }

    public void Select(int index)
    {
        if (index < 0 || index >= items.Count) return;
        SelectedIndex = index;
        for (int i = 0; i < rows.Count; i++) StyleRow(i, i == index);
        descText.text = items[index].description ?? "";
        descBox.gameObject.SetActive(!string.IsNullOrEmpty(descText.text));

        var es = EventSystem.current;
        if (es != null && index < rows.Count && es.currentSelectedGameObject != rows[index].go)
            es.SetSelectedGameObject(rows[index].go);
    }

    public void Submit(int index)
    {
        if (!IsOpen || Locked || index < 0 || index >= items.Count) return;
        var item = items[index];
        if (!item.enabled || item.isSlider) return;
        Select(index);
        item.onSubmit?.Invoke();
    }

    public void Back()
    {
        if (!IsOpen || Locked) return;
        onBack?.Invoke();
    }

    // Changes a slider row by delta (clamped to 0..1, snapped to SliderStep)
    public void Adjust(int index, float delta)
    {
        if (!IsOpen || index < 0 || index >= items.Count || !items[index].isSlider) return;
        SetSliderValue(index, items[index].value + delta);
    }

    public void SetSliderValue(int index, float value)
    {
        var item = items[index];
        float v = Mathf.Clamp01(Mathf.Round(value / SliderStep) * SliderStep);
        bool changed = !Mathf.Approximately(v, item.value);
        item.value = v;
        item.detail = Mathf.RoundToInt(v * 100f) + "%";
        UpdateSliderVisual(index);
        if (changed) item.onValueChanged?.Invoke(v);
    }

    public void Toast(string message, float seconds = 2f)
    {
        toastText.text = message;
        ToastShowing = true;
        toastGroup.alpha = 1f;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        if (Application.isPlaying && isActiveAndEnabled) toastRoutine = StartCoroutine(ToastRoutine(seconds));
    }

    // Every text currently on the screen (tests)
    public List<string> AllText()
    {
        var list = new List<string>();
        foreach (var t in GetComponentsInChildren<TMP_Text>(false)) if (!string.IsNullOrEmpty(t.text)) list.Add(t.text);
        return list;
    }

    // =====================================================================
    // Building

    void ClearMenu()
    {
        for (int i = menuRoot.childCount - 1; i >= 0; i--) DestroyGameObject(menuRoot.GetChild(i).gameObject);
        rows.Clear();
        items.Clear();
        panelFill = null;
    }

    void BuildPanel(string header)
    {
        int n = items.Count;
        float w = panelWidth, h = RowTop + n * RowStep + 30f;

        panel = NewRect("Panel", menuRoot);
        Place(panel, panelPos.x, panelPos.y, w, h);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(panelPos.x + w / 2f, -(panelPos.y + h / 2f));
        panel.localEulerAngles = new Vector3(0, 0, Tilt);

        // shadow only where it sticks out past the see-through gold (right and bottom)
        float s = Slant * w, o = ShadowOffset;
        Vector2 g2 = new Vector2(w - s, h), so = new Vector2(o, o);
        NewPolygon("ShadowRight", panel, 0, 0, w, h, Ink).SetPoints(new Vector2(w - s * o / h, o), new Vector2(w + o, o), g2 + so, g2);
        NewPolygon("ShadowBottom", panel, 0, 0, w, h, Ink).SetPoints(new Vector2(o + s * o / h, h), g2, g2 + so, new Vector2(o, h + o));
        panelFill = NewPolygon("PanelFill", panel, 0, 0, w, h, WithAlpha(Gold, panelOpacity));
        panelFill.SetNormalizedPoints(new Vector2(Slant, 0), new Vector2(1, 0), new Vector2(1 - Slant, 1), new Vector2(0, 1));

        rowsRoot = NewRect("Rows", panel);
        Place(rowsRoot, 0, 0, w, h);

        var tab = NewRect("HeaderTab", panel);
        Place(tab, 64, -20, 240, 40);
        NewPolygon("HeaderBg", tab, 0, 0, 240, 40, Ink).SetSkewedRect(14);
        headerText = NewText("HeaderText", tab, 0, 0, 240, 40, BattleMenuFonts.Anton, 28, Bone, TextAlignmentOptions.Center);
        headerText.characterSpacing = 4;
        headerText.text = header;

        // description strip under the panel
        descBox = NewRect("Description", menuRoot);
        Place(descBox, panelPos.x + 10, panelPos.y + h + 22, w - 20, 52);
        descBox.pivot = new Vector2(0.5f, 0.5f);
        descBox.anchoredPosition = new Vector2(panelPos.x + 10 + (w - 20) / 2f, -(panelPos.y + h + 22 + 26));
        descBox.localEulerAngles = new Vector3(0, 0, Tilt);
        NewPolygon("DescriptionBg", descBox, 0, 0, w - 20, 52, Ink).SetSkewedRect(14);
        descText = NewText("DescriptionText", descBox, 24, 4, w - 68, 44, BattleMenuFonts.BarlowSemiBold, 20, Bone, TextAlignmentOptions.MidlineLeft);

        BuildRows(w);
    }

    void BuildRows(float panelW)
    {
        int n = items.Count;
        float indentStep = Mathf.Min(26f, 88f / Mathf.Max(1, n - 1));
        float width = panelW - 130f;

        for (int i = 0; i < n; i++)
        {
            var item = items[i];
            var row = new Row();
            row.rt = NewRect("Row " + item.label, rowsRoot);
            row.go = row.rt.gameObject;
            float indent = (n - 1 - i) * indentStep + 10f;
            Place(row.rt, 30f + indent, RowTop + i * RowStep, width, RowStep - 2f);

            var hit = row.go.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            row.button = row.go.AddComponent<Button>();
            row.button.targetGraphic = hit;
            row.button.transition = Selectable.Transition.None;
            int index = i;
            row.button.onClick.AddListener(() => Submit(index));
            var events = row.go.AddComponent<StyledScreenRow>();
            events.screen = this;
            events.index = index;
            row.group = row.go.AddComponent<CanvasGroup>();

            float rh = RowStep - 2f;
            row.glow = NewPolygon("Glow", row.rt, 6, 11, width, rh - 10, Bone);
            row.glow.SetSkewedRect(18);
            row.bar = NewPolygon("Bar", row.rt, 0, 5, width, rh - 10, Ink);
            row.bar.SetSkewedRect(18);
            row.cursor = NewPolygon("Cursor", row.rt, -24, rh / 2f - 11, 18, 22, Ink);
            row.cursor.SetNormalizedPoints(new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(0, 1));
            row.label = NewText("Label", row.rt, 26, 0, width - 48, rh, BattleMenuFonts.Anton, 40, Ink, TextAlignmentOptions.MidlineLeft);
            row.label.text = item.label;
            row.label.characterSpacing = 2;
            row.detail = NewText("Detail", row.rt, 26, 0, width - 48, rh, BattleMenuFonts.BarlowExtraBoldItalic, 22, Ink, TextAlignmentOptions.MidlineRight);
            row.detail.text = item.detail;

            if (item.isSlider)
            {
                row.trackWidth = 150f;
                float tx = width - 48 - 64 - row.trackWidth, ty = rh / 2f - 8;
                row.track = NewPolygon("Track", row.rt, tx, ty, row.trackWidth, 16, WithAlpha(Ink, 0.25f));
                row.track.SetSkewedRect(18);
                row.track.raycastTarget = true;
                var drag = row.track.gameObject.AddComponent<StyledScreenSliderTrack>();
                drag.screen = this;
                drag.index = index;
                row.fill = NewPolygon("Fill", row.rt, tx, ty, row.trackWidth, 16, Ink);
            }
            foreach (var g in new Graphic[] { row.glow, row.bar, row.cursor, row.label, row.detail, row.fill })
                if (g != null) g.raycastTarget = false;

            rows.Add(row);
            if (item.isSlider) { item.detail = Mathf.RoundToInt(Mathf.Clamp01(item.value) * 100f) + "%"; UpdateSliderVisual(i); }
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(SlideIn(row, 0.05f + (n - 1 - i) * 0.04f));
        }

        for (int i = 0; i < rows.Count; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = rows[(i - 1 + rows.Count) % rows.Count].button;
            nav.selectOnDown = rows[(i + 1) % rows.Count].button;
            rows[i].button.navigation = nav;
        }
    }

    void StyleRow(int i, bool selected)
    {
        var row = rows[i];
        var item = items[i];
        row.bar.enabled = row.glow.enabled = row.cursor.enabled = selected;
        Color text = selected ? Bone : Ink;
        row.label.color = text;
        row.detail.color = selected ? Gold : Ink;
        if (row.fill != null) row.fill.color = selected ? Gold : Ink;
        if (row.track != null) row.track.color = selected ? WithAlpha(Bone, 0.3f) : WithAlpha(Ink, 0.25f);
        row.group.alpha = item.enabled ? 1f : 0.4f;
    }

    void UpdateSliderVisual(int index)
    {
        var row = rows[index];
        if (row.fill == null) return;
        float w = Mathf.Max(0.001f, row.trackWidth * items[index].value);
        var rt = row.fill.rectTransform;
        rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
        row.fill.SetSkewedRect(18);
        row.detail.text = items[index].detail;
    }

    // =====================================================================
    // Per frame

    void Update()
    {
        if (!IsOpen) return;
        var es = EventSystem.current;
        if (es == null) return;
        int i = rows.FindIndex(r => r.go == es.currentSelectedGameObject);
        if (i >= 0 && i != SelectedIndex) Select(i);
        else if (i < 0 && SelectedIndex < rows.Count) es.SetSelectedGameObject(rows[SelectedIndex].go);
    }

    // =====================================================================
    // Animation (unscaled time: works while paused)

    IEnumerator PopIn()
    {
        const float duration = 0.16f;
        menuGroup.alpha = 0f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            if (panel == null) yield break;
            float k = t / duration;
            menuGroup.alpha = k;
            panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, BackOut(k));
            yield return null;
        }
        menuGroup.alpha = 1f;
        if (panel != null) panel.localScale = Vector3.one;
    }

    IEnumerator SlideIn(Row row, float delay)
    {
        var rt = row.rt;
        Vector2 end = rt.anchoredPosition;
        row.group.alpha = 0f;
        rt.anchoredPosition = end + new Vector2(-50f, 0f);
        for (float t = 0; t < delay; t += Time.unscaledDeltaTime) yield return null;
        const float duration = 0.18f;
        int index = rows.IndexOf(row);
        float full = index >= 0 && index < items.Count && !items[index].enabled ? 0.4f : 1f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            if (rt == null) yield break;
            rt.anchoredPosition = Vector2.LerpUnclamped(end + new Vector2(-50f, 0f), end, BackOut(t / duration));
            row.group.alpha = Mathf.Clamp01(t / duration * 1.5f) * full;
            yield return null;
        }
        if (rt == null) yield break;
        rt.anchoredPosition = end;
        row.group.alpha = full;
    }

    IEnumerator ToastRoutine(float seconds)
    {
        Vector2 end = toast.anchoredPosition;
        for (float t = 0; t < 0.15f; t += Time.unscaledDeltaTime)
        {
            toast.anchoredPosition = end + new Vector2(0, 30f * (1f - BackOut(t / 0.15f)));
            yield return null;
        }
        toast.anchoredPosition = end;
        for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        for (float t = 0; t < 0.2f; t += Time.unscaledDeltaTime) { toastGroup.alpha = 1f - t / 0.2f; yield return null; }
        toastGroup.alpha = 0f;
        ToastShowing = false;
        toastRoutine = null;
    }

    public static float BackOut(float t)
    {
        t = Mathf.Clamp01(t);
        const float s = 1.70158f;
        t -= 1f;
        return t * t * ((s + 1f) * t + s) + 1f;
    }

    // =====================================================================
    // Small helpers (shared with the screens that decorate this one)

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    public static RectTransform NewRect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    // Position a rect by its top-left corner in its parent's top-left, y-down space
    public static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, -y);
    }

    public static UIPolygon NewPolygon(string name, RectTransform parent, float x, float y, float w, float h, Color color)
    {
        var rt = NewRect(name, parent);
        Place(rt, x, y, w, h);
        var poly = rt.gameObject.AddComponent<UIPolygon>();
        poly.color = color;
        poly.raycastTarget = false;
        return poly;
    }

    public static TextMeshProUGUI NewText(string name, RectTransform parent, float x, float y, float w, float h,
                                          TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        var rt = NewRect(name, parent);
        Place(rt, x, y, w, h);
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    // Big slanted title text with an ink drop shadow (logos, PAUSED, VICTORY...)
    public static RectTransform BigTitle(RectTransform parent, string name, string text, float x, float y, float w, float h,
                                         float size, Color color, float rotation = Tilt, float shadow = 6f)
    {
        var rt = NewRect(name, parent);
        Place(rt, x, y, w, h);
        rt.localEulerAngles = new Vector3(0, 0, rotation);
        if (shadow > 0f)
        {
            var sh = NewText("Shadow", rt, shadow, shadow, w, h, BattleMenuFonts.Anton, size, Ink, TextAlignmentOptions.MidlineLeft);
            sh.text = text;
            sh.characterSpacing = 2;
        }
        var t = NewText("Text", rt, 0, 0, w, h, BattleMenuFonts.Anton, size, color, TextAlignmentOptions.MidlineLeft);
        t.text = text;
        t.characterSpacing = 2;
        return rt;
    }

    public static void DestroyGameObject(GameObject go)
    {
        if (go == null) return;
        if (Application.isPlaying) Destroy(go);
        else DestroyImmediate(go);
    }
}

// Mouse hover, Esc / controller back, and left/right for sliders on a StyledMenuScreen row
public class StyledScreenRow : MonoBehaviour, IPointerEnterHandler, ICancelHandler, IMoveHandler
{
    public StyledMenuScreen screen;
    public int index;

    public void OnPointerEnter(PointerEventData eventData) => screen?.Select(index);
    public void OnCancel(BaseEventData eventData) => screen?.Back();
    public void OnMove(AxisEventData eventData)
    {
        if (screen == null) return;
        if (eventData.moveDir == MoveDirection.Left) screen.Adjust(index, -StyledMenuScreen.SliderStep * 2f);
        else if (eventData.moveDir == MoveDirection.Right) screen.Adjust(index, StyledMenuScreen.SliderStep * 2f);
    }
}

// Click or drag along a slider's track to set its value
public class StyledScreenSliderTrack : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    public StyledMenuScreen screen;
    public int index;

    public void OnPointerDown(PointerEventData e) => SetFrom(e);
    public void OnDrag(PointerEventData e) => SetFrom(e);

    void SetFrom(PointerEventData e)
    {
        var rt = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 local)) return;
        float k = Mathf.InverseLerp(rt.rect.xMin, rt.rect.xMax, local.x);
        screen?.SetSliderValue(index, k);
    }
}
