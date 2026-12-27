using UnityEngine;
using System.Collections.Generic;

public class PlayerSpawner : MonoBehaviour
{
    public GameObject player;
    public List <HeroDefinition> heroDefinitions;

    [Tooltip("Seconds after returning to the overworld (after a battle or loading a save) where enemies ignore the player")]
    public float postBattleSafeSeconds = 3f;

    private bool positionApplied = false;

    void Start()
    {
        Debug.Log($"PlayerSpawner: returnPosition = {BattleData.playerReturnPosition}");

        // Returning to a saved spot (after a battle or loading a save): give the player time to walk away
        OverworldEnemy.ignorePlayerUntil = BattleData.playerReturnPosition != Vector3.zero
            ? Time.time + postBattleSafeSeconds
            : 0f;
        
        if(BattleData.heroStats.Count == 0)
        {
            foreach(var def in heroDefinitions)
            {
                BattleData.heroStats.Add(new HeroData
                {
                    heroName = def.heroName,
                    currHP = def.maxHP,
                    maxHP = def.maxHP,
                    currMP = def.maxMP,
                    maxMP = def.maxMP,
                    level = 1,
                    expToNextLevel = def.expToNextLevel,
                    baseATK = def.baseATK,
                    baseDEF = def.baseDEF,
                    baseAGI = def.baseAGI
                });
            }
        }
    }    

    void LateUpdate()
    {
        if (positionApplied) return;
        if (BattleData.playerReturnPosition != Vector3.zero)
        {
            player.transform.position = BattleData.playerReturnPosition;
            Debug.Log($"[PlayerSpawner] Set hero position to {player.transform.position}");
        }

        positionApplied = true;
    }
}
       
