using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StyledHUDTests
{
    readonly List<GameObject> created = new List<GameObject>();
    StyledHUD hud;

    [SetUp]
    public void SetUp()
    {
        BattleData.heroStats.Clear();
        BattleData.heroStats.Add(new HeroData { heroName = "Malzino", level = 2, currHP = 100, maxHP = 100, currMP = 60, maxMP = 60, experience = 32, expToNextLevel = 45 });
        BattleData.heroStats.Add(new HeroData { heroName = "SlimeKiller", level = 2, currHP = 20, maxHP = 100, currMP = 30, maxMP = 60 });
        hud = StyledHUD.Create();
        created.Add(hud.gameObject);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        if (StyledHUD.Instance != null) Object.DestroyImmediate(StyledHUD.Instance.gameObject);
        BattleData.heroStats.Clear();
    }

    [Test]
    public void PartyCards_ShowEachHero()
    {
        Assert.AreEqual(2, hud.CardCount);
        Assert.AreEqual("MALZINO", hud.CardName(0));
        Assert.AreEqual("SLIMEKILLER", hud.CardName(1));
        Assert.AreEqual("LV 2", hud.CardLevel(0));
        Assert.AreEqual("100\n60", hud.CardNumbers(0));
        Assert.AreEqual(130f, hud.HpFillWidth(0), 0.01f, "full HP = full bar");
        Assert.AreEqual(26f, hud.HpFillWidth(1), 0.01f, "20% HP = a fifth of the bar");
    }

    [Test]
    public void PartyCards_NumbersFitInsideTheCard()
    {
        var card = hud.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Card 0");
        var numbers = card.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Numbers").rectTransform;
        var hpBg = card.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "HpBg");
        float left = numbers.anchoredPosition.x, right = left + numbers.sizeDelta.x;
        Assert.Greater(numbers.sizeDelta.x, 30f, "room for three digits");
        Assert.GreaterOrEqual(left, hpBg.anchoredPosition.x + hpBg.sizeDelta.x, "right of the bars");
        Assert.LessOrEqual(right, card.sizeDelta.x, "inside the card");
    }

    [Test]
    public void PartyCards_LowHpTurnsRed_AndUpdatesLive()
    {
        Assert.AreEqual(StyledBattleMenu.LowHP, hud.HpColor(1), "20% HP is low");
        Assert.AreEqual(StyledBattleMenu.Bone, hud.HpColor(0));

        BattleData.heroStats[1].currHP = 100;   // healed
        hud.Refresh();
        Assert.AreEqual(StyledBattleMenu.Bone, hud.HpColor(1));
        Assert.AreEqual(130f, hud.HpFillWidth(1), 0.01f);
    }

    [Test]
    public void PartyCards_FollowThePartySize()
    {
        BattleData.heroStats.Add(new HeroData { heroName = "Third", level = 1, currHP = 1, maxHP = 1 });
        hud.Refresh();
        Assert.AreEqual(3, hud.CardCount);
        Assert.AreEqual("THIRD", hud.CardName(2));
    }

    [Test]
    public void ExpStrip_ShowsLeaderLevelAndWhatsLeft()
    {
        Assert.AreEqual("LV 2", hud.ExpLevelText);
        Assert.AreEqual("13 TO NEXT", hud.ExpToNextText);
        Assert.AreEqual(170f * 32f / 45f, hud.ExpFillWidth, 0.01f);
    }

    [Test]
    public void Prompt_NewestRequestWins_AndClearingFallsBack()
    {
        object heal = new object(), door = new object();
        Assert.IsFalse(hud.PromptShowing);

        hud.SetPrompt(heal, "E", "FULLY RECOVER");
        Assert.IsTrue(hud.PromptShowing);
        Assert.AreEqual("E", hud.PromptKey);
        Assert.AreEqual("FULLY RECOVER", hud.PromptText);

        hud.SetPrompt(door, "E", "CHALLENGE WRECKTRIX");
        Assert.AreEqual("CHALLENGE WRECKTRIX", hud.PromptText);

        hud.ClearPrompt(door);
        Assert.AreEqual("FULLY RECOVER", hud.PromptText, "back to the heal prompt");
        hud.ClearPrompt(heal);
        Assert.IsFalse(hud.PromptShowing);
    }

    [Test]
    public void Flash_ShowsAGoldMessageWithoutAKey()
    {
        hud.SetPrompt(this, "E", "FULLY RECOVER");
        hud.Flash("PARTY FULLY RESTORED!");
        Assert.AreEqual("PARTY FULLY RESTORED!", hud.PromptText);
        Assert.AreEqual("", hud.PromptKey);
    }

    [Test]
    public void OverworldHUD_HidesTheOldBars()
    {
        var hudRoot = new GameObject("HUD"); created.Add(hudRoot);
        var entryRoot = new GameObject("Hero1Entry"); created.Add(entryRoot);
        entryRoot.transform.SetParent(hudRoot.transform);
        var slider = new GameObject("HPBarCollapsed", typeof(RectTransform)).AddComponent<Slider>();
        slider.transform.SetParent(entryRoot.transform);
        var old = hudRoot.AddComponent<OverworldHUD>();
        old.entries = new List<OverworldHUD.HeroHUDEntry> { new OverworldHUD.HeroHUDEntry { hpBarCollapsed = slider } };

        old.HideOldHUD();

        Assert.IsFalse(entryRoot.activeSelf, "the old entry is hidden");
        Assert.IsTrue(hudRoot.activeSelf, "but not the HUD object itself");
    }

    [Test]
    public void XPDisplay_HidesItsLineWhenTheStyledHUDIsUp()
    {
        var go = new GameObject("XP"); created.Add(go);
        var textGo = new GameObject("XPText", typeof(RectTransform)); created.Add(textGo);
        var xp = go.AddComponent<XPDisplayUI>();
        xp.xpText = textGo.AddComponent<TextMeshProUGUI>();

        typeof(XPDisplayUI).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(xp, null);

        Assert.IsFalse(textGo.activeSelf);
    }
}
