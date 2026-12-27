using System.Collections.Generic;
using UnityEngine;
public static class BattleData
{
    public static List<EnemyDefinition> enemiesToSpawn = new List<EnemyDefinition>();
    public static List<BattleFormation> possibleFormations = new List<BattleFormation>();
    public static string returnScene = "Overworld";
    public static string gameOverScene = "MainMenu";
    public static string triggeredEnemyID = "";
    public static Vector3 playerReturnPosition;
    public static List<HeroData> heroStats = new List<HeroData>();
    public static List<string> defeatedEnemyIDs = new List<string>();
    public static bool isFinalBoss = false;
    public static bool hasShownIntro = false;
}

public class HeroData
{
    public string heroName;
    public float currHP;
    public float currMP;
    public float maxHP;
    public float maxMP;
    public int experience;
    public int gold;
    public int level;
    public int expToNextLevel;
    // ATK/DEF/AGI grow on level-up, so they must persist too (0 = not saved, e.g. old save files)
    public float baseATK;
    public float baseDEF;
    public float baseAGI;

    // Snapshot a hero's stats when leaving a battle (add new persistent stats here)
    public static HeroData FromHero(BaseHero hero) => new HeroData
    {
        heroName = hero.combatantName,
        currHP = hero.currHP,
        currMP = hero.currMP,
        maxHP = hero.maxHP,
        maxMP = hero.maxMP,
        experience = hero.experience,
        gold = hero.gold,
        level = hero.level,
        expToNextLevel = hero.expToNextLevel,
        baseATK = hero.baseATK,
        baseDEF = hero.baseDEF,
        baseAGI = hero.baseAGI
    };
}