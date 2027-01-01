using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The overworld HUD in the battle menu's style: party cards (name, level, HP / MP bars),
// an EXP strip for the party leader, and a key prompt ("E  FULLY RECOVER") near the bottom.
// Reads BattleData.heroStats every frame. Several things can ask for the prompt (heal stations,
// the boss door); each passes itself as the owner, and the most recent request is shown.
public class StyledHUD : MonoBehaviour
{
    public static StyledHUD Instance { get; private set; }

    static Color Gold => StyledBattleMenu.Gold;
    static Color Ink => StyledBattleMenu.Ink;
    static Color Bone => StyledBattleMenu.Bone;
    static Color Mana => StyledBattleMenu.Mana;
    static Color Red => StyledBattleMenu.LowHP;

    const float CardW = 380f, CardH = 48f, CardGap = 10f, BarW = 130f, Left = 30f, Top = 30f;
    const float NumbersX = 196f + BarW + 6f, NumbersW = CardW - NumbersX - 14f;   // HP / MP figures, right of the bars
    const float ExpBarW = 170f;

    RectTransform stage, partyRoot, expStrip, prompt, keyBadge;
    UIPolygon expFill;
    TextMeshProUGUI expLevel, expToNext, promptText, keyText;
    CanvasGroup promptGroup;
    readonly List<Card> cards = new List<Card>();

    // prompt requests, newest last
    readonly List<(object owner, string key, string text)> prompts = new List<(object, string, string)>();
    string flashText;
    float flashUntil;
    Coroutine popRoutine;
    string shownKey, shownText;

    class Card
    {
        public RectTransform root;
        public TextMeshProUGUI name, level, numbers;
        public UIPolygon hpFill, mpFill;
    }

    // ---------- tests / other scripts ----------
    public int CardCount => cards.Count;
    public string CardName(int i) => cards[i].name.text;
    public string CardLevel(int i) => cards[i].level.text;
    public string CardNumbers(int i) => cards[i].numbers.text;
    public float HpFillWidth(int i) => cards[i].hpFill.rectTransform.sizeDelta.x;
    public Color HpColor(int i) => cards[i].hpFill.color;
    public string ExpLevelText => expLevel.text;
    public string ExpToNextText => expToNext.text;
    public float ExpFillWidth => expFill.rectTransform.sizeDelta.x;
    public bool PromptShowing => prompt.gameObject.activeSelf;
    public string PromptText => promptText.text;
    public string PromptKey => keyBadge.gameObject.activeSelf ? keyText.text : "";

    // =====================================================================

    public static StyledHUD Create()
    {
        var go = new GameObject("StyledHUD", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;   // under the overworld canvas: fades and transitions cover it
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(StyledMenuScreen.StageW, StyledMenuScreen.StageH);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var hud = go.AddComponent<StyledHUD>();
        hud.Build();
        Instance = hud;
        return hud;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Build()
    {
        stage = StyledMenuScreen.NewRect("Stage", (RectTransform)transform);
        stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
        stage.pivot = new Vector2(0.5f, 0.5f);
        stage.sizeDelta = new Vector2(StyledMenuScreen.StageW, StyledMenuScreen.StageH);

        partyRoot = StyledMenuScreen.NewRect("Party", stage);
        StyledMenuScreen.Place(partyRoot, 0, 0, StyledMenuScreen.StageW, StyledMenuScreen.StageH);

        // EXP strip (moved under the cards once we know how many there are)
        expStrip = StyledMenuScreen.NewRect("Exp", stage);
        StyledMenuScreen.Place(expStrip, Left, Top, CardW, 30);
        StyledMenuScreen.NewPolygon("Bg", expStrip, 0, 0, CardW, 30, StyledMenuScreen.WithAlpha(Ink, 0.9f)).SetSkewedRect(12);
        expLevel = StyledMenuScreen.NewText("Level", expStrip, 16, 0, 70, 30, BattleMenuFonts.Anton, 20, Gold, TextAlignmentOptions.MidlineLeft);
        StyledMenuScreen.NewPolygon("BarBg", expStrip, 80, 11, ExpBarW, 8, StyledMenuScreen.WithAlpha(Bone, 0.18f)).SetSkewedRect(20);
        expFill = StyledMenuScreen.NewPolygon("BarFill", expStrip, 80, 11, ExpBarW, 8, Gold);
        expToNext = StyledMenuScreen.NewText("ToNext", expStrip, 80 + ExpBarW + 8, 0, CardW - ExpBarW - 104, 30, BattleMenuFonts.BarlowBold, 16, Bone, TextAlignmentOptions.MidlineRight);

        // key prompt, bottom centre
        const float pw = 440f, ph = 58f;
        prompt = StyledMenuScreen.NewRect("Prompt", stage);
        StyledMenuScreen.Place(prompt, (StyledMenuScreen.StageW - pw) / 2f, 596, pw, ph);
        prompt.pivot = new Vector2(0.5f, 0.5f);
        prompt.anchoredPosition = new Vector2(StyledMenuScreen.StageW / 2f, -(596 + ph / 2f));
        promptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
        promptGroup.blocksRaycasts = false;
        StyledMenuScreen.NewPolygon("Shadow", prompt, 8, 8, pw, ph, Ink).SetSkewedRect(14);
        StyledMenuScreen.NewPolygon("Bg", prompt, 0, 0, pw, ph, StyledMenuScreen.WithAlpha(Ink, 0.95f)).SetSkewedRect(14);
        keyBadge = StyledMenuScreen.NewRect("Key", prompt);
        StyledMenuScreen.Place(keyBadge, 22, 9, 40, 40);
        StyledMenuScreen.NewPolygon("KeyBg", keyBadge, 0, 0, 40, 40, Gold).SetSkewedRect(10);
        keyText = StyledMenuScreen.NewText("KeyText", keyBadge, 0, 0, 40, 40, BattleMenuFonts.Anton, 26, Ink, TextAlignmentOptions.Center);
        promptText = StyledMenuScreen.NewText("Text", prompt, 78, 0, pw - 100, ph, BattleMenuFonts.Anton, 28, Bone, TextAlignmentOptions.MidlineLeft);
        promptText.characterSpacing = 3;
        prompt.gameObject.SetActive(false);

        Refresh();
    }

    // =====================================================================
    // Prompts

    public void SetPrompt(object owner, string key, string text)
    {
        prompts.RemoveAll(p => p.owner == owner);
        prompts.Add((owner, key, text));
        RefreshPrompt();
    }

    public void ClearPrompt(object owner)
    {
        if (prompts.RemoveAll(p => p.owner == owner) > 0) RefreshPrompt();
    }

    // A short gold message in the prompt spot (e.g. "PARTY FULLY RESTORED!")
    public void Flash(string text, float seconds = 2f)
    {
        flashText = text;
        flashUntil = Time.unscaledTime + seconds;
        RefreshPrompt();
    }

    void RefreshPrompt()
    {
        bool flashing = flashText != null && Time.unscaledTime < flashUntil;
        if (!flashing) flashText = null;

        string key = null, text = null;
        if (flashing) { text = flashText; }
        else if (prompts.Count > 0) { var p = prompts[prompts.Count - 1]; key = p.key; text = p.text; }

        bool show = text != null;
        if (!show)
        {
            prompt.gameObject.SetActive(false);
            shownKey = shownText = null;
            return;
        }
        if (prompt.gameObject.activeSelf && key == shownKey && text == shownText) return;

        shownKey = key; shownText = text;
        keyBadge.gameObject.SetActive(!string.IsNullOrEmpty(key));
        keyText.text = key ?? "";
        promptText.text = text;
        promptText.color = flashing ? Gold : Bone;
        // centre the text when there's no key badge
        var rt = promptText.rectTransform;
        bool hasKey = !string.IsNullOrEmpty(key);
        rt.anchoredPosition = new Vector2(hasKey ? 78 : 20, 0);
        rt.sizeDelta = new Vector2(hasKey ? 340 : 400, rt.sizeDelta.y);
        promptText.alignment = hasKey ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;

        prompt.gameObject.SetActive(true);
        if (Application.isPlaying && isActiveAndEnabled)
        {
            if (popRoutine != null) StopCoroutine(popRoutine);
            popRoutine = StartCoroutine(Pop());
        }
    }

    IEnumerator Pop()
    {
        const float duration = 0.16f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = StyledMenuScreen.BackOut(t / duration);
            prompt.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, k);
            promptGroup.alpha = Mathf.Clamp01(t / duration * 1.5f);
            yield return null;
        }
        prompt.localScale = Vector3.one;
        promptGroup.alpha = 1f;
        popRoutine = null;
    }

    // =====================================================================
    // Party + EXP

    void Update()
    {
        Refresh();
        if (flashText != null && Time.unscaledTime >= flashUntil) RefreshPrompt();
    }

    public void Refresh()
    {
        var party = BattleData.heroStats;
        int n = party?.Count ?? 0;
        if (n != cards.Count) BuildCards(n);

        for (int i = 0; i < n; i++)
        {
            var h = party[i];
            var c = cards[i];
            c.name.text = (h.heroName ?? "").ToUpperInvariant();
            c.level.text = "LV " + h.level;
            float hp = h.maxHP > 0 ? Mathf.Clamp01(h.currHP / h.maxHP) : 0f;
            float mp = h.maxMP > 0 ? Mathf.Clamp01(h.currMP / h.maxMP) : 0f;
            SetBar(c.hpFill, 196, 13, BarW * hp);
            SetBar(c.mpFill, 196, 27, BarW * mp);
            c.hpFill.color = hp < 0.25f ? Red : Bone;
            c.numbers.text = $"{Mathf.CeilToInt(h.currHP)}\n{Mathf.CeilToInt(h.currMP)}";
        }

        expStrip.gameObject.SetActive(n > 0);
        if (n > 0)
        {
            var lead = party[0];
            expLevel.text = "LV " + lead.level;
            int toNext = Mathf.Max(0, lead.expToNextLevel - lead.experience);
            float k = lead.expToNextLevel > 0 ? Mathf.Clamp01((float)lead.experience / lead.expToNextLevel) : 0f;
            SetBar(expFill, 80, 11, ExpBarW * k);
            expToNext.text = toNext + " TO NEXT";
        }
    }

    void BuildCards(int n)
    {
        foreach (var c in cards) StyledMenuScreen.DestroyGameObject(c.root.gameObject);
        cards.Clear();
        for (int i = 0; i < n; i++)
        {
            var c = new Card();
            c.root = StyledMenuScreen.NewRect("Card " + i, partyRoot);
            StyledMenuScreen.Place(c.root, Left, Top + i * (CardH + CardGap), CardW, CardH);
            StyledMenuScreen.NewPolygon("Bg", c.root, 0, 0, CardW, CardH, StyledMenuScreen.WithAlpha(Ink, 0.9f)).SetSkewedRect(12);
            StyledMenuScreen.NewPolygon("Stripe", c.root, 0, 0, 6, CardH, i == 0 ? Gold : StyledMenuScreen.WithAlpha(Bone, 0.35f)).SetSkewedRect(12);
            c.name = StyledMenuScreen.NewText("Name", c.root, 20, 0, 120, CardH, BattleMenuFonts.Anton, 22, Bone, TextAlignmentOptions.MidlineLeft);
            c.level = StyledMenuScreen.NewText("Level", c.root, 138, 0, 56, CardH, BattleMenuFonts.Anton, 17, Gold, TextAlignmentOptions.MidlineLeft);
            StyledMenuScreen.NewPolygon("HpBg", c.root, 196, 13, BarW, 8, StyledMenuScreen.WithAlpha(Bone, 0.18f)).SetSkewedRect(20);
            c.hpFill = StyledMenuScreen.NewPolygon("HpFill", c.root, 196, 13, BarW, 8, Bone);
            StyledMenuScreen.NewPolygon("MpBg", c.root, 196, 27, BarW, 8, StyledMenuScreen.WithAlpha(Bone, 0.18f)).SetSkewedRect(20);
            c.mpFill = StyledMenuScreen.NewPolygon("MpFill", c.root, 196, 27, BarW, 8, Mana);
            c.numbers = StyledMenuScreen.NewText("Numbers", c.root, NumbersX, 4, NumbersW, 40, BattleMenuFonts.BarlowBold, 14, Bone, TextAlignmentOptions.TopRight);
            c.numbers.lineSpacing = -14;
            cards.Add(c);
        }
        StyledMenuScreen.Place(expStrip, Left, Top + n * (CardH + CardGap), CardW, 30);
    }

    static void SetBar(UIPolygon fill, float x, float y, float width)
    {
        var rt = fill.rectTransform;
        width = Mathf.Max(0.001f, width);
        if (Mathf.Approximately(rt.sizeDelta.x, width) && fill.Points.Count > 0) return;
        StyledMenuScreen.Place(rt, x, y, width, 8);
        fill.SetSkewedRect(20);
    }
}
