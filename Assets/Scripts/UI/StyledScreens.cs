using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// The decorations and menus for each full screen, built on StyledMenuScreen:
// the title logo, the pause title + party cards, and the victory / game over / game clear screens.
public static class StyledScreens
{
    static Color Gold => StyledBattleMenu.Gold;
    static Color Ink => StyledBattleMenu.Ink;
    static Color Bone => StyledBattleMenu.Bone;
    static Color Red => StyledBattleMenu.LowHP;
    static Color Mana => StyledBattleMenu.Mana;

    // ---------------------------------------------------------------- title

    public static void TitleLogo(StyledMenuScreen s)
    {
        s.ClearDecor();
        var logo = StyledMenuScreen.NewRect("Logo", s.Decor);
        StyledMenuScreen.Place(logo, 60, 150, 620, 330);
        logo.localEulerAngles = new Vector3(0, 0, 6f);
        StyledMenuScreen.BigTitle(logo, "Boss", "BOSS", 0, 0, 600, 170, 170, Bone, 0f, 8f);
        // QUEST on a solid gold slanted tab
        var tab = StyledMenuScreen.NewRect("QuestTab", logo);
        StyledMenuScreen.Place(tab, 70, 172, 470, 128);
        StyledMenuScreen.NewPolygon("TabShadow", tab, 12, 12, 470, 128, Ink).SetSkewedRect(14);
        StyledMenuScreen.NewPolygon("Tab", tab, 0, 0, 470, 128, Gold).SetSkewedRect(14);
        var quest = StyledMenuScreen.NewText("Quest", tab, 0, 0, 470, 128, BattleMenuFonts.Anton, 118, Ink, TextAlignmentOptions.Center);
        quest.text = "QUEST";
        quest.characterSpacing = 6;
    }

    // ---------------------------------------------------------------- pause

    public static void PauseDecor(StyledMenuScreen s, IList<HeroData> party)
    {
        s.ClearDecor();
        s.SetDim(0.55f);
        StyledMenuScreen.BigTitle(s.Decor, "Paused", "PAUSED", 60, 70, 600, 150, 140, Bone, 6f, 8f);
        float y = 720 - 40 - (party?.Count ?? 0) * 66f;
        if (party == null) return;
        foreach (var h in party)
        {
            PartyCard(s.Decor, h, 40, y);
            y += 66f;
        }
    }

    static void PartyCard(RectTransform parent, HeroData h, float x, float y)
    {
        const float w = 420f, hgt = 56f, barW = 150f;
        var card = StyledMenuScreen.NewRect("Card " + h.heroName, parent);
        StyledMenuScreen.Place(card, x, y, w, hgt);
        StyledMenuScreen.NewPolygon("Bg", card, 0, 0, w, hgt, StyledMenuScreen.WithAlpha(Ink, 0.9f)).SetSkewedRect(12);
        StyledMenuScreen.NewPolygon("Stripe", card, 0, 0, 7, hgt, Gold).SetSkewedRect(12);
        var name = StyledMenuScreen.NewText("Name", card, 22, 0, 160, hgt, BattleMenuFonts.Anton, 26, Bone, TextAlignmentOptions.MidlineLeft);
        name.text = (h.heroName ?? "").ToUpperInvariant();
        var lv = StyledMenuScreen.NewText("Level", card, 150, 0, 70, hgt, BattleMenuFonts.Anton, 22, Gold, TextAlignmentOptions.MidlineLeft);
        lv.text = "LV " + h.level;
        Bar(card, "Hp", 225, 15, barW, h.maxHP > 0 ? h.currHP / h.maxHP : 0f, Bone);
        Bar(card, "Mp", 225, 31, barW, h.maxMP > 0 ? h.currMP / h.maxMP : 0f, Mana);
        float numsX = 225 + barW + 4;   // right of the bars, inside the card
        var nums = StyledMenuScreen.NewText("Numbers", card, numsX, 6, w - numsX - 12, 44, BattleMenuFonts.BarlowBold, 15, Bone, TextAlignmentOptions.TopRight);
        nums.text = $"{Mathf.CeilToInt(h.currHP)}\n{Mathf.CeilToInt(h.currMP)}";
        nums.lineSpacing = -12;
    }

    static void Bar(RectTransform card, string name, float x, float y, float w, float fraction, Color color)
    {
        StyledMenuScreen.NewPolygon(name + "Bg", card, x, y, w, 9, StyledMenuScreen.WithAlpha(Bone, 0.18f)).SetSkewedRect(20);
        float fw = Mathf.Max(1f, w * Mathf.Clamp01(fraction));
        StyledMenuScreen.NewPolygon(name + "Fill", card, x, y, fw, 9, color).SetSkewedRect(20);
    }

    // ---------------------------------------------------------------- results

    // A full-width slanted colour band with big text punched across it
    static RectTransform Banner(StyledMenuScreen s, string text, Color band, Color textColor, float textSize = 150f)
    {
        var root = StyledMenuScreen.NewRect("Banner", s.Decor);
        StyledMenuScreen.Place(root, -200, 90, 1680, 190);
        root.localEulerAngles = new Vector3(0, 0, 6f);
        StyledMenuScreen.NewPolygon("BandShadow", root, 0, 14, 1680, 190, Ink)
            .SetNormalizedPoints(new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        StyledMenuScreen.NewPolygon("Band", root, 0, 0, 1680, 190, band)
            .SetNormalizedPoints(new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        var t = StyledMenuScreen.NewText("Text", root, 270, 0, 1300, 190, BattleMenuFonts.Anton, textSize, textColor, TextAlignmentOptions.MidlineLeft);
        t.text = text;
        t.characterSpacing = 6;
        if (Application.isPlaying) s.StartCoroutine(SweepIn(root));
        return root;
    }

    // Ink strips under the banner, each sliding in a beat after the last
    static void Lines(StyledMenuScreen s, IList<(string label, string value, Color color)> lines, float top = 330f)
    {
        float y = top;
        for (int i = 0; i < lines.Count; i++)
        {
            var (label, value, color) = lines[i];
            var strip = StyledMenuScreen.NewRect("Line " + i, s.Decor);
            StyledMenuScreen.Place(strip, 70 + i * 14, y, 560, 56);
            strip.localEulerAngles = new Vector3(0, 0, 6f);
            StyledMenuScreen.NewPolygon("Bg", strip, 0, 0, 560, 56, StyledMenuScreen.WithAlpha(Ink, 0.92f)).SetSkewedRect(14);
            StyledMenuScreen.NewPolygon("Stripe", strip, 0, 0, 8, 56, color).SetSkewedRect(14);
            if (string.IsNullOrEmpty(value))
            {
                var only = StyledMenuScreen.NewText("Text", strip, 28, 0, 510, 56, BattleMenuFonts.BarlowBold, 26, color, TextAlignmentOptions.MidlineLeft);
                only.text = label;
            }
            else
            {
                var l = StyledMenuScreen.NewText("Label", strip, 28, 0, 250, 56, BattleMenuFonts.Anton, 28, color, TextAlignmentOptions.MidlineLeft);
                l.text = label;
                l.characterSpacing = 4;
                var v = StyledMenuScreen.NewText("Value", strip, 250, 0, 280, 56, BattleMenuFonts.Anton, 36, Bone, TextAlignmentOptions.MidlineRight);
                v.text = value;
            }
            if (Application.isPlaying) s.StartCoroutine(SlideIn(strip, 0.35f + i * 0.12f));
            y += 66f;
        }
    }

    public static void Victory(StyledMenuScreen s, int exp, int gold, IList<string> levelUps, Action onContinue)
    {
        s.ClearDecor();
        s.SetDim(0f);
        Banner(s, "VICTORY!", Gold, Ink);
        var lines = new List<(string, string, Color)> { ("EXP", "+" + exp, Gold), ("GOLD", "+" + gold, Gold) };
        if (levelUps != null) foreach (var l in levelUps) lines.Add((l, "", Bone));
        Lines(s, lines);
        s.panelPos = new Vector2(760, 470);
        s.panelWidth = 420f;
        s.ShowMenu("SPOILS", new List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "CONTINUE", description = "Back to the world.",
                                        onSubmit = () => { s.Locked = true; onContinue?.Invoke(); } },
        }, null);
    }

    public static void GameOver(StyledMenuScreen s, Action onReturn)
    {
        s.ClearDecor();
        s.SetDim(0f);
        Banner(s, "DEFEATED", Red, Bone);
        Lines(s, new List<(string, string, Color)> { ("The party has fallen...", "", Bone) });
        s.panelPos = new Vector2(760, 470);
        s.panelWidth = 420f;
        s.ShowMenu("GAME OVER", new List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "TITLE SCREEN", description = "Load a save to try again.",
                                        onSubmit = () => { s.Locked = true; onReturn?.Invoke(); } },
        }, null);
    }

    public static void GameClear(StyledMenuScreen s, int partyLevel, Action onMainMenu)
    {
        s.ClearDecor();
        s.SetDim(0f);
        Banner(s, "THE OVERLORD HAS FALLEN", Gold, Ink, 96f);
        Lines(s, new List<(string, string, Color)>
        {
            ("PARTY LEVEL", partyLevel.ToString(), Gold),
            ("Your divine powers are restored.", "", Bone),
            ("The world is saved.", "", Bone),
        });
        s.panelPos = new Vector2(760, 470);
        s.panelWidth = 420f;
        s.ShowMenu("THE END", new List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "MAIN MENU", description = "Thanks for playing!",
                                        onSubmit = () => { s.Locked = true; onMainMenu?.Invoke(); } },
        }, null);
    }

    // ---------------------------------------------------------------- boss door

    // "Are you ready?" before the final boss: the boss's name, recommended vs your level,
    // and CHALLENGE / NOT YET. Starts on NOT YET when the party is under-levelled.
    public static void BossConfirm(StyledMenuScreen s, string bossName, int recommended, int yours,
                                   Action onChallenge, Action onNotYet)
    {
        s.ClearDecor();
        s.SetDim(0.5f);
        var tag = StyledMenuScreen.NewRect("FinalBattleTag", s.Decor);
        StyledMenuScreen.Place(tag, 76, 118, 250, 44);
        tag.localEulerAngles = new Vector3(0, 0, 6f);
        StyledMenuScreen.NewPolygon("Bg", tag, 0, 0, 250, 44, Red).SetSkewedRect(14);
        var tagText = StyledMenuScreen.NewText("Text", tag, 0, 0, 250, 44, BattleMenuFonts.Anton, 26, Bone, TextAlignmentOptions.Center);
        tagText.text = "FINAL BATTLE";
        tagText.characterSpacing = 6;
        StyledMenuScreen.BigTitle(s.Decor, "BossName", bossName.ToUpperInvariant(), 60, 150, 640, 150, 118, Bone, 6f, 8f);

        bool ready = yours >= recommended;
        Lines(s, new List<(string, string, Color)>
        {
            ("RECOMMENDED", "LV " + recommended, Gold),
            ("YOUR PARTY", "LV " + yours, ready ? Gold : Red),
            (ready ? "Once you enter, there is no return." : "You may not be ready. There is no return.", "", ready ? Bone : Red),
        }, 320f);

        s.panelPos = new Vector2(760, 300);
        s.panelWidth = 440f;
        s.ShowMenu("ARE YOU READY?", new List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "CHALLENGE", description = $"Face {bossName}. There is no turning back.",
                                        onSubmit = () => { s.Locked = true; onChallenge?.Invoke(); } },
            new StyledMenuScreen.Item { label = "NOT YET", description = "Step away and prepare.",
                                        onSubmit = () => onNotYet?.Invoke() },
        }, null, ready ? 0 : 1);
    }

    // ---------------------------------------------------------------- animation

    static IEnumerator SweepIn(RectTransform rt)
    {
        Vector2 end = rt.anchoredPosition;
        Vector2 start = end + new Vector2(-1400f, 0f);
        const float duration = 0.35f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            if (rt == null) yield break;
            rt.anchoredPosition = Vector2.LerpUnclamped(start, end, StyledMenuScreen.BackOut(t / duration));
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = end;
    }

    static IEnumerator SlideIn(RectTransform rt, float delay)
    {
        var group = rt.gameObject.AddComponent<CanvasGroup>();
        Vector2 end = rt.anchoredPosition;
        group.alpha = 0f;
        rt.anchoredPosition = end + new Vector2(-60f, 0f);
        for (float t = 0; t < delay; t += Time.unscaledDeltaTime) yield return null;
        const float duration = 0.2f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            if (rt == null) yield break;
            rt.anchoredPosition = Vector2.LerpUnclamped(end + new Vector2(-60f, 0f), end, StyledMenuScreen.BackOut(t / duration));
            group.alpha = Mathf.Clamp01(t / duration * 1.5f);
            yield return null;
        }
        if (rt == null) yield break;
        rt.anchoredPosition = end;
        group.alpha = 1f;
    }
}
