using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BossConfirmTests
{
    readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        foreach (var s in Object.FindObjectsByType<StyledMenuScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(s.gameObject);
        BattleData.heroStats.Clear();
        CameraFollow.SuppressCursorLock = false;
    }

    StyledMenuScreen NewScreen()
    {
        var s = StyledMenuScreen.Create("Test", 0);
        created.Add(s.gameObject);
        return s;
    }

    static string Labels(StyledMenuScreen s) => string.Join(",", s.Items.Select(i => i.label));

    [Test]
    public void Screen_UnderLevelled_WarnsAndStartsOnNotYet()
    {
        var s = NewScreen();
        StyledScreens.BossConfirm(s, "Wrecktrix", 5, 3, null, null);

        Assert.AreEqual("ARE YOU READY?", s.Header);
        Assert.AreEqual("CHALLENGE,NOT YET", Labels(s));
        Assert.AreEqual(1, s.SelectedIndex, "under-levelled: the safe choice is highlighted");
        var text = string.Join("\n", s.AllText());
        Assert.IsTrue(text.Contains("WRECKTRIX"));
        Assert.IsTrue(text.Contains("FINAL BATTLE"));
        Assert.IsTrue(text.Contains("LV 5") && text.Contains("LV 3"));
        Assert.IsTrue(text.Contains("You may not be ready"));
        var yourParty = s.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.text == "YOUR PARTY");
        Assert.AreEqual(StyledBattleMenu.LowHP, yourParty.color, "your party line shows red when too low");
    }

    [Test]
    public void Screen_Ready_StartsOnChallenge()
    {
        var s = NewScreen();
        StyledScreens.BossConfirm(s, "Wrecktrix", 5, 6, null, null);
        Assert.AreEqual(0, s.SelectedIndex);
        var text = string.Join("\n", s.AllText());
        StringAssert.Contains("no return", text);
        StringAssert.DoesNotContain("may not be ready", text);
    }

    [Test]
    public void Screen_ChallengeOnlyFiresOnce()
    {
        var s = NewScreen();
        int go = 0, back = 0;
        StyledScreens.BossConfirm(s, "Wrecktrix", 5, 6, () => go++, () => back++);
        s.Submit(0);
        s.Submit(0);
        s.Submit(1);
        Assert.AreEqual(1, go);
        Assert.AreEqual(0, back, "locked once you've committed");
    }

    // ---------- the door itself ----------

    BossDoor MakeDoor(out Transform player, out Transform arena)
    {
        GameObject New(string n) { var g = new GameObject(n, typeof(RectTransform)); created.Add(g); return g; }
        var doorGo = New("BossDoor");
        doorGo.SetActive(false);
        var door = doorGo.AddComponent<BossDoor>();
        player = New("Player").transform;
        arena = New("Arena").transform;
        arena.position = new Vector3(100, 0, 100);
        door.player = player;
        door.teleportPoint = arena;
        door.prompt = New("Prompt");
        door.confirmPanel = New("ConfirmPanel");
        door.confirmText = New("ConfirmText").AddComponent<TextMeshProUGUI>();
        door.yesButton = New("Yes").AddComponent<Button>();
        door.noButton = New("No").AddComponent<Button>();
        BattleData.heroStats.Add(new HeroData { heroName = "Malzino", level = 3 });
        return door;
    }

    [Test]
    public void Door_OpensTheStyledScreen_NotTheOldPanel()
    {
        var door = MakeDoor(out _, out _);
        door.OpenConfirm();

        Assert.IsTrue(door.ConfirmOpen);
        Assert.IsFalse(door.confirmPanel.activeSelf, "old panel stays hidden");
        Assert.IsNotNull(door.StyledScreen);
        Assert.IsTrue(door.StyledScreen.gameObject.activeSelf);
        Assert.AreEqual("ARE YOU READY?", door.StyledScreen.Header);
        Assert.IsTrue(CameraFollow.SuppressCursorLock, "cursor freed to click");
    }

    [Test]
    public void Door_NotYet_ClosesAndStaysPut()
    {
        var door = MakeDoor(out var player, out _);
        door.OpenConfirm();
        door.StyledScreen.Submit(1);   // NOT YET

        Assert.IsFalse(door.ConfirmOpen);
        Assert.IsFalse(door.StyledScreen.gameObject.activeSelf);
        Assert.AreEqual(Vector3.zero, player.position);
        Assert.IsFalse(CameraFollow.SuppressCursorLock);
    }

    [Test]
    public void Door_Challenge_TeleportsToTheArena()
    {
        var door = MakeDoor(out var player, out var arena);
        door.OpenConfirm();
        door.StyledScreen.Submit(0);   // CHALLENGE

        Assert.AreEqual(arena.position, player.position);
        Assert.IsFalse(door.StyledScreen.gameObject.activeSelf);
    }

    [Test]
    public void Door_UntickedUsesTheOldPanel()
    {
        var door = MakeDoor(out _, out _);
        door.useStyledConfirm = false;
        door.OpenConfirm();
        Assert.IsTrue(door.confirmPanel.activeSelf);
        Assert.IsNull(door.StyledScreen);
    }
}
