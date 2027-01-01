using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StyledScreensTests
{
    readonly List<GameObject> created = new List<GameObject>();
    StyledMenuScreen screen;

    [SetUp]
    public void SetUp()
    {
        screen = StyledMenuScreen.Create("TestScreen", 0);
        created.Add(screen.gameObject);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        foreach (var s in Object.FindObjectsByType<StyledMenuScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(s.gameObject);
        BattleData.heroStats.Clear();
        Time.timeScale = 1f;
    }

    static StyledMenuScreen.Item I(string label, System.Action submit = null, bool enabled = true, string description = "")
        => new StyledMenuScreen.Item { label = label, onSubmit = submit, enabled = enabled, description = description };

    static string Labels(StyledMenuScreen s) => string.Join(",", s.Items.Select(i => i.label));

    // ---------- the shared menu ----------

    [Test]
    public void Menu_ShowsItems_HeaderAndDescription()
    {
        screen.ShowMenu("MAIN MENU", new List<StyledMenuScreen.Item> { I("ONE", description: "first"), I("TWO", description: "second") }, null);

        Assert.IsTrue(screen.IsOpen);
        Assert.AreEqual("MAIN MENU", screen.Header);
        Assert.AreEqual("ONE,TWO", Labels(screen));
        Assert.AreEqual("first", screen.Description);
        screen.Select(1);
        Assert.AreEqual("second", screen.Description, "description follows the selection");
        Assert.AreEqual("ENTER  SELECT", screen.Hint, "no back hint when there's nothing to go back to");
    }

    [Test]
    public void Menu_SubmitRunsTheChoice_ButNotWhenDisabledOrLocked()
    {
        int a = 0, b = 0;
        screen.ShowMenu("X", new List<StyledMenuScreen.Item> { I("A", () => a++), I("B", () => b++, enabled: false) }, null);

        screen.Submit(0);
        screen.Submit(1);
        Assert.AreEqual(1, a);
        Assert.AreEqual(0, b, "greyed-out options do nothing");

        screen.Locked = true;
        screen.Submit(0);
        Assert.AreEqual(1, a, "locked while a scene loads: no double choices");
    }

    [Test]
    public void Menu_BackRunsTheBackAction()
    {
        int back = 0;
        screen.ShowMenu("X", new List<StyledMenuScreen.Item> { I("A") }, () => back++);
        screen.Back();
        Assert.AreEqual(1, back);
        StringAssert.Contains("ESC  BACK", screen.Hint);
    }

    [Test]
    public void Menu_SliderSnapsClampsAndReports()
    {
        float reported = -1f;
        screen.ShowMenu("SETTINGS", new List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "MUSIC", isSlider = true, value = 0.5f, onValueChanged = v => reported = v },
        }, null);

        Assert.AreEqual("50%", screen.Items[0].detail);
        screen.Adjust(0, 0.1f);
        Assert.AreEqual(0.6f, reported, 0.001f);
        Assert.AreEqual("60%", screen.Items[0].detail);
        screen.Adjust(0, 5f);
        Assert.AreEqual(1f, reported, 0.001f, "can't go past 100%");
        screen.SetSliderValue(0, 0.333f);
        Assert.AreEqual(0.35f, reported, 0.001f, "snaps to 5% steps");

        int submits = 0;
        screen.Items[0].onSubmit = () => submits++;
        screen.Submit(0);
        Assert.AreEqual(0, submits, "a slider isn't 'pressed'");
    }

    [Test]
    public void Menu_GoldPanelIsSeeThrough_LikeTheBattleMenu()
    {
        screen.ShowMenu("X", new List<StyledMenuScreen.Item> { I("A") }, null);
        Assert.AreEqual(0.65f, screen.PanelFill.color.a, 0.001f);
        screen.PanelOpacity = 0.9f;
        Assert.AreEqual(0.9f, screen.PanelFill.color.a, 0.001f);
        foreach (var t in screen.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name == "HeaderText" || t.name == "Label"))
            Assert.AreEqual(1f, t.color.a, 0.001f, "text stays solid");
    }

    [Test]
    public void Menu_ToastShowsAMessage()
    {
        screen.Toast("GAME SAVED!");
        Assert.IsTrue(screen.ToastShowing);
        Assert.AreEqual("GAME SAVED!", screen.ToastText);
    }

    // ---------- title screen ----------

    MainMenuUI MakeTitle(params int[] savedSlots)
    {
        var go = new GameObject("MainMenuUI"); created.Add(go);
        var ui = go.AddComponent<MainMenuUI>();
        ui.mainPanel = new GameObject("MainPanel"); created.Add(ui.mainPanel);
        ui.saveSlotPanel = new GameObject("SaveSlotPanel"); created.Add(ui.saveSlotPanel);
        ui.settingsPanel = new GameObject("SettingsPanel"); created.Add(ui.settingsPanel);
        var fade = new GameObject("Fade", typeof(RectTransform)); created.Add(fade);
        ui.fadeImage = fade.AddComponent<Image>();
        ui.slotExists = i => savedSlots.Contains(i);
        ui.loadSlot = i => new SaveData
        {
            saveDateTime = "29/12 22:10",
            heroes = new List<HeroSaveData> { new HeroSaveData { level = 4 } },
        };
        ui.EnsureStyled();
        ui.OnSaveSlotBackPressed();   // shows the main menu
        return ui;
    }

    [Test]
    public void Title_MainMenu_ContinueGreyedOutWithNoSaves()
    {
        var ui = MakeTitle();
        var s = ui.StyledScreen;
        Assert.AreEqual("NEW GAME,CONTINUE,SETTINGS,QUIT", Labels(s));
        Assert.IsFalse(s.Items[1].enabled);
        Assert.AreEqual(0, s.SelectedIndex, "starts on New Game");
        Assert.IsTrue(s.AllText().Contains("QUEST"), "the logo is there");
        Assert.IsFalse(ui.mainPanel.activeSelf, "old panel hidden");
        Assert.IsFalse(ui.fadeImage.raycastTarget, "the fade doesn't block clicks");
    }

    [Test]
    public void Title_MainMenu_StartsOnContinueWhenThereIsASave()
    {
        var s = MakeTitle(1).StyledScreen;
        Assert.IsTrue(s.Items[1].enabled);
        Assert.AreEqual(1, s.SelectedIndex);
    }

    [Test]
    public void Title_Continue_OnlySavedSlotsCanBePicked()
    {
        var ui = MakeTitle(1);
        var s = ui.StyledScreen;
        s.Submit(1);   // CONTINUE

        Assert.AreEqual("CONTINUE", s.Header);
        Assert.AreEqual("SLOT 1,SLOT 2,SLOT 3,BACK", Labels(s));
        Assert.IsFalse(s.Items[0].enabled);
        Assert.IsTrue(s.Items[1].enabled);
        Assert.IsFalse(s.Items[2].enabled);
        Assert.AreEqual("EMPTY", s.Items[0].detail);
        StringAssert.Contains("LV 4", s.Items[1].detail);
        Assert.AreEqual(1, s.SelectedIndex, "starts on the first save");

        s.Back();
        Assert.AreEqual("MAIN MENU", s.Header);
    }

    [Test]
    public void Title_NewGame_WarnsBeforeReplacingASave()
    {
        var s = MakeTitle(0).StyledScreen;
        s.Submit(0);   // NEW GAME

        Assert.AreEqual("NEW GAME", s.Header);
        Assert.IsTrue(s.Items.Take(3).All(i => i.enabled), "any slot can start a new game");
        StringAssert.Contains("replaces the save", s.Items[0].description);
        StringAssert.Contains("empty slot", s.Items[1].description);
    }

    [Test]
    public void Title_Settings_HasAVolumeSlider()
    {
        var s = MakeTitle().StyledScreen;
        s.Submit(2);   // SETTINGS
        Assert.AreEqual("SETTINGS", s.Header);
        Assert.IsTrue(s.Items[0].isSlider);
        s.Submit(1);   // BACK
        Assert.AreEqual("MAIN MENU", s.Header);
    }

    // ---------- pause ----------

    PauseMenu MakePause()
    {
        var go = new GameObject("PauseMenu"); created.Add(go);
        go.SetActive(false);
        var pm = go.AddComponent<PauseMenu>();
        pm.pausePanel = new GameObject("PausePanel"); created.Add(pm.pausePanel);
        pm.settingsPanel = new GameObject("SettingsPanel"); created.Add(pm.settingsPanel);
        pm.EnsureStyled();
        return pm;
    }

    [Test]
    public void Pause_ShowsMenuPartyAndResumes()
    {
        BattleData.heroStats.Add(new HeroData { heroName = "Malzino", level = 3, currHP = 50, maxHP = 100, currMP = 20, maxMP = 60 });
        var pm = MakePause();

        pm.TogglePause();
        var s = pm.StyledScreen;
        Assert.IsTrue(pm.IsPaused);
        Assert.AreEqual(0f, Time.timeScale);
        Assert.AreEqual("RESUME,SAVE GAME,SETTINGS,MAIN MENU,QUIT", Labels(s));
        Assert.IsTrue(s.AllText().Contains("PAUSED"));
        Assert.IsTrue(s.AllText().Contains("MALZINO"), "party card");
        Assert.IsTrue(s.AllText().Contains("LV 3"));
        Assert.Greater(s.DimAlpha, 0.3f, "the world is dimmed");

        s.Submit(0);   // RESUME
        Assert.IsFalse(pm.IsPaused);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.IsFalse(s.gameObject.activeSelf);
    }

    [Test]
    public void Pause_SaveWithNoSlot_ShowsAToast()
    {
        var pm = MakePause();
        pm.TogglePause();
        if (GameManager.Instance != null) Assert.Ignore("a GameManager is loaded");

        pm.StyledScreen.Submit(1);   // SAVE GAME
        Assert.AreEqual("NO ACTIVE SAVE SLOT!", pm.StyledScreen.ToastText);
        pm.OnResumePressed();
    }

    [Test]
    public void Pause_SettingsAndBack()
    {
        var pm = MakePause();
        pm.TogglePause();
        var s = pm.StyledScreen;
        s.Submit(2);   // SETTINGS
        Assert.AreEqual("SETTINGS", s.Header);
        s.Submit(1);   // BACK
        Assert.AreEqual("PAUSED", s.Header);
        pm.OnResumePressed();
    }

    // ---------- results ----------

    [Test]
    public void Victory_ShowsRewardsLevelUpsAndContinues()
    {
        int continued = 0;
        StyledScreens.Victory(screen, 120, 45, new List<string> { "Malzino reached level 3!" }, () => continued++);

        var text = screen.AllText();
        Assert.IsTrue(text.Contains("VICTORY!"));
        Assert.IsTrue(text.Contains("+120"));
        Assert.IsTrue(text.Contains("+45"));
        Assert.IsTrue(text.Contains("Malzino reached level 3!"));
        Assert.AreEqual("CONTINUE", Labels(screen));

        screen.Submit(0);
        screen.Submit(0);
        Assert.AreEqual(1, continued, "continue only fires once");
    }

    [Test]
    public void GameOver_ShowsDefeatedAndReturns()
    {
        int back = 0;
        StyledScreens.GameOver(screen, () => back++);
        Assert.IsTrue(screen.AllText().Contains("DEFEATED"));
        Assert.AreEqual("TITLE SCREEN", Labels(screen));
        screen.Submit(0);
        Assert.AreEqual(1, back);
    }

    [Test]
    public void GameClear_ShowsTheEndingAndPartyLevel()
    {
        int menu = 0;
        StyledScreens.GameClear(screen, 7, () => menu++);
        var text = screen.AllText();
        Assert.IsTrue(text.Contains("THE OVERLORD HAS FALLEN"));
        Assert.IsTrue(text.Contains("7"));
        Assert.AreEqual("MAIN MENU", Labels(screen));
        screen.Submit(0);
        Assert.AreEqual(1, menu);
    }
}
