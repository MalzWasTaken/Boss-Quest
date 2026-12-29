using System.Collections;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Battle messages ("Slime draws near!", "Malzino dealt 12 damage...") as a slanted black ribbon
// at the top of the screen, matching the new battle menu. BattleLogUI sends its messages here.
public class StyledBattleLog : MonoBehaviour
{
    static StyledBattleLog instance;

    const float StageW = 1280f, StageH = 720f;
    const float RibbonHeight = 60f, RibbonTop = 34f, Tilt = 2f, Skew = 14f;
    const float MinWidth = 360f, MaxWidth = 1000f, PadX = 64f;

    RectTransform stage, ribbon;
    UIPolygon shadow, fill, tag;
    TextMeshProUGUI text;
    CanvasGroup group;
    Coroutine anim;
    static readonly Vector2 Home = new Vector2(0f, -(RibbonTop + RibbonHeight / 2f));

    public bool IsShowing { get; private set; }
    public string CurrentText => text != null ? text.text : "";

    // One per scene, created the first time a message arrives
    public static StyledBattleLog Get()
    {
        if (instance != null) return instance;
        var go = new GameObject("StyledBattleLog", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;   // under the old BattleCanvas so scene fades still cover it
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(StageW, StageH);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        instance = go.AddComponent<StyledBattleLog>();
        instance.Build();
        return instance;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Build()
    {
        stage = New("Stage", (RectTransform)transform);
        stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
        stage.sizeDelta = new Vector2(StageW, StageH);

        ribbon = New("Ribbon", stage);
        ribbon.anchorMin = ribbon.anchorMax = new Vector2(0.5f, 1f);
        ribbon.pivot = new Vector2(0.5f, 0.5f);
        ribbon.anchoredPosition = Home;
        ribbon.localEulerAngles = new Vector3(0, 0, Tilt);
        group = ribbon.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        shadow = Poly("Shadow", StyledBattleMenu.Gold);
        fill = Poly("Fill", StyledBattleMenu.Ink);
        tag = Poly("Tag", StyledBattleMenu.Gold);

        var trt = New("Text", ribbon);
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(PadX * 0.6f, 0f); trt.offsetMax = new Vector2(-PadX * 0.4f, 0f);
        text = trt.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = BattleMenuFonts.BarlowBold;
        text.fontSize = 30;
        text.characterSpacing = 1;
        text.color = StyledBattleMenu.Bone;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.richText = true;
        text.raycastTarget = false;

        ribbon.gameObject.SetActive(false);
    }

    // Show a message (replaces the one on screen)
    public void Show(string message)
    {
        string styled = Highlight(message);
        text.text = styled;
        float width = Mathf.Clamp(text.GetPreferredValues(styled).x + PadX * 1.6f, MinWidth, MaxWidth);
        Layout(width);

        bool wasShowing = IsShowing;
        IsShowing = true;
        ribbon.gameObject.SetActive(true);
        if (!Application.isPlaying) { group.alpha = 1f; return; }
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(wasShowing ? Punch() : SlideIn());
    }

    public void Hide()
    {
        if (!IsShowing) return;
        IsShowing = false;
        if (!Application.isPlaying || !isActiveAndEnabled) { ribbon.gameObject.SetActive(false); return; }
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(SlideOut());
    }

    // numbers in gold: "dealt 12 damage" -> "dealt <gold>12</gold> damage"
    public static string Highlight(string message)
    {
        if (string.IsNullOrEmpty(message)) return "";
        string gold = ColorUtility.ToHtmlStringRGB(StyledBattleMenu.Gold);
        return Regex.Replace(message, @"\d+", m => $"<color=#{gold}>{m.Value}</color>");
    }

    void Layout(float width)
    {
        ribbon.sizeDelta = new Vector2(width, RibbonHeight);
        SetRect(shadow.rectTransform, 6, 6, width, RibbonHeight);
        shadow.SetSkewedRect(Skew);
        SetRect(fill.rectTransform, 0, 0, width, RibbonHeight);
        fill.SetSkewedRect(Skew);
        SetRect(tag.rectTransform, 10, 0, 14, RibbonHeight);
        tag.SetSkewedRect(Skew);
    }

    IEnumerator SlideIn()
    {
        Vector2 end = Home;
        Vector2 start = end + new Vector2(-80f, 0f);
        for (float t = 0f; t < 0.16f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.16f, 3f);
            ribbon.anchoredPosition = Vector2.LerpUnclamped(start, end, k);
            group.alpha = k;
            yield return null;
        }
        ribbon.anchoredPosition = end;
        group.alpha = 1f;
    }

    IEnumerator Punch()
    {
        group.alpha = 1f;
        ribbon.anchoredPosition = Home;
        for (float t = 0f; t < 0.12f; t += Time.unscaledDeltaTime)
        {
            ribbon.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, t / 0.12f);
            yield return null;
        }
        ribbon.localScale = Vector3.one;
    }

    IEnumerator SlideOut()
    {
        Vector2 home = Home;
        for (float t = 0f; t < 0.14f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.14f;
            ribbon.anchoredPosition = home + new Vector2(60f * k, 0f);
            group.alpha = 1f - k;
            yield return null;
        }
        ribbon.anchoredPosition = home;
        ribbon.localScale = Vector3.one;
        ribbon.gameObject.SetActive(false);
    }

    RectTransform New(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    UIPolygon Poly(string name, Color color)
    {
        var p = New(name, ribbon).gameObject.AddComponent<UIPolygon>();
        p.color = color;
        p.raycastTarget = false;
        return p;
    }

    static void SetRect(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, -y);
    }
}
