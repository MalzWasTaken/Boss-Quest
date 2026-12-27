using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Edit Mode tests for: multi-level-ups, ATK/DEF/AGI persisting between battles/saves,
// and the final boss giving its rewards only once.
// Run: Window > General > Test Runner > EditMode, or Unity -batchmode -runTests -testPlatform EditMode
public class LevelUpAndRewardTests
{
    readonly List<Object> created = new List<Object>();

    [SetUp]
    public void SetUp() => ResetBattleData();

    [TearDown]
    public void TearDown()
    {
        foreach (var o in created)
            if (o != null) Object.DestroyImmediate(o);
        created.Clear();

        ResetBattleData();
        BattleManager.Instance = null;
        BattleSpawner.Instance = null;
        RewardManager.Instance = null;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    // ---------- Helpers ----------

    static void ResetBattleData()
    {
        BattleData.heroStats.Clear();
        BattleData.enemiesToSpawn.Clear();
        BattleData.defeatedEnemyIDs.Clear();
        BattleData.isFinalBoss = false;
        BattleData.triggeredEnemyID = "";
        BattleData.playerReturnPosition = Vector3.zero;
        OverworldEnemy.ignorePlayerUntil = 0f;
    }

    T Make<T>(string name) where T : Component
    {
        var go = new GameObject(name);
        created.Add(go);
        return go.AddComponent<T>();
    }

    BaseHero MakeHero(string name = "Malzino", float atk = 10, float def = 5, float agi = 8)
    {
        var hero = Make<BaseHero>(name);
        hero.combatantName = name;
        hero.maxHP = hero.currHP = 100;
        hero.maxMP = hero.currMP = 20;
        hero.baseATK = hero.currATK = atk;
        hero.baseDEF = hero.currDEF = def;
        hero.baseAGI = hero.currAGI = agi;
        hero.level = 1;
        hero.experience = 0;
        hero.expToNextLevel = 100;
        hero.abilities = new List<BattleAction>();
        return hero;
    }

    BaseEnemy MakeDeadEnemy(int exp, int gold = 0)
    {
        var enemy = Make<BaseEnemy>("Enemy");
        enemy.combatantName = "Enemy";
        enemy.currHP = 0;
        enemy.expReward = exp;
        enemy.goldReward = gold;
        return enemy;
    }

    HeroDefinition MakeDefinition(string name, int atk = 10, int def = 5, int agi = 8)
    {
        var d = ScriptableObject.CreateInstance<HeroDefinition>();
        created.Add(d);
        d.heroName = name;
        d.maxHP = 100;
        d.maxMP = 20;
        d.baseATK = atk;
        d.baseDEF = def;
        d.baseAGI = agi;
        d.learnableAbilities = new List<LearnableAbility>();
        return d;
    }

    RewardManager MakeRewardManager()
    {
        var rm = Make<RewardManager>("RewardManager");
        RewardManager.Instance = rm;
        return rm;
    }

    // Sets up a BattleManager + BattleSpawner with one hero, then runs the private RestoreHeroStats
    // (what happens at the start of every battle).
    BaseHero RestoreIntoNewBattle(HeroDefinition def)
    {
        var bm = Make<BattleManager>("BattleManager");
        BattleManager.Instance = bm;
        var hero = MakeHero(def.heroName, atk: 0, def: 0, agi: 0);
        bm.heroes = new List<BaseHero> { hero };
        bm.enemies = new List<BaseEnemy>();

        var spawner = Make<BattleSpawner>("BattleSpawner");
        BattleSpawner.Instance = spawner;
        spawner.heroDefinitions = new List<HeroDefinition> { def };

        typeof(BattleSpawner)
            .GetMethod("RestoreHeroStats", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(spawner, null);
        return hero;
    }

    // ---------- Level-ups ----------

    [Test]
    public void EnoughExpForTwoLevels_GivesTwoLevels()
    {
        var rm = MakeRewardManager();
        var hero = MakeHero();

        // 100 needed -> level 2 (160 left, next needs 150) -> level 3 (10 left, next needs 225)
        rm.GiveRewards(new List<BaseHero> { hero }, new List<BaseEnemy> { MakeDeadEnemy(260) });

        Assert.AreEqual(3, hero.level);
        Assert.AreEqual(10, hero.experience);
        Assert.AreEqual(225, hero.expToNextLevel);
        Assert.AreEqual(14, hero.currATK, "+2 ATK per level");
        Assert.AreEqual(7, hero.currDEF, "+1 DEF per level");
        Assert.AreEqual(18, hero.currAGI, "+5 AGI per level");
        Assert.AreEqual(120, hero.maxHP, "+10 max HP per level");
    }

    [Test]
    public void ExactlyEnoughExp_GivesOneLevelWithZeroLeftOver()
    {
        var rm = MakeRewardManager();
        var hero = MakeHero();

        rm.GiveRewards(new List<BaseHero> { hero }, new List<BaseEnemy> { MakeDeadEnemy(100) });

        Assert.AreEqual(2, hero.level);
        Assert.AreEqual(0, hero.experience);
        Assert.AreEqual(150, hero.expToNextLevel);
    }

    [Test]
    public void NotEnoughExp_NoLevelUp()
    {
        var rm = MakeRewardManager();
        var hero = MakeHero();

        rm.GiveRewards(new List<BaseHero> { hero }, new List<BaseEnemy> { MakeDeadEnemy(99) });

        Assert.AreEqual(1, hero.level);
        Assert.AreEqual(99, hero.experience);
        Assert.AreEqual(10, hero.currATK);
    }

    [Test]
    public void ExpIsSplitBetweenHeroes_AndDeadHeroesGetNone()
    {
        var rm = MakeRewardManager();
        var alive = MakeHero("Malzino");
        var dead = MakeHero("SlimeKiller");
        dead.currHP = 0;

        // 160 total / 2 heroes = 80 each, but the dead hero gets nothing
        rm.GiveRewards(new List<BaseHero> { alive, dead }, new List<BaseEnemy> { MakeDeadEnemy(160) });

        Assert.AreEqual(80, alive.experience);
        Assert.AreEqual(0, dead.experience);
    }

    // ---------- Stats persist between battles and saves ----------

    [Test]
    public void LevelUpStats_SurviveIntoNextBattle()
    {
        var rm = MakeRewardManager();
        var hero = MakeHero();
        rm.GiveRewards(new List<BaseHero> { hero }, new List<BaseEnemy> { MakeDeadEnemy(100) });
        Assert.AreEqual(12, hero.currATK);

        // leave battle, then start a new one
        BattleData.heroStats.Add(HeroData.FromHero(hero));
        var nextBattleHero = RestoreIntoNewBattle(MakeDefinition("Malzino", atk: 10, def: 5, agi: 8));

        Assert.AreEqual(12, nextBattleHero.currATK, "ATK should not reset to the definition's 10");
        Assert.AreEqual(12, nextBattleHero.baseATK);
        Assert.AreEqual(6, nextBattleHero.currDEF);
        Assert.AreEqual(13, nextBattleHero.currAGI);
        Assert.AreEqual(2, nextBattleHero.level);
    }

    [Test]
    public void SaveFile_RoundTripsAtkDefAgi()
    {
        var save = new SaveData();
        save.heroes.Add(new HeroSaveData { heroName = "Malzino", level = 3, baseATK = 14, baseDEF = 7, baseAGI = 18 });

        // same serializer SaveSystem uses, without touching the real save slots
        var loaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save, true));

        Assert.AreEqual(14, loaded.heroes[0].baseATK);
        Assert.AreEqual(7, loaded.heroes[0].baseDEF);
        Assert.AreEqual(18, loaded.heroes[0].baseAGI);
    }

    [Test]
    public void LeaveBattle_Save_Load_KeepsEveryStat()
    {
        var hero = MakeHero(atk: 14, def: 7, agi: 18);
        hero.currHP = 73; hero.currMP = 9; hero.maxHP = 120; hero.maxMP = 26;
        hero.experience = 10; hero.gold = 340; hero.level = 3; hero.expToNextLevel = 225;

        // leave battle -> pause-menu save -> JSON file -> load slot
        var save = new SaveData();
        save.heroes.Add(HeroSaveData.From(HeroData.FromHero(hero)));
        var loaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)).heroes[0].ToHeroData();

        Assert.AreEqual("Malzino", loaded.heroName);
        Assert.AreEqual(73, loaded.currHP);
        Assert.AreEqual(9, loaded.currMP);
        Assert.AreEqual(120, loaded.maxHP);
        Assert.AreEqual(26, loaded.maxMP);
        Assert.AreEqual(10, loaded.experience);
        Assert.AreEqual(340, loaded.gold);
        Assert.AreEqual(3, loaded.level);
        Assert.AreEqual(225, loaded.expToNextLevel);
        Assert.AreEqual(14, loaded.baseATK);
        Assert.AreEqual(7, loaded.baseDEF);
        Assert.AreEqual(18, loaded.baseAGI);
    }

    [Test]
    public void OldSaveWithoutAtkDefAgi_FallsBackToDefinitionStats()
    {
        // a save written before the fix has no baseATK/baseDEF/baseAGI fields
        const string oldJson = "{\"heroes\":[{\"heroName\":\"Malzino\",\"currHP\":80,\"currMP\":10,\"maxHP\":110," +
                               "\"maxMP\":23,\"experience\":5,\"gold\":40,\"level\":2,\"expToNextLevel\":150}]}";
        var old = JsonUtility.FromJson<SaveData>(oldJson).heroes[0];
        Assert.AreEqual(0, old.baseATK, "missing fields load as 0");

        BattleData.heroStats.Add(old.ToHeroData()); // same as loading a slot from the main menu
        var hero = RestoreIntoNewBattle(MakeDefinition("Malzino", atk: 10, def: 5, agi: 8));

        Assert.AreEqual(10, hero.currATK, "should use the definition, not 0");
        Assert.AreEqual(5, hero.currDEF);
        Assert.AreEqual(8, hero.currAGI);
        Assert.AreEqual(2, hero.level, "the rest of the save still loads");
        Assert.AreEqual(110, hero.maxHP);
    }

    // ---------- Final boss rewards ----------

    [Test]
    public void FinalBossWin_GivesRewardsExactlyOnce()
    {
        MakeRewardManager();
        var bm = Make<BattleManager>("BattleManager");
        BattleManager.Instance = bm;
        var hero = MakeHero();
        bm.heroes = new List<BaseHero> { hero };
        bm.enemies = new List<BaseEnemy> { MakeDeadEnemy(exp: 0, gold: 500) };
        BattleData.isFinalBoss = true;

        // The win check starts the slow-mo kill sequence; it should not hand out rewards itself
        bool over = (bool)typeof(BattleManager)
            .GetMethod("CheckBattleOver", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(bm, null);
        Assert.IsTrue(over);
        Assert.AreEqual(0, hero.gold, "no rewards before the kill sequence finishes");

        // Run the kill sequence to the end (Edit Mode doesn't advance coroutines on its own)
        var sequence = (IEnumerator)typeof(BattleManager)
            .GetMethod("BossKillSequence", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(bm, null);
        while (sequence.MoveNext()) { }

        Assert.AreEqual(500, hero.gold, "boss gold given once, not twice");
        Assert.AreEqual(1f, Time.timeScale, "slow motion is undone");
    }

    // ---------- Post-battle safety window ----------

    void RunPlayerSpawnerStart(float safeSeconds = 3f)
    {
        var spawner = Make<PlayerSpawner>("PlayerSpawner");
        spawner.player = new GameObject("Player");
        created.Add(spawner.player);
        spawner.heroDefinitions = new List<HeroDefinition>();
        spawner.postBattleSafeSeconds = safeSeconds;
        typeof(PlayerSpawner)
            .GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(spawner, null);
    }

    [Test]
    public void ReturningFromBattle_EnemiesIgnorePlayerForSafeWindow()
    {
        BattleData.playerReturnPosition = new Vector3(12, 0, 5); // where the fight started
        RunPlayerSpawnerStart(3f);

        float now = Time.time;
        Assert.IsTrue(OverworldEnemy.IsIgnoringPlayer(now), "safe right after returning");
        Assert.IsTrue(OverworldEnemy.IsIgnoringPlayer(now + 2.9f), "still safe just before 3s");
        Assert.IsFalse(OverworldEnemy.IsIgnoringPlayer(now + 3.01f), "enemies notice the player again after 3s");
    }

    [Test]
    public void NewGame_NoSafeWindow()
    {
        OverworldEnemy.ignorePlayerUntil = 999999f; // leftover from an earlier session
        BattleData.playerReturnPosition = Vector3.zero; // brand-new game, nowhere to return to
        RunPlayerSpawnerStart(3f);

        Assert.IsFalse(OverworldEnemy.IsIgnoringPlayer(Time.time));
    }
}
