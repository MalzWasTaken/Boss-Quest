using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The "B2" battle menu: a slanted gold panel with a diagonal command stack, and a thin
// triangle from the active hero's chest to the selected row. Builds its own UI from code,
// so no scene wiring is needed. BattleMenuUI creates it and hands it each hero's turn.
//
// Layout numbers are in "stage" pixels: a 1280x720 area, (0,0) top-left, y down,
// the same coordinates as the design mockup.
public class StyledBattleMenu : MonoBehaviour
{
    // ---------- look ----------
    public static readonly Color Gold = Hex("F5B82E");
    public static readonly Color Ink = Hex("0D0B14");
    public static readonly Color Bone = Hex("F5F0E6");
    public static readonly Color Mana = Hex("7DD3FC");
    public static readonly Color LowHP = Hex("FF6B6B");

    const float StageW = 1280f, StageH = 720f;
    static readonly Vector2 PanelPos = new Vector2(690, 196);
    static readonly Vector2 PanelSize = new Vector2(520, 330);
    const float PanelTilt = 6f;            // degrees, leaning up to the right
    const float PanelSlant = 0.09f;        // left edge leans in by 9% of the width at the top
    const float RowTop = 34f;
    const float TriangleHalfWidth = 24f;   // half the width of the triangle where it meets the panel

    public enum Mode { Commands, Abilities, Enemies, Allies }

    // How the triangle ends where it meets the hero
    public enum TipStyle { InkedPoint, FadeIn, InkedAndFaded }
    public TipStyle tipStyle = TipStyle.InkedPoint;
    public float tipOutline = 5f;        // ink outline width for the inked styles

    // How solid the gold panel and triangle are (text, selected bar and tabs always stay solid)
    public float PanelOpacity
    {
        get => panelOpacity;
        set
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, panelOpacity) && panelFill != null && Mathf.Approximately(panelFill.color.a, value)) return;
            panelOpacity = value;
            ApplyPanelOpacity();
        }
    }
    float panelOpacity = 0.65f;
    UIPolygon panelFill;
    public UIPolygon PanelFill => panelFill;   // tests

    void ApplyPanelOpacity()
    {
        if (panelFill != null) panelFill.color = WithAlpha(Gold, panelOpacity);
        if (triangle != null) triangle.color = WithAlpha(Gold, panelOpacity);
    }

    static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    [Range(0f, 1f)] public float tipFade = 0.4f;   // how much of the triangle fades, for the fade styles
    public Vector2 pointOffset;          // nudge where the point lands (menu pixels: +x right, +y up)

    public class Entry
    {
        public string label;
        public string cost = "";
        public string description = "";
        public bool enabled = true;
        public Action onPick;
        public Action onHover;
    }

    // ---------- set by BattleMenuUI ----------
    public BattleAction attackAction;
    public BattleAction defendAction;
    public Action<BattleAction, Combatant> onConfirm;   // default: BattleManager.OnActionConfirmed
    public Action onRun;
    public Func<bool> onBackToPreviousHero;              // default: BattleManager.GoBackToPreviousHero
    public Func<BaseHero> previousHero;                   // default: BattleManager.PreviousPlanningHero

    // ---------- state (public getters are used by tests) ----------
    public bool IsOpen { get; private set; }
    public Mode CurrentMode { get; private set; }
    public IReadOnlyList<Entry> Entries => entries;
    public int SelectedIndex { get; private set; }
    public string HeaderText => headerText != null ? headerText.text : "";
    public string DescriptionText => descriptionText != null ? descriptionText.text : "";
    public BaseHero ActiveHero => hero;

    BaseHero hero;
    BattleAction pending;
    Mode targetReturnMode;
    readonly List<Entry> entries = new List<Entry>();
    readonly List<Row> rows = new List<Row>();
    readonly Dictionary<Mode, int> lastIndex = new Dictionary<Mode, int>();
    float baseY;                            // where the triangle meets the panel (panel-local y), eased
    float rowStep = 66f, rowHeight = 64f, rowFont = 46f;

    // ---------- UI objects ----------
    RectTransform stage, menuRoot, panel, rowsRoot, headerTab, descriptionBox, partyRoot;
    UITriangle triangle, triangleOutline;
    UIPolygon headerBg;
    public UITriangle TriangleFill => triangle;          // tests
    public UITriangle TriangleOutline => triangleOutline;
    TextMeshProUGUI headerText, descriptionText, hintText;
    RectTransform targetArrow;
    Combatant arrowTarget;
    public Combatant ArrowTarget => arrowTarget;      // who the down-arrow is over (tests)
    public string HintText => hintText != null ? hintText.text : "";
    readonly List<PartyCard> cards = new List<PartyCard>();

    class Row
    {
        public GameObject go;
        public RectTransform rt;
        public Button button;
        public UIPolygon bar, glow, cursor;
        public TextMeshProUGUI label, cost;
        public CanvasGroup group;
    }

    class PartyCard
    {
        public BaseHero hero;
        public UIPolygon stripe, hpFill, mpFill;
        public RectTransform hpRect, mpRect;
        public TextMeshProUGUI name, numbers;
        public float barWidth;
    }

    // =====================================================================
    // Creation
    // =====================================================================

    public static StyledBattleMenu Create()
    {
        var go = new GameObject("StyledBattleMenu", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;   // under the old BattleCanvas: fades, battle log and result screens draw on top
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(StageW, StageH);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // whole stage always fits on screen
        go.AddComponent<GraphicRaycaster>();

        var menu = go.AddComponent<StyledBattleMenu>();
        menu.Build();
        return menu;
    }

    void Build()
    {
        stage = NewRect("Stage", (RectTransform)transform);
        stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
        stage.pivot = new Vector2(0.5f, 0.5f);
        stage.sizeDelta = new Vector2(StageW, StageH);
        stage.anchoredPosition = Vector2.zero;

        // party cards stay up all battle; everything under menuRoot only shows on a hero's turn
        partyRoot = NewRect("Party", stage);
        Place(partyRoot, 0, 0, StageW, StageH);
        menuRoot = NewRect("Menu", stage);
        Place(menuRoot, 0, 0, StageW, StageH);

        // triangle from the hero to the panel (drawn under the panel)
        triangleOutline = NewTriangle("TriangleOutline", Ink);
        triangleOutline.RingOnly = true;        // an ink line round the edges, nothing behind the gold
        triangle = NewTriangle("Triangle", Gold);

        // the slanted gold panel
        panel = NewRect("Panel", menuRoot);
        Place(panel, PanelPos.x, PanelPos.y, PanelSize.x, PanelSize.y);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(PanelPos.x + PanelSize.x / 2f, -(PanelPos.y + PanelSize.y / 2f));
        panel.localEulerAngles = new Vector3(0, 0, PanelTilt);
        var panelShape = new[] { V(PanelSlant, 0), V(1, 0), V(1 - PanelSlant, 1), V(0, 1) };
        // The ink shadow only where it sticks out past the gold (right and bottom), so a
        // see-through panel doesn't show a dark shadow through it
        foreach (var (name, pts) in PanelShadowStrips())
            NewPolygon(name, panel, 0, 0, PanelSize.x, PanelSize.y, Ink).SetPoints(pts);
        panelFill = NewPolygon("PanelFill", panel, 0, 0, PanelSize.x, PanelSize.y, Gold);
        panelFill.SetNormalizedPoints(panelShape);

        rowsRoot = NewRect("Rows", panel);
        Place(rowsRoot, 0, 0, PanelSize.x, PanelSize.y);

        headerTab = NewRect("HeaderTab", panel);
        Place(headerTab, 64, -20, 200, 40);
        headerBg = NewPolygon("HeaderBg", headerTab, 0, 0, 200, 40, Ink);
        headerText = NewText("HeaderText", headerTab, 0, 0, 200, 40, BattleMenuFonts.Anton, 30, Bone, TextAlignmentOptions.Center);
        headerText.characterSpacing = 4;

        // description strip under the panel
        descriptionBox = NewRect("Description", menuRoot);
        Place(descriptionBox, 700, 548, 500, 52);
        descriptionBox.pivot = new Vector2(0.5f, 0.5f);
        descriptionBox.anchoredPosition = new Vector2(700 + 250, -(548 + 26));
        descriptionBox.localEulerAngles = new Vector3(0, 0, PanelTilt);
        NewPolygon("DescriptionBg", descriptionBox, 0, 0, 500, 52, Ink).SetSkewedRect(14);
        descriptionText = NewText("DescriptionText", descriptionBox, 24, 4, 452, 44, BattleMenuFonts.BarlowSemiBold, 20, Bone, TextAlignmentOptions.MidlineLeft);
        ApplyPanelOpacity();
        descriptionText.textWrappingMode = TextWrappingModes.Normal;

        hintText = NewText("Hint", menuRoot, StageW - 40 - 420, StageH - 30 - 24, 420, 24, BattleMenuFonts.BarlowBold, 17,
                           new Color(Bone.r, Bone.g, Bone.b, 0.8f), TextAlignmentOptions.MidlineRight);
        hintText.characterSpacing = 6;
        hintText.raycastTarget = true;
        var hintButton = hintText.gameObject.AddComponent<Button>();
        hintButton.transition = Selectable.Transition.None;
        hintButton.navigation = new Navigation { mode = Navigation.Mode.None };
        hintButton.onClick.AddListener(Back);

        // bobbing arrow pointing down at the highlighted target
        targetArrow = NewRect("TargetArrow", menuRoot);
        Place(targetArrow, 0, 0, 44, 52);
        targetArrow.pivot = new Vector2(0.5f, 0f);   // the arrow's point sits on the target
        var arrowShape = new[] { V(0.22f, 0), V(0.78f, 0), V(0.78f, 0.45f), V(1, 0.45f), V(0.5f, 1), V(0, 0.45f), V(0.22f, 0.45f) };
        NewPolygon("ArrowShadow", targetArrow, 5, 5, 44, 52, Ink).SetNormalizedPoints(arrowShape);
        NewPolygon("ArrowOutline", targetArrow, -3, -3, 50, 58, Ink).SetNormalizedPoints(arrowShape);
        NewPolygon("Arrow", targetArrow, 0, 0, 44, 52, Gold).SetNormalizedPoints(arrowShape);
        targetArrow.gameObject.SetActive(false);

        menuRoot.gameObject.SetActive(false);
    }

    // =====================================================================
    // Public flow
    // =====================================================================

    public void ShowForHero(BaseHero newHero)
    {
        hero = newHero;
        lastIndex.Clear();
        BuildPartyCardsIfNeeded();
        stage.gameObject.SetActive(true);
        menuRoot.gameObject.SetActive(true);
        IsOpen = true;
        OpenMode(Mode.Commands, 0);
        baseY = RowCentreY(SelectedIndex);
        if (Application.isPlaying) StartCoroutine(PopIn(panel, 0.24f));
    }

    public void Hide()
    {
        IsOpen = false;
        SetArrowTarget(null);
        if (menuRoot != null) menuRoot.gameObject.SetActive(false);
        if (EventSystem.current != null && rows.Any(r => r.go == EventSystem.current.currentSelectedGameObject))
            EventSystem.current.SetSelectedGameObject(null);
    }

    // Party cards on screen without the command panel (battle start, enemy turns)
    public void ShowParty()
    {
        BuildPartyCardsIfNeeded();
        stage.gameObject.SetActive(true);
    }

    // Battle over: hide the party cards too
    public void HideEverything()
    {
        Hide();
        if (stage != null) stage.gameObject.SetActive(false);
    }

    public bool PartyVisible => stage != null && stage.gameObject.activeInHierarchy && cards.Count > 0;

    public void Pick(int index)
    {
        if (!IsOpen || index < 0 || index >= entries.Count) return;
        Select(index);
        var e = entries[index];
        if (!e.enabled) return;
        e.onPick?.Invoke();
    }

    public void Back()
    {
        if (!IsOpen) return;
        switch (CurrentMode)
        {
            case Mode.Commands:
                // change your mind about the previous hero's action
                if (PreviousHero() == null) return;
                SetArrowTarget(null);
                var goBack = onBackToPreviousHero ?? (() => BattleManager.Instance != null && BattleManager.Instance.GoBackToPreviousHero());
                goBack();
                break;
            case Mode.Abilities:
                OpenMode(Mode.Commands, Remembered(Mode.Commands));
                break;
            case Mode.Enemies:
            case Mode.Allies:
                SetArrowTarget(null);
                OpenMode(targetReturnMode, Remembered(targetReturnMode));
                break;
        }
    }

    public void Select(int index)
    {
        if (index < 0 || index >= entries.Count) return;
        SelectedIndex = index;
        lastIndex[CurrentMode] = index;
        for (int i = 0; i < rows.Count; i++) StyleRow(rows[i], entries[i], i == index);
        if (descriptionText != null) descriptionText.text = entries[index].description;
        SetArrowTarget(null);
        entries[index].onHover?.Invoke();

        var es = EventSystem.current;
        if (es != null && index < rows.Count && es.currentSelectedGameObject != rows[index].go)
            es.SetSelectedGameObject(rows[index].go);
    }

    // =====================================================================
    // The lists
    // =====================================================================

    void OpenMode(Mode mode, int selectIndex)
    {
        CurrentMode = mode;
        entries.Clear();
        switch (mode)
        {
            case Mode.Commands: BuildCommandEntries(); break;
            case Mode.Abilities: BuildAbilityEntries(); break;
            case Mode.Enemies: BuildEnemyEntries(); break;
            case Mode.Allies: BuildAllyEntries(); break;
        }
        SetHeader(mode == Mode.Commands ? hero.combatantName.ToUpper()
                : mode == Mode.Abilities ? "ABILITIES" : "TARGET");
        BuildRows();
        UpdateHint();
        Select(Mathf.Clamp(selectIndex, 0, entries.Count - 1));
    }

    void BuildCommandEntries()
    {
        bool hasAbilities = hero.abilities != null && hero.abilities.Count > 0;
        bool canRun = !BattleData.isFinalBoss;

        entries.Add(new Entry
        {
            label = "ATTACK",
            description = Describe(attackAction, "A basic strike on one enemy."),
            onPick = () => { pending = attackAction; OpenTargets(Mode.Enemies, Mode.Commands); }
        });
        entries.Add(new Entry
        {
            label = "ABILITIES",
            enabled = hasAbilities,
            description = hasAbilities ? "Use a learned skill. Costs MP." : "No abilities learned yet.",
            onPick = () => OpenMode(Mode.Abilities, 0)
        });
        entries.Add(new Entry
        {
            label = "DEFEND",
            description = Describe(defendAction, "Halve the damage you take this turn."),
            onPick = () => Confirm(defendAction, null)
        });
        entries.Add(new Entry
        {
            label = "RUN",
            enabled = canRun,
            description = canRun ? "Try to escape. Works about half the time." : "There is no escape from this fight.",
            onPick = () => { Hide(); onRun?.Invoke(); }
        });
    }

    void BuildAbilityEntries()
    {
        foreach (var ability in hero.abilities)
        {
            var a = ability;
            bool affordable = hero.currMP >= a.mpCost;
            string desc = Describe(a, a.targetsAllies ? "Support an ally." : "A special attack.");
            entries.Add(new Entry
            {
                label = a.actionName.ToUpper(),
                cost = a.mpCost > 0 ? $"{a.mpCost:0} MP" : "",
                enabled = affordable,
                description = affordable ? desc : $"Not enough MP. {desc}",
                onPick = () =>
                {
                    pending = a;
                    if (a is MultiHealAction) Confirm(a, hero);   // heals everyone: no target to pick
                    else if (a.targetsAllies) OpenTargets(Mode.Allies, Mode.Abilities);
                    else OpenTargets(Mode.Enemies, Mode.Abilities);
                }
            });
        }
        AddBackEntry("Return to your commands.");
    }

    void BuildEnemyEntries()
    {
        var living = BattleManager.Instance != null ? BattleManager.Instance.GetLivingEnemies() : new List<BaseEnemy>();
        var labels = UniqueLabels(living.Select(e => e.combatantName).ToList());
        for (int i = 0; i < living.Count; i++)
        {
            var enemy = living[i];
            entries.Add(new Entry
            {
                label = labels[i],
                description = $"Use {pending?.actionName ?? "it"} on {enemy.combatantName}.",
                onHover = () => SetArrowTarget(enemy),
                onPick = () => Confirm(pending, enemy)
            });
        }
        AddBackEntry("Choose something else.");
    }

    void BuildAllyEntries()
    {
        var living = BattleManager.Instance != null ? BattleManager.Instance.GetLivingHeroes() : new List<BaseHero>();
        foreach (var ally in living)
        {
            var target = ally;
            entries.Add(new Entry
            {
                label = ally.combatantName.ToUpper(),
                cost = $"{(int)ally.currHP}/{(int)ally.maxHP}",
                description = $"Use {pending?.actionName ?? "it"} on {ally.combatantName}.",
                onHover = () => SetArrowTarget(target),
                onPick = () => Confirm(pending, target)
            });
        }
        AddBackEntry("Choose something else.");
    }

    void AddBackEntry(string description)
    {
        entries.Add(new Entry { label = "BACK", description = description, onPick = Back });
    }

    void OpenTargets(Mode targetMode, Mode returnTo)
    {
        targetReturnMode = returnTo;
        OpenMode(targetMode, 0);
    }

    void Confirm(BattleAction action, Combatant target)
    {
        Hide();
        var confirm = onConfirm ?? ((a, t) => BattleManager.Instance?.OnActionConfirmed(a, t));
        confirm(action, target);
    }

    static string Describe(BattleAction action, string fallback) =>
        action != null && !string.IsNullOrWhiteSpace(action.description) ? action.description : fallback;

    // "Slime", "Slime" -> "SLIME A", "SLIME B"
    static List<string> UniqueLabels(List<string> names)
    {
        var result = new List<string>();
        var seen = new Dictionary<string, int>();
        foreach (var n in names)
        {
            int total = names.Count(x => x == n);
            seen.TryGetValue(n, out int k);
            seen[n] = k + 1;
            result.Add(total > 1 ? $"{n.ToUpper()} {(char)('A' + k)}" : n.ToUpper());
        }
        return result;
    }

    int Remembered(Mode mode) => lastIndex.TryGetValue(mode, out int i) ? i : 0;

    BaseHero PreviousHero() =>
        previousHero != null ? previousHero() : BattleManager.Instance?.PreviousPlanningHero();

    void UpdateHint()
    {
        if (hintText == null) return;
        if (CurrentMode == Mode.Commands)
        {
            var prev = PreviousHero();
            hintText.text = prev != null ? $"ENTER  SELECT      ESC  BACK TO {prev.combatantName.ToUpper()}" : "ENTER  SELECT";
        }
        else hintText.text = "ENTER  SELECT      ESC  BACK";
    }

    void SetArrowTarget(Combatant target)
    {
        arrowTarget = target;
        if (targetArrow != null) targetArrow.gameObject.SetActive(target != null);
        if (target != null) UpdateArrow();
    }

    void UpdateArrow()
    {
        if (arrowTarget == null || targetArrow == null) return;
        var cam = Camera.main;
        if (cam == null || !TryWorldToStage(cam, TopOf(arrowTarget) + Vector3.up * 0.25f, out Vector2 p))
        {
            targetArrow.gameObject.SetActive(false);
            return;
        }
        targetArrow.gameObject.SetActive(true);
        float bob = Application.isPlaying ? Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 10f : 0f;
        targetArrow.anchoredPosition = new Vector2(p.x, -(p.y - bob));
    }

    readonly Dictionary<Combatant, Renderer[]> boundsCache = new Dictionary<Combatant, Renderer[]>();

    Vector3 TopOf(Combatant c)
    {
        if (!boundsCache.TryGetValue(c, out var renderers) || renderers == null)
            boundsCache[c] = renderers = c.GetComponentsInChildren<Renderer>()
                .Where(r => !(r is ParticleSystemRenderer) && r.GetComponentInParent<Canvas>() == null).ToArray();
        if (renderers.Length == 0) return c.transform.position + Vector3.up * 1.5f;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    // World point -> stage pixels (top-left origin, y down)
    bool TryWorldToStage(Camera cam, Vector3 world, out Vector2 stagePoint)
    {
        stagePoint = default;
        Vector3 screen = cam.WorldToScreenPoint(world);
        if (screen.z <= 0f) return false;   // behind the camera
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, screen, null, out Vector2 local)) return false;
        stagePoint = new Vector2(local.x + StageW / 2f, StageH / 2f - local.y);
        return true;
    }

    // =====================================================================
    // Rows
    // =====================================================================

    void BuildRows()
    {
        foreach (var r in rows) DestroyGameObject(r.go);
        rows.Clear();

        int n = entries.Count;
        // shrink rows a little when a list is long, so it still fits the panel
        rowStep = Mathf.Min(66f, (PanelSize.y - RowTop - 12f) / Mathf.Max(1, n));
        rowHeight = rowStep - 2f;
        rowFont = Mathf.Min(46f, rowHeight * 0.72f);
        float indentStep = Mathf.Min(26f, 88f / Mathf.Max(1, n - 1));   // the stack never gets wider than a 4-row list
        float width = CurrentMode == Mode.Commands ? 300f : 380f;

        for (int i = 0; i < n; i++)
        {
            var e = entries[i];
            var row = new Row();
            row.rt = NewRect("Row " + e.label, rowsRoot);
            row.go = row.rt.gameObject;
            float indent = (n - 1 - i) * indentStep + 10f;   // diagonal stack, growing out toward the hero
            Place(row.rt, 30f + indent, RowTop + i * rowStep, width, rowHeight);

            var hit = row.go.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);       // invisible, catches the mouse
            row.button = row.go.AddComponent<Button>();
            row.button.targetGraphic = hit;
            row.button.transition = Selectable.Transition.None;
            int index = i;
            row.button.onClick.AddListener(() => Pick(index));
            var events = row.go.AddComponent<StyledMenuRow>();
            events.menu = this;
            events.index = index;
            row.group = row.go.AddComponent<CanvasGroup>();

            row.glow = NewPolygon("Glow", row.rt, 6, 6, width, rowHeight - 10, Bone);
            Place(row.glow.rectTransform, 6, 11, width, rowHeight - 10);
            row.glow.SetSkewedRect(18);
            row.bar = NewPolygon("Bar", row.rt, 0, 5, width, rowHeight - 10, Ink);
            row.bar.SetSkewedRect(18);
            row.cursor = NewPolygon("Cursor", row.rt, -24, rowHeight / 2f - 11, 18, 22, Ink);
            row.cursor.SetNormalizedPoints(V(0, 0), V(1, 0.5f), V(0, 1));
            row.label = NewText("Label", row.rt, 26, 0, width - 48, rowHeight, BattleMenuFonts.Anton, rowFont, Ink, TextAlignmentOptions.MidlineLeft);
            row.label.text = e.label;
            row.label.characterSpacing = 2;
            row.cost = NewText("Cost", row.rt, 26, 0, width - 48, rowHeight, BattleMenuFonts.BarlowExtraBoldItalic, 22, Ink, TextAlignmentOptions.MidlineRight);
            row.cost.text = e.cost;
            foreach (var g in new Graphic[] { row.glow, row.bar, row.cursor, row.label, row.cost }) g.raycastTarget = false;

            rows.Add(row);
            if (Application.isPlaying) StartCoroutine(SlideIn(row, 0.06f + (n - 1 - i) * 0.045f));
        }

        // up/down (keyboard, d-pad) wraps around the list
        for (int i = 0; i < rows.Count; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = rows[(i - 1 + rows.Count) % rows.Count].button;
            nav.selectOnDown = rows[(i + 1) % rows.Count].button;
            rows[i].button.navigation = nav;
        }
    }

    void StyleRow(Row row, Entry e, bool selected)
    {
        float alpha = e.enabled ? 1f : 0.4f;
        row.bar.color = selected ? Ink : new Color(0, 0, 0, 0);
        row.glow.color = selected ? Bone : new Color(0, 0, 0, 0);
        row.cursor.color = selected ? Ink : new Color(0, 0, 0, 0);
        Color text = selected ? Bone : Ink;
        text.a = alpha;
        row.label.color = text;
        row.cost.color = text;
    }

    float RowCentreY(int index) => RowTop + index * rowStep + rowHeight / 2f;

    void SetHeader(string text)
    {
        headerText.text = text;
        float w = Mathf.Max(120f, headerText.GetPreferredValues(text).x + 44f);
        Place(headerTab, 64, -20, w, 40);
        Place(headerText.rectTransform, 0, 0, w, 40);
        Place(headerBg.rectTransform, 0, 0, w, 40);
        headerBg.SetSkewedRect(16);
    }

    // =====================================================================
    // Every frame: selection, triangle, party cards
    // =====================================================================

    void Update()
    {
        if (stage.gameObject.activeSelf) BuildPartyCardsIfNeeded();   // picks up heroes spawned after the menu
        UpdatePartyCards();
        if (!IsOpen) return;

        // keep in step with mouse / keyboard / controller selection
        var es = EventSystem.current;
        if (es != null)
        {
            int i = rows.FindIndex(r => r.go == es.currentSelectedGameObject);
            if (i >= 0 && i != SelectedIndex) Select(i);
            else if (i < 0 && SelectedIndex < rows.Count) es.SetSelectedGameObject(rows[SelectedIndex].go);
        }

        // ease the triangle's wide end toward the selected row
        float target = RowCentreY(SelectedIndex);
        baseY = Mathf.Lerp(baseY, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f));
        UpdateTriangle();
        UpdateArrow();
    }

    void UpdateTriangle()
    {
        bool visible = TryGetHeroStagePoint(out Vector2 tip);
        triangle.enabled = visible;
        triangleOutline.enabled = visible && tipStyle != TipStyle.FadeIn;
        if (!visible) return;
        DrawTriangle(tip, TriangleBase(baseY));
    }

    // Draws the connector in the chosen tip style. Public so tests can check each style.
    public void DrawTriangle(Vector2 tip, (Vector2 a, Vector2 b) bottom)
    {
        var (a, b) = bottom;
        bool inked = tipStyle != TipStyle.FadeIn;
        float fade = tipStyle == TipStyle.InkedPoint ? 0f : tipFade;

        triangle.Set(tip, a, b, fade);

        triangleOutline.enabled = inked;
        if (!inked) return;

        // The ink spike runs past the gold point. Pull the gold back so the very end of the
        // spike (what the eye reads as the point) lands on the hero instead of past them.
        triangleOutline.Set(tip, a, b, fade, tipOutline);
        triangleOutline.GetCorners(out _, out _, out Vector2 spike, out _, out _);
        Vector2 goldTip = tip - (spike - tip);
        triangle.Set(goldTip, a, b, fade);
        triangleOutline.Set(goldTip, a, b, fade, tipOutline);
    }

    // Where the visible point ends up (the ink spike for inked styles, the gold point otherwise)
    public Vector2 VisiblePoint
    {
        get
        {
            if (triangleOutline.enabled) { triangleOutline.GetCorners(out _, out _, out Vector2 s, out _, out _); return s; }
            return triangle.Tip;
        }
    }

    // The panel's drop shadow, as the two strips that show past the gold (panel-local, y down)
    public const float ShadowOffset = 14f;
    public static (string, Vector2[])[] PanelShadowStrips()
    {
        float w = PanelSize.x, h = PanelSize.y, s = PanelSlant * w, o = ShadowOffset;
        Vector2 g2 = new Vector2(w - s, h), so = new Vector2(o, o);
        Vector2 topRight = new Vector2(w - s * o / h, o);    // gold's right edge where the shadow starts
        Vector2 bottomLeft = new Vector2(o + s * o / h, h);  // shadow's left edge where it leaves the gold
        return new[]
        {
            ("PanelShadowRight", new[] { topRight, new Vector2(w + o, o), g2 + so, g2 }),
            ("PanelShadowBottom", new[] { bottomLeft, g2, g2 + so, new Vector2(o, h + o) }),
        };
    }

    // The two corners where the triangle meets the panel, level with a row (stage pixels).
    // They sit exactly on the panel's left edge, so a see-through triangle and panel join
    // without overlapping (no darker seam).
    public static (Vector2, Vector2) TriangleBase(float panelY)
    {
        float EdgeX(float y) => PanelSize.x * PanelSlant * (1f - y / PanelSize.y);
        float y1 = panelY - TriangleHalfWidth, y2 = panelY + TriangleHalfWidth;
        return (PanelToStage(new Vector2(EdgeX(y1), y1)), PanelToStage(new Vector2(EdgeX(y2), y2)));
    }

    // A point inside the tilted panel -> stage pixels
    public static Vector2 PanelToStage(Vector2 p)
    {
        float a = -PanelTilt * Mathf.Deg2Rad;   // tilted up to the right (y-down coordinates)
        Vector2 c = PanelSize / 2f;
        Vector2 d = p - c;
        return PanelPos + c + new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a));
    }

    bool TryGetHeroStagePoint(out Vector2 stagePoint)
    {
        stagePoint = default;
        var cam = Camera.main;
        if (hero == null || cam == null || !TryWorldToStage(cam, TorsoPosition(hero), out stagePoint)) return false;
        stagePoint += new Vector2(pointOffset.x, -pointOffset.y);
        return true;
    }

    readonly Dictionary<BaseHero, Renderer[]> rendererCache = new Dictionary<BaseHero, Renderer[]>();

    // Where the triangle points: the middle of the hero's body (halfway between chest and hips)
    Vector3 TorsoPosition(BaseHero h)
    {
        var anim = h.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            var chest = anim.GetBoneTransform(HumanBodyBones.UpperChest)
                     ?? anim.GetBoneTransform(HumanBodyBones.Chest)
                     ?? anim.GetBoneTransform(HumanBodyBones.Spine);
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (chest != null && hips != null) return (chest.position + hips.position) * 0.5f;
            if (chest != null) return chest.position;
        }
        if (!rendererCache.TryGetValue(h, out var renderers) || renderers == null)
            rendererCache[h] = renderers = h.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return h.transform.position + Vector3.up * 1.2f;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.min.y + b.size.y * 0.55f, b.center.z);   // middle of the body
    }

    void BuildPartyCardsIfNeeded()
    {
        var heroes = BattleManager.Instance != null ? BattleManager.Instance.heroes : new List<BaseHero>();
        if (cards.Count == heroes.Count && cards.Select(c => c.hero).SequenceEqual(heroes)) return;

        var old = new List<GameObject>();
        foreach (Transform child in partyRoot) old.Add(child.gameObject);
        foreach (var go in old) DestroyGameObject(go);
        cards.Clear();

        const float cardW = 350f, cardH = 48f, gap = 10f;
        float top = StageH - 28f - (heroes.Count * cardH + (heroes.Count - 1) * gap);
        for (int i = 0; i < heroes.Count; i++)
        {
            var card = new PartyCard { hero = heroes[i], barWidth = 120f };
            var root = NewRect("Card " + heroes[i].combatantName, partyRoot);
            Place(root, 30f, top + i * (cardH + gap), cardW, cardH);
            NewPolygon("Bg", root, 0, 0, cardW, cardH, new Color(Ink.r, Ink.g, Ink.b, 0.9f)).SetSkewedRect(12);
            card.stripe = NewPolygon("Stripe", root, 0, 0, 6, cardH, Gold);
            card.stripe.SetSkewedRect(12);
            card.name = NewText("Name", root, 22, 0, 140, cardH, BattleMenuFonts.Anton, 24, Bone, TextAlignmentOptions.MidlineLeft);
            card.name.text = heroes[i].combatantName.ToUpper();

            NewPolygon("HpBg", root, 168, 13, card.barWidth, 8, new Color(Bone.r, Bone.g, Bone.b, 0.18f)).SetSkewedRect(20);
            card.hpFill = NewPolygon("HpFill", root, 168, 13, card.barWidth, 8, Bone);
            card.hpRect = card.hpFill.rectTransform;
            NewPolygon("MpBg", root, 168, 27, card.barWidth, 8, new Color(Bone.r, Bone.g, Bone.b, 0.18f)).SetSkewedRect(20);
            card.mpFill = NewPolygon("MpFill", root, 168, 27, card.barWidth, 8, Mana);
            card.mpRect = card.mpFill.rectTransform;

            card.numbers = NewText("Numbers", root, 290, 4, 50, 40, BattleMenuFonts.BarlowBold, 15, Bone, TextAlignmentOptions.MidlineRight);
            cards.Add(card);
        }
        UpdatePartyCards();
    }

    void UpdatePartyCards()
    {
        foreach (var c in cards)
        {
            if (c.hero == null) continue;
            float hp = c.hero.maxHP > 0 ? Mathf.Clamp01(c.hero.currHP / c.hero.maxHP) : 0f;
            float mp = c.hero.maxMP > 0 ? Mathf.Clamp01(c.hero.currMP / c.hero.maxMP) : 0f;
            SetBar(c.hpFill, c.hpRect, 168, 13, c.barWidth * hp);
            SetBar(c.mpFill, c.mpRect, 168, 27, c.barWidth * mp);
            c.hpFill.color = hp < 0.25f ? LowHP : Bone;
            c.stripe.color = c.hero == hero ? Gold : new Color(Bone.r, Bone.g, Bone.b, 0.25f);
            c.name.color = c.hero.IsAlive ? Bone : new Color(Bone.r, Bone.g, Bone.b, 0.35f);
            c.numbers.text = $"{(int)c.hero.currHP}\n{(int)c.hero.currMP}";
        }
    }

    static void SetBar(UIPolygon fill, RectTransform rt, float x, float y, float width)
    {
        if (Mathf.Abs(rt.sizeDelta.x - width) < 0.01f && fill.Points.Count > 0) return;   // unchanged and already drawn
        Place(rt, x, y, Mathf.Max(0.001f, width), 8);
        fill.SetSkewedRect(20);
    }

    // =====================================================================
    // Animation (play mode only; edit-mode tests just see the final state)
    // =====================================================================

    IEnumerator PopIn(RectTransform rt, float duration)
    {
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.15f, 1f, BackOut(t / duration));
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    IEnumerator SlideIn(Row row, float delay)
    {
        var rt = row.rt;
        Vector2 end = rt.anchoredPosition;
        row.group.alpha = 0f;
        rt.anchoredPosition = end + new Vector2(-50f, 0f);
        for (float t = 0; t < delay; t += Time.unscaledDeltaTime) yield return null;
        const float duration = 0.18f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            if (rt == null) yield break;
            float k = BackOut(t / duration);
            rt.anchoredPosition = Vector2.LerpUnclamped(end + new Vector2(-50f, 0f), end, k);
            row.group.alpha = Mathf.Clamp01(t / duration * 1.5f);
            yield return null;
        }
        if (rt == null) yield break;
        rt.anchoredPosition = end;
        row.group.alpha = 1f;
    }

    static float BackOut(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        const float s = 1.70158f;
        return t * t * ((s + 1f) * t + s) + 1f;
    }

    // =====================================================================
    // Small UI helpers
    // =====================================================================

    static Vector2 V(float x, float y) => new Vector2(x, y);

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }

    static RectTransform NewRect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    // Position a rect by its top-left corner in its parent's top-left, y-down space
    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, -y);
    }

    UITriangle NewTriangle(string name, Color color)
    {
        var rt = NewRect(name, menuRoot);
        Place(rt, 0, 0, StageW, StageH);
        var t = rt.gameObject.AddComponent<UITriangle>();
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    static UIPolygon NewPolygon(string name, RectTransform parent, float x, float y, float w, float h, Color color)
    {
        var rt = NewRect(name, parent);
        Place(rt, x, y, w, h);
        var poly = rt.gameObject.AddComponent<UIPolygon>();
        poly.color = color;
        poly.raycastTarget = false;
        return poly;
    }

    static TextMeshProUGUI NewText(string name, RectTransform parent, float x, float y, float w, float h,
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

    static void DestroyGameObject(GameObject go)
    {
        if (go == null) return;
        if (Application.isPlaying) Destroy(go);
        else DestroyImmediate(go);
    }
}

// Lets the mouse and the Cancel button (Esc, controller back) drive a menu row
public class StyledMenuRow : MonoBehaviour, IPointerEnterHandler, ICancelHandler
{
    public StyledBattleMenu menu;
    public int index;

    public void OnPointerEnter(PointerEventData eventData) => menu?.Select(index);
    public void OnCancel(BaseEventData eventData) => menu?.Back();
}

// The menu's fonts, loaded from Resources/Fonts/BattleMenu and turned into TextMeshPro fonts at runtime.
// Falls back to TextMeshPro's default font if a file is missing.
public static class BattleMenuFonts
{
    static TMP_FontAsset anton, barlowSemiBold, barlowBold, barlowExtraBoldItalic;

    public static TMP_FontAsset Anton => anton ??= Load("Anton-Regular");
    public static TMP_FontAsset BarlowSemiBold => barlowSemiBold ??= Load("BarlowCondensed-SemiBold");
    public static TMP_FontAsset BarlowBold => barlowBold ??= Load("BarlowCondensed-Bold");
    public static TMP_FontAsset BarlowExtraBoldItalic => barlowExtraBoldItalic ??= Load("BarlowCondensed-ExtraBoldItalic");

    static TMP_FontAsset Load(string file)
    {
        var font = Resources.Load<Font>("Fonts/BattleMenu/" + file);
        if (font == null)
        {
            Debug.LogWarning($"[BattleMenuFonts] Missing font Resources/Fonts/BattleMenu/{file}; using the default font.");
            return TMP_Settings.defaultFontAsset;
        }
        var asset = TMP_FontAsset.CreateFontAsset(font);
        if (asset != null) asset.name = file;
        return asset != null ? asset : TMP_Settings.defaultFontAsset;
    }
}
