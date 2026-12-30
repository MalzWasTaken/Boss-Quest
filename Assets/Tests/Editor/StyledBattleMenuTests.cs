using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

// Edit Mode tests for the new slanted battle menu (B2): what each list shows,
// what gets sent to the battle when you pick, Back, greyed-out options, and the triangle.
public class StyledBattleMenuTests
{
    readonly List<Object> created = new List<Object>();
    StyledBattleMenu menu;
    BattleManager bm;
    BattleAction attack, defend, doubleSlash, heal, multiHeal;
    BattleAction confirmedAction;
    Combatant confirmedTarget;
    int confirmCount, runCount;

    [SetUp]
    public void SetUp()
    {
        BattleData.isFinalBoss = false;
        bm = Make<BattleManager>("BattleManager");
        BattleManager.Instance = bm;
        bm.heroes = new List<BaseHero>();
        bm.enemies = new List<BaseEnemy>();

        attack = Action<AttackAction>("Attack", 0, "Strike one enemy with your weapon.");
        defend = Action<DefendAction>("Defend", 0, "Brace yourself. Take half damage until your next turn.");
        doubleSlash = Action<DoubleSlash>("Double Slash", 4, "Two quick slashes at one enemy.");
        heal = Action<HealAction>("Heal", 5, "Restore HP to one ally.", targetsAllies: true);
        multiHeal = Action<MultiHealAction>("MultiHeal", 5, "Restore HP to the whole party.", targetsAllies: true);

        menu = StyledBattleMenu.Create();
        created.Add(menu.gameObject);
        menu.attackAction = attack;
        menu.defendAction = defend;
        menu.onConfirm = (a, t) => { confirmedAction = a; confirmedTarget = t; confirmCount++; };
        menu.onRun = () => runCount++;
        confirmedAction = null; confirmedTarget = null; confirmCount = 0; runCount = 0;
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var leftover in Object.FindObjectsByType<StyledBattleMenu>(FindObjectsSortMode.None))
            created.Add(leftover.gameObject);
        foreach (var o in created)
            if (o != null) Object.DestroyImmediate(o);
        created.Clear();
        BattleManager.Instance = null;
        BattleData.isFinalBoss = false;
        EnemyIndicator.hideAll = false;
    }

    // ---------- helpers ----------

    T Make<T>(string name) where T : Component
    {
        var go = new GameObject(name);
        created.Add(go);
        return go.AddComponent<T>();
    }

    T Action<T>(string name, float mp, string description, bool targetsAllies = false) where T : BattleAction
    {
        var a = ScriptableObject.CreateInstance<T>();
        a.actionName = name;
        a.mpCost = mp;
        a.description = description;
        a.targetsAllies = targetsAllies;
        created.Add(a);
        return a;
    }

    BaseHero Hero(string name, float mp = 20, params BattleAction[] abilities)
    {
        var h = Make<BaseHero>(name);
        h.combatantName = name;
        h.maxHP = h.currHP = 100;
        h.maxMP = 20;
        h.currMP = mp;
        h.abilities = abilities.ToList();
        bm.heroes.Add(h);
        return h;
    }

    BaseEnemy Enemy(string name, float hp = 30)
    {
        var e = Make<BaseEnemy>(name);
        e.combatantName = name;
        e.maxHP = 30;
        e.currHP = hp;
        bm.enemies.Add(e);
        return e;
    }

    string[] Labels() => menu.Entries.Select(e => e.label).ToArray();
    int IndexOf(string label) => System.Array.IndexOf(Labels(), label);

    // ---------- commands ----------

    [Test]
    public void HerosTurn_ShowsTheFourCommands_UnderTheirName()
    {
        var malzino = Hero("Malzino", 20, doubleSlash, heal);
        Enemy("Slime");

        menu.ShowForHero(malzino);

        Assert.IsTrue(menu.IsOpen);
        Assert.AreEqual("MALZINO", menu.HeaderText);
        CollectionAssert.AreEqual(new[] { "ATTACK", "ABILITIES", "DEFEND", "RUN" }, Labels());
        Assert.AreEqual(0, menu.SelectedIndex, "Attack starts highlighted");
        Assert.AreEqual("Strike one enemy with your weapon.", menu.DescriptionText);
    }

    [Test]
    public void HighlightingAnOption_ShowsItsDescription()
    {
        var malzino = Hero("Malzino", 20, doubleSlash);
        menu.ShowForHero(malzino);

        menu.Select(IndexOf("DEFEND"));

        Assert.AreEqual("Brace yourself. Take half damage until your next turn.", menu.DescriptionText);
    }

    [Test]
    public void Abilities_IsGreyedOut_WhenTheHeroHasNone()
    {
        var hero = Hero("Rookie");
        menu.ShowForHero(hero);

        var abilities = menu.Entries[IndexOf("ABILITIES")];
        Assert.IsFalse(abilities.enabled);

        menu.Pick(IndexOf("ABILITIES"));
        Assert.AreEqual(StyledBattleMenu.Mode.Commands, menu.CurrentMode, "picking a greyed-out option does nothing");
    }

    [Test]
    public void Run_IsGreyedOut_AgainstTheFinalBoss()
    {
        BattleData.isFinalBoss = true;
        var hero = Hero("Malzino", 20, doubleSlash);
        menu.ShowForHero(hero);

        menu.Pick(IndexOf("RUN"));

        Assert.IsFalse(menu.Entries[IndexOf("RUN")].enabled);
        Assert.AreEqual(0, runCount);
        Assert.IsTrue(menu.IsOpen);
    }

    [Test]
    public void Run_HandsOverToTheRunAttempt_AndClosesTheMenu()
    {
        var hero = Hero("Malzino", 20, doubleSlash);
        menu.ShowForHero(hero);

        menu.Pick(IndexOf("RUN"));

        Assert.AreEqual(1, runCount);
        Assert.IsFalse(menu.IsOpen);
    }

    [Test]
    public void Defend_IsConfirmedStraightAway_WithNoTarget()
    {
        var hero = Hero("Malzino", 20, doubleSlash);
        menu.ShowForHero(hero);

        menu.Pick(IndexOf("DEFEND"));

        Assert.AreEqual(1, confirmCount);
        Assert.AreSame(defend, confirmedAction);
        Assert.IsNull(confirmedTarget);
        Assert.IsFalse(menu.IsOpen);
    }

    // ---------- targets ----------

    [Test]
    public void Attack_ListsLivingEnemies_WithLettersForDuplicates()
    {
        var hero = Hero("Malzino");
        Enemy("Slime");
        Enemy("Slime");
        Enemy("Wolf", hp: 0);   // already dead
        Enemy("Goblin");
        menu.ShowForHero(hero);

        menu.Pick(IndexOf("ATTACK"));

        Assert.AreEqual(StyledBattleMenu.Mode.Enemies, menu.CurrentMode);
        Assert.AreEqual("TARGET", menu.HeaderText);
        CollectionAssert.AreEqual(new[] { "SLIME A", "SLIME B", "GOBLIN", "BACK" }, Labels());
    }

    [Test]
    public void Attack_ThenAnEnemy_SendsAttackOnThatEnemy()
    {
        var hero = Hero("Malzino");
        Enemy("Slime");
        var slimeB = Enemy("Slime");
        menu.ShowForHero(hero);

        menu.Pick(IndexOf("ATTACK"));
        menu.Pick(IndexOf("SLIME B"));

        Assert.AreEqual(1, confirmCount);
        Assert.AreSame(attack, confirmedAction);
        Assert.AreSame(slimeB, confirmedTarget);
        Assert.IsFalse(menu.IsOpen);
    }

    // ---------- abilities ----------

    [Test]
    public void Abilities_ShowsEachWithItsMpCost()
    {
        var hero = Hero("Malzino", 20, doubleSlash, heal);
        menu.ShowForHero(hero);

        menu.Pick(IndexOf("ABILITIES"));

        Assert.AreEqual("ABILITIES", menu.HeaderText);
        CollectionAssert.AreEqual(new[] { "DOUBLE SLASH", "HEAL", "BACK" }, Labels());
        Assert.AreEqual("4 MP", menu.Entries[0].cost);
        Assert.AreEqual("5 MP", menu.Entries[1].cost);
        Assert.AreEqual("Two quick slashes at one enemy.", menu.DescriptionText);
    }

    [Test]
    public void Ability_YouCantAfford_IsGreyedOut_AndCantBePicked()
    {
        var hero = Hero("Malzino", mp: 3, doubleSlash);   // Double Slash needs 4
        menu.ShowForHero(hero);
        menu.Pick(IndexOf("ABILITIES"));

        Assert.IsFalse(menu.Entries[0].enabled);
        StringAssert.StartsWith("Not enough MP.", menu.DescriptionText);

        menu.Pick(0);
        Assert.AreEqual(StyledBattleMenu.Mode.Abilities, menu.CurrentMode);
        Assert.AreEqual(0, confirmCount);
    }

    [Test]
    public void Heal_AsksWhichAlly_ThenSendsHealOnThem()
    {
        var malzino = Hero("Malzino", 20, heal);
        var slimeKiller = Hero("SlimeKiller");
        menu.ShowForHero(malzino);

        menu.Pick(IndexOf("ABILITIES"));
        menu.Pick(IndexOf("HEAL"));

        Assert.AreEqual(StyledBattleMenu.Mode.Allies, menu.CurrentMode);
        CollectionAssert.AreEqual(new[] { "MALZINO", "SLIMEKILLER", "BACK" }, Labels());
        Assert.AreEqual("100/100", menu.Entries[1].cost, "shows each ally's HP");

        menu.Pick(IndexOf("SLIMEKILLER"));
        Assert.AreSame(heal, confirmedAction);
        Assert.AreSame(slimeKiller, confirmedTarget);
    }

    [Test]
    public void MultiHeal_SkipsTheTargetList()
    {
        var slimeKiller = Hero("SlimeKiller", 20, heal, multiHeal);
        Hero("Malzino");
        menu.ShowForHero(slimeKiller);

        menu.Pick(IndexOf("ABILITIES"));
        menu.Pick(IndexOf("MULTIHEAL"));

        Assert.AreEqual(1, confirmCount);
        Assert.AreSame(multiHeal, confirmedAction);
        Assert.IsFalse(menu.IsOpen);
    }

    // ---------- back ----------

    [Test]
    public void Back_StepsOutOneList_AndRemembersWhereYouWere()
    {
        var hero = Hero("Malzino", 20, heal, doubleSlash);
        Enemy("Slime");
        menu.ShowForHero(hero);

        menu.Pick(IndexOf("ABILITIES"));
        menu.Pick(IndexOf("DOUBLE SLASH"));
        Assert.AreEqual(StyledBattleMenu.Mode.Enemies, menu.CurrentMode);

        menu.Back();
        Assert.AreEqual(StyledBattleMenu.Mode.Abilities, menu.CurrentMode);
        Assert.AreEqual("DOUBLE SLASH", menu.Entries[menu.SelectedIndex].label);

        menu.Pick(IndexOf("BACK"));   // the BACK row works the same as the Back button
        Assert.AreEqual(StyledBattleMenu.Mode.Commands, menu.CurrentMode);
        Assert.AreEqual("ABILITIES", menu.Entries[menu.SelectedIndex].label);
        Assert.AreEqual(0, confirmCount);
    }

    [Test]
    public void NextHerosTurn_StartsFreshOnAttack()
    {
        var malzino = Hero("Malzino", 20, doubleSlash);
        var slimeKiller = Hero("SlimeKiller", 20, heal);
        menu.ShowForHero(malzino);
        menu.Pick(IndexOf("DEFEND"));

        menu.ShowForHero(slimeKiller);

        Assert.IsTrue(menu.IsOpen);
        Assert.AreSame(slimeKiller, menu.ActiveHero);
        Assert.AreEqual("SLIMEKILLER", menu.HeaderText);
        Assert.AreEqual(0, menu.SelectedIndex);
    }

    // ---------- the triangle ----------

    [Test]
    public void TriangleWideEnd_SitsLevelWithEachRow_AndKeepsItsWidth()
    {
        float previousMidY = float.MinValue;
        for (int row = 0; row < 4; row++)
        {
            float rowCentre = 34f + row * 66f + 32f;
            var (a, b) = StyledBattleMenu.TriangleBase(rowCentre);
            Vector2 mid = (a + b) / 2f;

            Assert.AreEqual(48f, Vector2.Distance(a, b), 1.5f, "the wide end is about 48 px across");
            Assert.Greater(mid.y, previousMidY, "lower rows move the wide end down the screen");
            Assert.That(mid.x, Is.InRange(690f, 800f), "the wide end tucks under the panel's left edge");
            previousMidY = mid.y;
        }
    }

    [Test]
    public void PanelToStage_TiltsThePanelUpToTheRight()
    {
        Vector2 topLeft = StyledBattleMenu.PanelToStage(new Vector2(0, 0));
        Vector2 topRight = StyledBattleMenu.PanelToStage(new Vector2(520, 0));

        Assert.Less(topRight.y, topLeft.y, "the right end of the panel sits higher on screen");
        Assert.AreEqual(520f * Mathf.Sin(6f * Mathf.Deg2Rad), topLeft.y - topRight.y, 0.5f);
    }

    // ---------- planning camera ----------

    [Test]
    public void ShoulderShot_SitsBehindAndRightOfTheHero_LookingTowardTheEnemies()
    {
        var cam = Make<BattleCameraController>("Camera");
        var hero = Hero("Malzino");
        hero.transform.position = Vector3.zero;
        Enemy("Slime").transform.position = new Vector3(0, 0, 10);   // enemies straight ahead (+z)

        Assert.IsTrue(cam.TryGetShoulderShot(hero, out Vector3 pos, out Vector3 look));

        Assert.Less(pos.z, 0f, "behind the hero");
        Assert.Greater(pos.x, 0f, "off the hero's right shoulder, so the hero shows on the left of the screen");
        Assert.Greater(pos.y, 1f, "above the ground");
        Assert.That(look.z, Is.InRange(1f, 10f), "aimed between the hero and the enemies");
    }

    [Test]
    public void ShoulderShot_IgnoresDeadEnemies_AndNeedsALivingOne()
    {
        var cam = Make<BattleCameraController>("Camera");
        var hero = Hero("Malzino");
        Enemy("Slime", hp: 0).transform.position = new Vector3(0, 0, 10);

        Assert.IsFalse(cam.TryGetShoulderShot(hero, out _, out _));

        Enemy("Wolf").transform.position = new Vector3(10, 0, 0);   // the only living enemy is to the +x side
        Assert.IsTrue(cam.TryGetShoulderShot(hero, out Vector3 pos, out _));
        Assert.Less(pos.x, 0f, "now behind the hero relative to the wolf");
    }

    [Test]
    public void ShoulderShot_IsSkippedInTheBossFight()
    {
        BattleData.isFinalBoss = true;
        var cam = Make<BattleCameraController>("Camera");
        var hero = Hero("Malzino");
        Enemy("Wrecktrix").transform.position = new Vector3(0, 0, 10);
        cam.transform.position = new Vector3(5, 5, 5);

        Assert.IsFalse(cam.FocusPlanning(hero));
        Assert.AreEqual(new Vector3(5, 5, 5), cam.transform.position, "the boss camera is left alone");
    }

    [Test]
    public void BattleMenuUI_HidesTheOldHeroPanel_EvenWhenItIsNotWiredUp()
    {
        var ui = Make<BattleMenuUI>("BattleMenuUI");
        var oldPanel = new GameObject("HeroPanel"); created.Add(oldPanel);
        ui.attackAction = attack;
        ui.defendAction = defend;
        ui.heroStatusPanel = null;   // like the real scenes

        ui.ShowForHero(Hero("Malzino", 20, doubleSlash));

        Assert.IsFalse(oldPanel.activeSelf);
    }

    // ---------- target arrow ----------

    [Test]
    public void Arrow_PointsAtTheHighlightedEnemy_AndGoesAwayOnBack()
    {
        var hero = Hero("Malzino");
        var slimeA = Enemy("Slime");
        var slimeB = Enemy("Slime");
        menu.ShowForHero(hero);
        Assert.IsNull(menu.ArrowTarget, "no arrow on the command list");

        menu.Pick(IndexOf("ATTACK"));
        Assert.AreSame(slimeA, menu.ArrowTarget, "first enemy highlighted");

        menu.Select(IndexOf("SLIME B"));
        Assert.AreSame(slimeB, menu.ArrowTarget);

        menu.Select(IndexOf("BACK"));
        Assert.IsNull(menu.ArrowTarget, "no arrow while BACK is highlighted");

        menu.Select(IndexOf("SLIME A"));
        menu.Back();
        Assert.IsNull(menu.ArrowTarget);
    }

    [Test]
    public void Arrow_PointsAtTheAlly_WhenHealing()
    {
        var malzino = Hero("Malzino", 20, heal);
        var slimeKiller = Hero("SlimeKiller");
        menu.ShowForHero(malzino);

        menu.Pick(IndexOf("ABILITIES"));
        menu.Pick(IndexOf("HEAL"));
        menu.Select(IndexOf("SLIMEKILLER"));

        Assert.AreSame(slimeKiller, menu.ArrowTarget);
    }

    // ---------- going back to the previous hero ----------

    BattleMenuUI WireBattle()
    {
        var ui = Make<BattleMenuUI>("BattleMenuUI");
        ui.attackAction = attack;
        ui.defendAction = defend;
        bm.battleMenuUI = ui;
        return ui;
    }

    [Test]
    public void FirstHero_HasNoOneToGoBackTo()
    {
        var ui = WireBattle();
        var malzino = Hero("Malzino");
        Hero("SlimeKiller");
        Enemy("Slime");

        ui.ShowForHero(malzino);
        Assert.AreEqual("ENTER  SELECT", ui.StyledMenu.HintText);

        ui.StyledMenu.Back();
        Assert.AreSame(malzino, ui.StyledMenu.ActiveHero, "still Malzino's turn");
    }

    [Test]
    public void SecondHero_CanGoBack_AndUndoMalzinosDefend()
    {
        var ui = WireBattle();
        var malzino = Hero("Malzino");
        var slimeKiller = Hero("SlimeKiller");
        Enemy("Slime");
        ui.ShowForHero(malzino);

        bm.OnActionConfirmed(defend, null);      // Malzino defends, now SlimeKiller's turn
        Assert.IsTrue(malzino.isDefending);
        Assert.AreSame(slimeKiller, ui.StyledMenu.ActiveHero);
        Assert.AreEqual("ENTER  SELECT      ESC  BACK TO MALZINO", ui.StyledMenu.HintText);

        ui.StyledMenu.Back();                    // Esc on SlimeKiller's command list

        Assert.AreSame(malzino, ui.StyledMenu.ActiveHero, "Malzino chooses again");
        Assert.IsFalse(malzino.isDefending, "his Defend was undone");
        Assert.AreEqual(0, bm.PlannedActionCount);
        Assert.AreEqual(StyledBattleMenu.Mode.Commands, ui.StyledMenu.CurrentMode);
    }

    [Test]
    public void GoingBack_WorksAcrossABiggerParty_AndSkipsFallenHeroes()
    {
        var ui = WireBattle();
        var first = Hero("Malzino");
        var fallen = Hero("SlimeKiller");
        var third = Hero("Newcomer");
        var fourth = Hero("Reserve");
        fallen.currHP = 0;
        var slime = Enemy("Slime");
        ui.ShowForHero(first);

        bm.OnActionConfirmed(attack, slime);     // Malzino -> skips fallen SlimeKiller -> Newcomer
        Assert.AreSame(third, ui.StyledMenu.ActiveHero);
        bm.OnActionConfirmed(defend, null);      // Newcomer -> Reserve
        Assert.AreSame(fourth, ui.StyledMenu.ActiveHero);
        Assert.AreEqual(2, bm.PlannedActionCount);

        ui.StyledMenu.Back();
        Assert.AreSame(third, ui.StyledMenu.ActiveHero);
        Assert.AreEqual(1, bm.PlannedActionCount);

        ui.StyledMenu.Back();
        Assert.AreSame(first, ui.StyledMenu.ActiveHero, "jumps over the fallen hero");
        Assert.AreEqual(0, bm.PlannedActionCount);
    }

    // ---------- battle messages ----------

    [Test]
    public void BattleMessages_ShowNumbersInGold()
    {
        string gold = ColorUtility.ToHtmlStringRGB(StyledBattleMenu.Gold);
        Assert.AreEqual($"Malzino dealt <color=#{gold}>12</color> damage to Slime!",
            StyledBattleLog.Highlight("Malzino dealt 12 damage to Slime!"));
        Assert.AreEqual("Slime draws near!", StyledBattleLog.Highlight("Slime draws near!"));
    }

    [Test]
    public void BattleMessages_ShowAndHideOnTheRibbon()
    {
        var log = StyledBattleLog.Get();
        created.Add(log.gameObject);
        Assert.AreSame(log, StyledBattleLog.Get(), "one ribbon per scene");

        log.Show("Slime draws near!");
        Assert.IsTrue(log.IsShowing);
        Assert.AreEqual("Slime draws near!", log.CurrentText);

        log.Hide();
        Assert.IsFalse(log.IsShowing);
    }

    [Test]
    public void NewMenu_TurnsOffTheOld3DMarkersAndNames()
    {
        var ui = WireBattle();
        EnemyIndicator.hideAll = false;

        ui.ShowForHero(Hero("Malzino"));

        Assert.IsTrue(EnemyIndicator.hideAll);
    }

    // ---------- action camera ----------

    [Test]
    public void AttackShot_IsFromBehindTheHero_LookingAtTheEnemy()
    {
        var cam = Make<BattleCameraController>("Camera");
        Vector3 hero = Vector3.zero, slime = new Vector3(0, 0, 6);

        cam.GetBehindHeroShot(hero, slime, new Vector3(-3, 0, 3), out Vector3 pos, out Vector3 look, out Vector3 push);

        Assert.Less(pos.z, 0f, "behind the hero");
        Assert.Greater(pos.x, 0f, "over the shoulder on the outside of the battlefield");
        Assert.That(look.z, Is.InRange(3f, 6f), "looking past the hero at the enemy");
        Assert.Greater(Vector3.Dot(push, (look - pos).normalized), 0.99f, "pushes in toward the enemy");

        cam.GetBehindHeroShot(hero, slime, new Vector3(3, 0, 3), out Vector3 flipped, out _, out _);
        Assert.Less(flipped.x, 0f, "battlefield on the other side: the other shoulder");
    }

    [Test]
    public void EnemyAttacking_UsesTheSameShot_FromBehindTheHeroBeingHit()
    {
        var cam = Make<BattleCameraController>("Camera");
        var hero = Hero("Malzino");
        var slime = Enemy("Slime");
        hero.transform.position = Vector3.zero;
        slime.transform.position = new Vector3(0, 0, 6);
        cam.actionGlideTime = 0f;

        // run the enemy's attack shot one step: it should glide straight to behind the hero
        var shot = (System.Collections.IEnumerator)typeof(BattleCameraController)
            .GetMethod("AttackShot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(cam, new object[] { slime, hero });
        var inner = (System.Collections.IEnumerator)(shot.MoveNext() ? shot.Current : null);
        inner.MoveNext();

        Assert.Less(cam.transform.position.z, 0f, "camera is behind the hero, not the slime");
        Assert.Greater(Vector3.Dot(cam.transform.forward, Vector3.forward), 0.5f, "facing the slime");
    }

    [Test]
    public void CaptureTool_OtherShoulder_MirrorsTheCamera()
    {
        Vector3 hero = Vector3.zero, enemies = new Vector3(0, 0, 10);
        Vector3 cam = new Vector3(1.7f, 1.5f, -3.6f), fwd = new Vector3(-0.1f, -0.2f, 1f).normalized;

        BattleCaptureTool.OtherShoulder(hero, enemies, cam, fwd, out Vector3 p, out Vector3 f);

        Assert.AreEqual(-1.7f, p.x, 0.001f, "other side of the hero");
        Assert.AreEqual(1.5f, p.y, 0.001f); Assert.AreEqual(-3.6f, p.z, 0.001f);
        Assert.AreEqual(-fwd.x, f.x, 0.001f); Assert.AreEqual(fwd.z, f.z, 0.001f);
    }

    [Test]
    public void AttackSway_IsGentle_AndEasesIn()
    {
        var cam = Make<BattleCameraController>("Camera");
        Assert.Less(cam.attackSwayAmount, cam.shoulderSwayAmount, "subtler than the planning camera's sway");

        Vector3 atStart = cam.SwayOffset(0f, 1.3f, cam.attackSwayAmount, Vector3.right, Vector3.up);
        Assert.AreEqual(Vector3.zero, atStart, "no jolt the moment the shot settles");

        float biggest = 0f;
        for (float t = 0f; t < 8f; t += 0.05f)
            biggest = Mathf.Max(biggest, cam.SwayOffset(t, 1.3f, cam.attackSwayAmount, Vector3.right, Vector3.up).magnitude);
        Assert.Greater(biggest, 0.03f, "it does move");
        Assert.LessOrEqual(biggest, cam.attackSwayAmount * 1.2f, "but never more than the set amount");
    }

    [Test]
    public void DefendShot_LeavesTheBossCameraAlone()
    {
        BattleData.isFinalBoss = true;
        var cam = Make<BattleCameraController>("Camera");
        cam.transform.position = new Vector3(5, 5, 5);

        cam.FocusOnDefend(Hero("Malzino"));

        Assert.AreEqual(new Vector3(5, 5, 5), cam.transform.position);
    }

    // ---------- battle start ----------

    [Test]
    public void BattleStart_HidesTheOldPartyBox_AndShowsTheNewCards_BeforeAnyonesTurn()
    {
        var ui = WireBattle();
        var oldPanel = new GameObject("HeroPanel"); created.Add(oldPanel);
        Hero("Malzino");
        Hero("SlimeKiller");

        typeof(BattleMenuUI).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(ui, null);

        Assert.IsFalse(oldPanel.activeSelf, "old party box gone during the intro");
        Assert.IsNotNull(ui.StyledMenu);
        Assert.IsTrue(ui.StyledMenu.PartyVisible, "new party cards up");
        Assert.IsFalse(ui.StyledMenu.IsOpen, "no command panel until a hero's turn");
    }

    // ---------- party cards ----------

    [Test]
    public void PartyCards_DrawFullBars_AtFullHealthAndMana()
    {
        Hero("Malzino");   // 100/100 HP, 20/20 MP
        menu.ShowParty();

        var fills = menu.GetComponentsInChildren<UIPolygon>(true)
            .Where(p => p.name == "HpFill" || p.name == "MpFill").ToList();

        Assert.AreEqual(2, fills.Count);
        foreach (var f in fills)
        {
            Assert.Greater(f.Points.Count, 0, f.name + " is drawn");
            Assert.AreEqual(120f, f.rectTransform.sizeDelta.x, 0.01f, f.name + " is full width");
        }
    }

    // ---------- triangle tip styles ----------

    static readonly Vector2 TipPoint = new Vector2(550, 600);
    static (Vector2, Vector2) BaseOfRow0 => StyledBattleMenu.TriangleBase(66f);

    [Test]
    public void TheWhiteStarIsGone()
    {
        Assert.IsFalse(menu.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Spark"));
    }

    // ---------- see-through panel ----------

    static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float Side(Vector2 u, Vector2 v, Vector2 q) => (v.x - u.x) * (q.y - u.y) - (v.y - u.y) * (q.x - u.x);
        float d1 = Side(a, b, p), d2 = Side(b, c, p), d3 = Side(c, a, p);
        return !((d1 < -1e-4f || d2 < -1e-4f || d3 < -1e-4f) && (d1 > 1e-4f || d2 > 1e-4f || d3 > 1e-4f));
    }
    static bool InQuad(Vector2 p, Vector2[] q) => InTriangle(p, q[0], q[1], q[2]) || InTriangle(p, q[0], q[2], q[3]);

    [Test]
    public void Panel_GoldIsSeeThrough_ButTextAndSelectionStaySolid()
    {
        menu.ShowForHero(Hero("Malzino"));

        Assert.AreEqual(0.65f, menu.PanelFill.color.a, 0.001f, "gold panel at 65% by default");
        Assert.AreEqual(0.65f, menu.TriangleFill.color.a, 0.001f, "the triangle matches the panel");
        // everything except the gold panel and triangle (text, selected bar, tabs, ink) is untouched
        var others = menu.GetComponentsInChildren<Graphic>(true)
                         .Where(g => g != menu.PanelFill && g != menu.TriangleFill).ToArray();
        var before = others.Select(g => g.color.a).ToArray();
        menu.PanelOpacity = 0.3f;
        for (int i = 0; i < others.Length; i++)
            Assert.AreEqual(before[i], others[i].color.a, 0.001f, $"'{others[i].name}' isn't affected by the panel opacity");
        foreach (var n in new[] { "HeaderText", "HeaderBg", "DescriptionBg", "TriangleOutline" })
            Assert.AreEqual(1f, others.First(g => g.name == n).color.a, 0.001f, $"{n} is solid");
        menu.PanelOpacity = 0.65f;
    }

    [Test]
    public void PanelOpacity_SliderReachesTheMenu_AndCanChangeLive()
    {
        var ui = WireBattle();
        ui.panelOpacity = 0.4f;
        ui.ShowForHero(Hero("Malzino"));
        Assert.AreEqual(0.4f, ui.StyledMenu.PanelFill.color.a, 0.001f);

        ui.panelOpacity = 0.9f;
        typeof(BattleMenuUI).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(ui, null);
        Assert.AreEqual(0.9f, ui.StyledMenu.PanelFill.color.a, 0.001f, "dragging the slider while playing");
        Assert.AreEqual(0.9f, ui.StyledMenu.TriangleFill.color.a, 0.001f);
    }

    [Test]
    public void PanelShadow_NeverSitsUnderTheGold()
    {
        float w = 520f, h = 330f, s = 0.09f * w, o = StyledBattleMenu.ShadowOffset;
        Vector2[] gold = { new Vector2(s, 0), new Vector2(w, 0), new Vector2(w - s, h), new Vector2(0, h) };
        Vector2[] fullShadow = gold.Select(p => p + new Vector2(o, o)).ToArray();
        var strips = StyledBattleMenu.PanelShadowStrips().Select(x => x.Item2).ToArray();

        for (float x = -5; x <= w + 20; x += 4)
            for (float y = -5; y <= h + 20; y += 4)
            {
                var p = new Vector2(x + 0.37f, y + 0.61f);
                bool inGold = InQuad(p, gold);
                bool inStrip = strips.Any(q => InQuad(p, q));
                Assert.IsFalse(inGold && inStrip, $"shadow under the gold at {p}");
                if (InQuad(p, fullShadow) && !inGold) Assert.IsTrue(inStrip, $"shadow missing at {p}");
            }
    }

    [Test]
    public void Triangle_JoinsThePanelEdgeExactly()
    {
        Vector2 top = StyledBattleMenu.PanelToStage(new Vector2(0.09f * 520f, 0f));
        Vector2 bottom = StyledBattleMenu.PanelToStage(new Vector2(0f, 330f));
        foreach (float y in new[] { 66f, 132f, 198f, 264f })
        {
            var (a, b) = StyledBattleMenu.TriangleBase(y);
            Assert.AreEqual(0f, DistanceToLine(a, top, bottom), 0.01f, "corner A on the panel's edge");
            Assert.AreEqual(0f, DistanceToLine(b, top, bottom), 0.01f, "corner B on the panel's edge");
        }
    }

    [Test]
    public void InkOutline_IsOnlyAnEdge_SoTheSeeThroughGoldIsntDarkened()
    {
        menu.tipStyle = StyledBattleMenu.TipStyle.InkedPoint;
        var (a, b) = BaseOfRow0;
        menu.DrawTriangle(TipPoint, (a, b));
        var fill = menu.TriangleFill;
        var ink = menu.TriangleOutline.MeshTriangles();

        Vector2 inside = (fill.Tip + fill.BaseA + fill.BaseB) / 3f;
        Vector2 nearTip = Vector2.Lerp(inside, fill.Tip, 0.8f);
        for (int i = 0; i < ink.Count; i += 3)
        {
            Assert.IsFalse(InTriangle(inside, ink[i], ink[i + 1], ink[i + 2]), "no ink inside the gold");
            Assert.IsFalse(InTriangle(nearTip, ink[i], ink[i + 1], ink[i + 2]), "no ink inside the gold, near the point");
        }
        Vector2 mid = (fill.Tip + fill.BaseA) / 2f;
        Vector2 n = new Vector2(-(fill.Tip - fill.BaseA).y, (fill.Tip - fill.BaseA).x).normalized;
        if (Vector2.Dot(n, inside - mid) > 0) n = -n;
        Vector2 justOutside = mid + n * (menu.tipOutline * 0.5f);
        bool covered = false;
        for (int i = 0; i < ink.Count; i += 3) covered |= InTriangle(justOutside, ink[i], ink[i + 1], ink[i + 2]);
        Assert.IsTrue(covered, "ink runs along the edge");
    }

    [Test]
    public void TheTriangleHasNoDropShadow()
    {
        Assert.IsFalse(menu.GetComponentsInChildren<Transform>(true).Any(t => t.name == "TriangleShadow"));
    }

    [Test]
    public void PointOffset_NudgesWhereThePointLands()
    {
        var camGo = new GameObject("Main Camera"); created.Add(camGo);
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.pixelRect = new Rect(0, 0, 1280, 720);
        var hero = Hero("Malzino");
        hero.transform.position = new Vector3(0, -1, 6);
        menu.ShowForHero(hero);
        var find = typeof(StyledBattleMenu).GetMethod("TryGetHeroStagePoint",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        object[] args = { Vector2.zero };

        Assert.IsTrue((bool)find.Invoke(menu, args));
        var before = (Vector2)args[0];

        menu.pointOffset = new Vector2(-30f, 12f);
        find.Invoke(menu, args);
        var after = (Vector2)args[0];

        Assert.AreEqual(before.x - 30f, after.x, 0.01f, "negative X moves it left");
        Assert.AreEqual(before.y - 12f, after.y, 0.01f, "positive Y moves it up the screen");
    }

    [Test]
    public void BattleMenuUI_PassesThePointOffsetToTheMenu()
    {
        var ui = WireBattle();
        ui.trianglePointOffset = new Vector2(-25f, 5f);

        ui.ShowForHero(Hero("Malzino"));

        Assert.AreEqual(new Vector2(-25f, 5f), ui.StyledMenu.pointOffset);
    }

    [Test]
    public void InkedPoint_HasAnOutline_AndNoFade()
    {
        menu.tipStyle = StyledBattleMenu.TipStyle.InkedPoint;
        menu.DrawTriangle(TipPoint, BaseOfRow0);

        Assert.AreEqual(0f, menu.TriangleFill.Fade);
        Assert.IsTrue(menu.TriangleOutline.enabled);
        Assert.Less(Vector2.Distance(menu.VisiblePoint, TipPoint), 0.5f, "the end of the ink spike lands on the hero");
        Assert.Greater(Vector2.Distance(menu.TriangleFill.Tip, TipPoint), 10f, "the gold stops short to make room for the spike");

        // the ink border is the same width all along BOTH long edges
        var fill = menu.TriangleFill;
        menu.TriangleOutline.GetCorners(out Vector2 a, out Vector2 tA, out Vector2 cap, out Vector2 tB, out Vector2 b);
        float w = menu.tipOutline;
        Assert.AreEqual(w, DistanceToLine(a, fill.Tip, fill.BaseA), 0.05f, "full-width border along the top edge");
        Assert.AreEqual(w, DistanceToLine(b, fill.Tip, fill.BaseB), 0.05f, "full-width border along the bottom edge");
        Assert.IsTrue(Inside(fill.Tip, a, cap, b), "the gold point is always wrapped in ink");
        Vector2 outward = (fill.Tip - (fill.BaseA + fill.BaseB) / 2f).normalized;
        Assert.AreEqual(tA, cap, "the ink edges meet in a single sharp point");
        Assert.Greater(Vector2.Dot(cap - fill.Tip, outward), w * 3f, "the ink runs well past the gold point, like the mockup");
        Assert.LessOrEqual(Vector2.Distance(cap, fill.Tip), 20f * w + 0.01f, "but never further than the limit");
    }

    static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float Side(Vector2 u, Vector2 v, Vector2 q) => (v.x - u.x) * (q.y - u.y) - (v.y - u.y) * (q.x - u.x);
        float d1 = Side(a, b, p), d2 = Side(b, c, p), d3 = Side(c, a, p);
        return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
    }

        static float DistanceToLine(Vector2 p, Vector2 l1, Vector2 l2)
    {
        Vector2 d = (l2 - l1).normalized;
        Vector2 v = p - l1;
        return Mathf.Abs(v.x * d.y - v.y * d.x);
    }

    [Test]
    public void FadeIn_FadesThePoint_WithNoOutline()
    {
        menu.tipStyle = StyledBattleMenu.TipStyle.FadeIn;
        menu.DrawTriangle(TipPoint, BaseOfRow0);

        Assert.AreEqual(0.4f, menu.TriangleFill.Fade, 0.001f);
        Assert.IsFalse(menu.TriangleOutline.enabled);
        Assert.AreEqual(TipPoint, menu.VisiblePoint, "no ink: the gold point itself lands on the hero");
    }

    [Test]
    public void InkedAndFaded_DoesBoth()
    {
        menu.tipStyle = StyledBattleMenu.TipStyle.InkedAndFaded;
        menu.DrawTriangle(TipPoint, BaseOfRow0);

        Assert.AreEqual(0.4f, menu.TriangleFill.Fade, 0.001f);
        Assert.IsTrue(menu.TriangleOutline.enabled);
        Assert.AreEqual(0.4f, menu.TriangleOutline.Fade, 0.001f, "the outline fades with it");
    }

    [Test]
    public void BattleMenuUI_PassesItsTipChoiceToTheMenu()
    {
        var ui = WireBattle();
        ui.triangleTip = StyledBattleMenu.TipStyle.FadeIn;

        ui.ShowForHero(Hero("Malzino"));

        Assert.AreEqual(StyledBattleMenu.TipStyle.FadeIn, ui.StyledMenu.tipStyle);
    }

    // ---------- hooked into the existing battle menu ----------

    [Test]
    public void BattleMenuUI_WithStyledMenuOn_HidesTheOldPanels_AndOpensTheNewMenu()
    {
        var ui = Make<BattleMenuUI>("BattleMenuUI");
        ui.actionPanel = new GameObject("ActionPanel"); created.Add(ui.actionPanel);
        ui.abilityPanel = new GameObject("AbilityPanel"); created.Add(ui.abilityPanel);
        ui.itemPanel = new GameObject("ItemPanel"); created.Add(ui.itemPanel);
        ui.enemyPanel = new GameObject("TargetPanel"); created.Add(ui.enemyPanel);
        ui.allyPanel = new GameObject("AllyPanel"); created.Add(ui.allyPanel);
        ui.heroStatusPanel = new GameObject("HeroPanel"); created.Add(ui.heroStatusPanel);
        ui.attackAction = attack;
        ui.defendAction = defend;
        ui.useStyledMenu = true;
        var hero = Hero("Malzino", 20, doubleSlash);

        ui.ShowForHero(hero);

        Assert.IsFalse(ui.actionPanel.activeSelf, "old command panel hidden");
        Assert.IsFalse(ui.heroStatusPanel.activeSelf, "old status box hidden");
        Assert.IsNotNull(ui.StyledMenu);
        Assert.IsTrue(ui.StyledMenu.IsOpen);
        Assert.AreEqual("MALZINO", ui.StyledMenu.HeaderText);
        Assert.AreSame(attack, ui.StyledMenu.attackAction);

        ui.HideAllBattleUI();
        Assert.IsFalse(ui.StyledMenu.IsOpen);
        Assert.IsFalse(ui.StyledMenu.PartyVisible, "battle over: party cards hidden too");
    }
}
