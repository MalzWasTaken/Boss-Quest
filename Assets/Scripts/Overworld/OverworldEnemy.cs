using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using System.Collections;

public class OverworldEnemy : MonoBehaviour
{
    [Header("Formations")]
    public List<BattleFormation> possibleFormations; // assign 1 or more formations

    [Header("Detection")]
    public float detectionRange = 8f;
    public float wanderRadius = 5f;
    public float chaseSpeed = 4f;
    public float wanderSpeed = 2f;
    public float triggerDistance = 1.4f;

    public Transform player;
    private NavMeshAgent agent;

    // After a battle the player gets a few seconds where enemies won't chase or start a fight
    // (set by PlayerSpawner when the overworld loads)
    public static float ignorePlayerUntil = 0f;
    public static bool IsIgnoringPlayer(float now) => now < ignorePlayerUntil;
    private Vector3 wanderTarget;
    private bool battleTriggered = false;

    private Animator animator;
    public string roamBool = "isRoaming";
    public string chaseBool = "isChasing";

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        SetNewWanderTarget();

        if (BattleData.defeatedEnemyIDs.Contains(gameObject.name))
            gameObject.SetActive(false);
    }

    void Update()
    {
        if (battleTriggered || player == null) return;

        float distance = Vector3.Distance(transform.position, player.position);
        bool ignoringPlayer = IsIgnoringPlayer(Time.time);

        if (distance < detectionRange && !ignoringPlayer)
        {      
            SetChasing(true);
            SetWalking(false);
            agent.speed = chaseSpeed;
            agent.SetDestination(player.position);
            agent.updateRotation = true;
        }
        else
        {
            SetChasing(false);
            SetWalking(true);
            agent.speed = wanderSpeed;
            if (agent.remainingDistance < 1f)
                SetNewWanderTarget();
        }

        if (distance <= triggerDistance && !ignoringPlayer)
            TriggerBattle();
    }

    void SetNewWanderTarget()
    {
        Vector3 randomDir = Random.insideUnitSphere * wanderRadius + transform.position;
        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomDir, out hit, wanderRadius, NavMesh.AllAreas))
            wanderTarget = hit.position;
        agent.SetDestination(wanderTarget);
    }

    void TriggerBattle()
    {
        if (possibleFormations == null || possibleFormations.Count == 0)
        {
            Debug.LogWarning("No formations assigned to " + gameObject.name);
            return;
        }

        battleTriggered = true;
        Time.timeScale = 0f;

        // Clear previously defeated enemies
        BattleData.defeatedEnemyIDs.Clear();

        // Pick a random formation
        BattleFormation formation = possibleFormations[Random.Range(0, possibleFormations.Count)];

        BattleData.enemiesToSpawn.Clear();
        foreach (var enemy in formation.enemies)
            BattleData.enemiesToSpawn.Add(enemy);

        BattleData.returnScene = "Overworld";
        BattleData.triggeredEnemyID = gameObject.name;
        BattleData.isFinalBoss = formation.isFinalBoss;
        BattleData.playerReturnPosition = player.position;
        Debug.Log($"[OverworldEnemy] Set playerReturnPosition to {player.position}, player ref = {player.name}");

        if (formation.isFinalBoss)
            AudioManager.Instance?.PlayBossMusic();
        else
            AudioManager.Instance?.PlayBattleMusic();
        string sceneToLoad = formation.isFinalBoss ? "BossScene" : "BattleScene";
        var loadOp = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneToLoad);
        loadOp.allowSceneActivation = false;

        WarpEffect.Instance.TriggerWarp(() =>
        {
            Time.timeScale = 1f;
            loadOp.allowSceneActivation = true;
        });
    }

    public void SetWalking(bool value) => animator?.SetBool(roamBool, value);
    public void SetChasing(bool value) => animator?.SetBool(chaseBool, value);
}