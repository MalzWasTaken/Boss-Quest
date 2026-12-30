using UnityEngine;
using System.Collections;

public class BattleCameraController : MonoBehaviour
{
    public static BattleCameraController Instance;

    [Header("Orbit Settings")]
    public Transform orbitTarget; //empty gameobject center battlefield
    public float orbitRadius = 8f;
    public float orbitHeight = 3f;
    public float orbitSpeed = 20f; //degrees per second

    [Header("Focus Settings")]
    public float focusDistance = 4f;
    public float focusHeight = 2f;
    public float focusOffsetSide = 1.5f; //slight offset

    [Header("Boss Settings")]
    public float bossDistance = 14f;
    public float bossHeight = 6f;
    public float bossSideOffset = 2f;
    public float bossFOV = 70f;

    [Header("Boss Drift")]
    public float driftAmountX = 0.5f;   // how far left/right
    public float driftAmountY = 0.3f;   // how far up/down
    public float driftSpeedX = 0.4f;    // cycles per second-ish (lower = slower)
    public float driftSpeedY = 0.25f;   // different from X so it doesn't loop obviously

    [Header("Planning Camera (over the shoulder)")]
    [Tooltip("While a hero picks their action, the camera sits behind their shoulder instead of orbiting.")]
    public bool useShoulderCamDuringPlanning = true;
    public float shoulderBack = 3.6f;      // how far behind the hero
    public float shoulderSide = 1.7f;      // how far to the hero's right (puts the hero on the left of the screen)
    public float shoulderHeight = 1.55f;    // camera height above the hero's feet
    [Range(0f, 1f)] public float shoulderLookToEnemies = 0.55f; // 0 = look at the hero, 1 = look at the enemies
    public float shoulderLookSide = 1.2f;  // aim a little right of the hero-enemy line, leaving the right side for the menu
    public float shoulderLookHeight = 0.45f;
    public float shoulderGlideTime = 0.45f;
    public float shoulderSwayAmount = 0.18f;
    public float shoulderSwaySpeed = 0.35f;

    [Header("Action Camera (execution phase)")]
    [Tooltip("On: moving, cinematic shots while actions play out. Off: the original fixed shots.")]
    public bool useActionCamera = true;
    public float actionGlideTime = 0.35f;     // how long the camera takes to reach each new shot
    public float actionShotLength = 2.6f;     // how long the slow push-in lasts
    [Header("  Attacks (always from behind the hero)")]
    [Tooltip("Hero attacking: behind the attacker. Enemy attacking: behind the hero being hit.")]
    public float behindDistance = 3.0f;      // how far behind the hero
    public float behindSide = 1.3f;          // off to the shoulder on the outside of the battlefield
    public float behindHeight = 1.6f;
    public float behindLookHeight = 0.8f;
    [Range(0f, 1f)] public float behindLookBias = 0.75f;   // 0 = look at the hero, 1 = look at the enemy
    [Tooltip("Gentle handheld drift during attack shots (the planning camera uses shoulderSwayAmount)")]
    public float attackSwayAmount = 0.07f;
    public float attackSwaySpeed = 0.28f;
    public float behindPushIn = 0f;          // 0 = the shot holds still; raise it for a slow creep toward the enemy
    [Header("  Healing and defending (front-on)")]
    public float supportDistance = 3.0f;
    public float supportHeight = 1.3f;
    public float supportLookHeight = 0.9f;
    public float supportOrbitDegrees = 14f;   // slow drift around the hero during the shot
    [Header("  Hit shake")]
    public float hitShake = 0.07f;
    public float critShake = 0.16f;
    public float shakeTime = 0.22f;

    private Vector3 shakeBase, lastShaken;
    private float shakeAmount, shakeTimeLeft, shakeTotal;
    private bool shaking;

    private bool isPlanningShot = false;
    private bool planningShotSettled = false;
    private Vector3 planningPos;
    private Vector3 planningLook;

    private Vector3 bossBasePosition;
    private Quaternion bossBaseRotation;
    private bool bossCamReady = false;
    private float currentAngle = 0f;
    private bool isOrbiting;
    private bool isFocusing = false;


    void Start()
    {
        if (BattleData.isFinalBoss)
        {
            SetupBossCamera();
        }
    }

    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        if (BattleData.isFinalBoss)
        {
            if(bossCamReady && !isFocusing) ApplyBossDrift();
            return;
        }

        if (isPlanningShot)
        {
            if (planningShotSettled) ApplyPlanningSway();
            return;
        }

        if (isOrbiting)
        {
            currentAngle += orbitSpeed * Time.deltaTime;
            float rad = currentAngle * Mathf.Deg2Rad;
           Vector3 offset = new Vector3(
                Mathf.Sin(rad) * orbitRadius,
                orbitHeight,
                Mathf.Cos(rad) * orbitRadius
           );

            transform.position = orbitTarget.position + offset;
            transform.LookAt(orbitTarget.position + Vector3.up * -1f);
        }
    }

    void ApplyBossDrift()
    {
        // Different frequencies on each axis so motion never loops obviously
        float xOffset = Mathf.Sin(Time.time * driftSpeedX * Mathf.PI * 2f) * driftAmountX;
        float yOffset = Mathf.Sin(Time.time * driftSpeedY * Mathf.PI * 2f) * driftAmountY;

        Vector3 targetPos = bossBasePosition + transform.right * xOffset + transform.up * yOffset;
        transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * 3f);
    }

    public void StartOrbiting()
    {
        if(BattleData.isFinalBoss) return;
        isPlanningShot = false;
        StopAllCoroutines();   // a held action shot would otherwise fight the orbit
        isOrbiting = true;
    }

    public void StopOrbiting()
    {
        isOrbiting = false;
    }

    // Over-the-shoulder shot of the hero who is choosing an action.
    // Returns false (and leaves the camera alone) in the boss fight or when switched off.
    public bool FocusPlanning(BaseHero hero)
    {
        if (BattleData.isFinalBoss || !useShoulderCamDuringPlanning || hero == null) return false;
        if (!TryGetShoulderShot(hero, out Vector3 pos, out Vector3 look)) return false;

        isOrbiting = false;
        isFocusing = false;
        isPlanningShot = true;
        planningShotSettled = false;
        planningPos = pos;
        planningLook = look;
        StopAllCoroutines();
        StartCoroutine(GlideToPlanningShot(shoulderGlideTime));
        return true;
    }

    // Where the camera goes for a hero's planning shot
    public bool TryGetShoulderShot(BaseHero hero, out Vector3 camPos, out Vector3 lookAt)
    {
        camPos = lookAt = Vector3.zero;
        if (hero == null || BattleManager.Instance == null) return false;

        Vector3 enemyCentre = Vector3.zero;
        int count = 0;
        foreach (var e in BattleManager.Instance.enemies)
            if (e != null && e.IsAlive) { enemyCentre += e.transform.position; count++; }
        if (count == 0) return false;
        enemyCentre /= count;

        Vector3 heroPos = hero.transform.position;
        Vector3 toEnemies = enemyCentre - heroPos;
        toEnemies.y = 0f;
        if (toEnemies.sqrMagnitude < 0.0001f) return false;
        Vector3 forward = toEnemies.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);   // the hero's right, facing the enemies

        camPos = heroPos - forward * shoulderBack + right * shoulderSide + Vector3.up * shoulderHeight;
        lookAt = Vector3.Lerp(heroPos, enemyCentre, shoulderLookToEnemies)
               + right * shoulderLookSide + Vector3.up * shoulderLookHeight;
        return true;
    }

    IEnumerator GlideToPlanningShot(float duration)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Quaternion endRot = Quaternion.LookRotation(planningLook - planningPos, Vector3.up);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            transform.position = Vector3.Lerp(startPos, planningPos, k);
            transform.rotation = Quaternion.Slerp(startRot, endRot, k);
            yield return null;
        }
        transform.position = planningPos;
        transform.rotation = endRot;
        planningShotSettled = true;
    }

    // A slow handheld-style drift while the hero decides, so the shot isn't dead still
    void ApplyPlanningSway()
    {
        Vector3 right = transform.right, up = transform.up;
        float x = Mathf.Sin(Time.time * shoulderSwaySpeed * Mathf.PI * 2f) * shoulderSwayAmount;
        float y = Mathf.Sin(Time.time * shoulderSwaySpeed * 0.7f * Mathf.PI * 2f) * shoulderSwayAmount * 0.5f;
        transform.position = planningPos + right * x + up * y;
        transform.LookAt(planningLook);
    }

    public void EndFocus()
    {
        isPlanningShot = false;
        isFocusing = false;
        if(BattleData.isFinalBoss) SetupBossCamera();
    }

    public void FocusOn(Combatant attacker, Combatant target, bool introShot = false)
    {
        isPlanningShot = false;
        if (BattleData.isFinalBoss)
        {
            isFocusing = true;
            StopAllCoroutines();
            StartCoroutine(SnapToBossBase(0.2f));
            return;
        } 
        isOrbiting = false;
        isFocusing = true;
        StopAllCoroutines();
        if (useActionCamera && attacker != null && target != null)
            StartCoroutine(AttackShot(attacker, target));
        else
            StartCoroutine(FocusRoutine(attacker, target, introShot));
    }

    // ---------- action camera ----------

    // Defending: a close, front-on shot of the hero bracing
    public void FocusOnDefend(Combatant defender)
    {
        isPlanningShot = false;
        if (BattleData.isFinalBoss || defender == null) return;
        if (!useActionCamera) { StartOrbiting(); return; }
        isOrbiting = false;
        isFocusing = true;
        StopAllCoroutines();
        StartCoroutine(SupportShot(defender));
    }

    // A camera shake on impact. Called by DamageNumberSpawner whenever damage lands.
    public void Shake(bool crit)
    {
        if (!useActionCamera) return;
        float amount = crit ? critShake : hitShake;
        if (amount <= 0f || shakeTime <= 0f) return;
        float stillShaking = shaking ? shakeAmount * (shakeTimeLeft / Mathf.Max(shakeTotal, 0.0001f)) : 0f;
        if (!shaking) { shakeBase = transform.position; lastShaken = transform.position; }
        shaking = true;
        shakeAmount = Mathf.Max(amount, stillShaking);   // a second hit never weakens a shake already going
        shakeTimeLeft = shakeTotal = shakeTime;
    }

    void LateUpdate()
    {
        if (!shaking) return;
        // if a shot moved the camera this frame, shake around its new spot
        if ((transform.position - lastShaken).sqrMagnitude > 0.000001f) shakeBase = transform.position;

        shakeTimeLeft -= Time.unscaledDeltaTime;
        if (shakeTimeLeft <= 0f)
        {
            shaking = false;
            transform.position = shakeBase;
            return;
        }
        float fade = shakeTimeLeft / shakeTotal;
        Vector3 offset = (transform.right * Random.Range(-1f, 1f) + transform.up * Random.Range(-1f, 1f)) * shakeAmount * fade;
        transform.position = shakeBase + offset;
        lastShaken = transform.position;
    }

    // Over a hero's shoulder, looking at the enemy they are fighting. Used both when the hero
    // attacks (behind the attacker) and when an enemy attacks them (behind the one being hit).
    public void GetBehindHeroShot(Vector3 heroPos, Vector3 enemyPos, Vector3 battleCentre,
                                  out Vector3 camPos, out Vector3 lookAt, out Vector3 pushDir)
    {
        Vector3 dir = enemyPos - heroPos; dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        // pick the shoulder on the outside of the battlefield so nobody blocks the shot
        Vector3 outward = heroPos - battleCentre; outward.y = 0f;
        if (outward.sqrMagnitude > 0.0001f && Vector3.Dot(side, outward) < 0f) side = -side;

        camPos = heroPos - dir * behindDistance + side * behindSide + Vector3.up * behindHeight;
        lookAt = Vector3.Lerp(heroPos, enemyPos, behindLookBias) + Vector3.up * behindLookHeight;
        pushDir = (lookAt - camPos).normalized;
    }

    Vector3 BattleCentre()
    {
        if (orbitTarget != null) return orbitTarget.position;
        Vector3 c = Vector3.zero; int n = 0;
        if (BattleManager.Instance != null)
        {
            foreach (var h in BattleManager.Instance.heroes) if (h != null) { c += h.transform.position; n++; }
            foreach (var e in BattleManager.Instance.enemies) if (e != null) { c += e.transform.position; n++; }
        }
        return n > 0 ? c / n : transform.position;
    }

    // Always shot from behind whichever side is the player's
    IEnumerator AttackShot(Combatant attacker, Combatant target)
    {
        Combatant hero = attacker is BaseHero ? attacker : target;
        Combatant other = hero == attacker ? target : attacker;
        GetBehindHeroShot(hero.transform.position, other.transform.position, BattleCentre(),
                          out Vector3 pos, out Vector3 look, out Vector3 push);
        yield return MovingShot(pos, look, push * behindPushIn, null, attackSwayAmount);
    }

    // Front-on shot of a hero (healing or defending), drifting slowly around them
    IEnumerator SupportShot(Combatant subject)
    {
        Vector3 facing = BattleCentre() - subject.transform.position; facing.y = 0f;
        if (BattleManager.Instance != null)
        {
            // face the hero from the enemies' side
            Vector3 enemyCentre = Vector3.zero; int n = 0;
            foreach (var e in BattleManager.Instance.enemies) if (e != null && e.IsAlive) { enemyCentre += e.transform.position; n++; }
            if (n > 0) { facing = enemyCentre / n - subject.transform.position; facing.y = 0f; }
        }
        if (facing.sqrMagnitude < 0.0001f) facing = Vector3.forward;
        facing.Normalize();

        Vector3 centre = subject.transform.position;
        Vector3 look = centre + Vector3.up * supportLookHeight;
        Vector3 Pos(float degrees) => centre + Quaternion.Euler(0f, degrees, 0f) * facing * supportDistance + Vector3.up * supportHeight;

        yield return MovingShot(Pos(-supportOrbitDegrees * 0.5f), look, Vector3.zero,
                                t => Pos(Mathf.Lerp(-supportOrbitDegrees * 0.5f, supportOrbitDegrees * 0.5f, t)));
    }

    // Glide to a shot, then keep moving: a straight push-in, or a custom path (0..1 over the shot)
    IEnumerator MovingShot(Vector3 startPos, Vector3 lookAt, Vector3 push, System.Func<float, Vector3> path, float sway = 0f)
    {
        Vector3 fromPos = transform.position;
        Quaternion fromRot = transform.rotation;
        Quaternion toRot = Quaternion.LookRotation(lookAt - startPos, Vector3.up);
        for (float t = 0f; t < actionGlideTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / actionGlideTime);
            transform.position = Vector3.Lerp(fromPos, startPos, k);
            transform.rotation = Quaternion.Slerp(fromRot, toRot, k);
            yield return null;
        }
        // sway around the shot's own left/right and up/down, fixed so it doesn't feed back on itself
        Quaternion basis = Quaternion.LookRotation(lookAt - startPos, Vector3.up);
        Vector3 right = basis * Vector3.right, up = basis * Vector3.up;
        float phase = Random.value * 10f;   // so back-to-back shots don't sway in lockstep

        // holds (and keeps swaying) until the next shot takes over
        for (float t = 0f; ; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / actionShotLength);
            float eased = 1f - (1f - k) * (1f - k);   // eases out so it settles
            Vector3 pos = path != null ? path(k) : startPos + push * eased;
            transform.position = pos + SwayOffset(t, phase, sway, right, up);
            transform.LookAt(lookAt);
            if (path != null && k >= 1f && sway <= 0f) yield break;
            yield return null;
        }
    }

    // A slow figure-of-eight drift that fades in over the first 0.4 s so the shot doesn't jolt
    public Vector3 SwayOffset(float t, float phase, float amount, Vector3 right, Vector3 up)
    {
        if (amount <= 0f) return Vector3.zero;
        float fadeIn = Mathf.SmoothStep(0f, 1f, t / 0.4f);
        float w = attackSwaySpeed * Mathf.PI * 2f;
        float x = Mathf.Sin((t + phase) * w) * amount;
        float y = Mathf.Sin((t + phase) * w * 0.7f) * amount * 0.5f;
        return (right * x + up * y) * fadeIn;
    }

    IEnumerator SnapToBossBase(float duration)
    {
        if (!bossCamReady) yield break;
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            transform.position = Vector3.Lerp(startPos, bossBasePosition, t);
            transform.rotation = Quaternion.Slerp(startRot, bossBaseRotation, t);
            yield return null;
        }
        transform.position = bossBasePosition;
        transform.rotation = bossBaseRotation;
    }

    public void FocusOnDefeatedBoss()
    {
        isPlanningShot = false;
        isFocusing = true; // pause any drift
        StopAllCoroutines();
        StartCoroutine(DefeatedBossRoutine());
    }

    IEnumerator DefeatedBossRoutine()
    {
        Transform boss = null;
        if (BattleManager.Instance != null && BattleManager.Instance.enemies.Count > 0)
            boss = BattleManager.Instance.enemies[0].transform;
        if (boss == null) yield break;

        Vector3 startPos = transform.position;
        Vector3 directionToBoss = (boss.position - orbitTarget.position).normalized;
        Vector3 targetPos = boss.position
            - directionToBoss * 6f
            + Vector3.up * 3f;

        float duration = 2f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime; // unscaled so slow-mo doesn't slow the camera too
            float t = elapsed / duration;
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            transform.LookAt(boss.position + Vector3.up * 1f);
            yield return null;
        }
    }

    IEnumerator FocusRoutine(Combatant attacker, Combatant target, bool introShot = false)
    {
        Transform hero = attacker is BaseHero ? attacker.transform : target.transform;
        Transform enemy = attacker is BaseEnemy ? attacker.transform : target.transform;

        Vector3 directionToEnemy = (enemy.position - hero.position).normalized;
        Vector3 sideOffset = Vector3.Cross(directionToEnemy, Vector3.up) * focusOffsetSide;
        Vector3 camPos;

        
            camPos = hero.position
                - directionToEnemy * focusDistance
                + Vector3.up * focusHeight
                + sideOffset;
      

        transform.position = camPos;
        transform.LookAt(enemy.position + Vector3.up * -0.5f);

        yield return null;
    }

    public void FocusIntro(Combatant enemy)
    {
        isPlanningShot = false;
        if (BattleData.isFinalBoss) return;
        isOrbiting = false;
        isFocusing = true;
        StopAllCoroutines();
        StartCoroutine(IntroRoutine(enemy));
    }

    IEnumerator IntroRoutine(Combatant enemy)
    {
        Vector3 heroCenter = Vector3.zero;
        foreach (var hero in BattleManager.Instance.heroes)
            heroCenter += hero.transform.position;
        heroCenter /= BattleManager.Instance.heroes.Count;

        Vector3 directionToEnemy = (enemy.transform.position - heroCenter).normalized;

        // Hero side but pushed closer toward the enemy
        Vector3 camPos = enemy.transform.position
            - directionToEnemy * (8 * 0.7f)  // closer than normal
            + Vector3.up * 3;

        transform.position = camPos;
        transform.LookAt(enemy.transform.position + Vector3.up * -0.5f);

        yield return null;
    }
    public void FocusOnHeal(Combatant target)
    {
        isPlanningShot = false;
        if (BattleData.isFinalBoss)
        {
            isFocusing = true;
            return;
        }
        isOrbiting = false;
        isFocusing = true;
        StopAllCoroutines();
        if (useActionCamera && target != null) StartCoroutine(SupportShot(target));
        else StartCoroutine(HealFocusRoutine(target));
    }



    IEnumerator HealFocusRoutine(Combatant target)
    {
        // Position on the enemy side looking at the hero
        Vector3 enemySide = Vector3.zero;
        foreach (var enemy in BattleManager.Instance.enemies)
        {
            if (enemy.IsAlive)
            {
                enemySide = enemy.transform.position;
                break;
            }
        }

        Vector3 directionToHero = (target.transform.position - enemySide).normalized;
        Vector3 camPos = target.transform.position
            - directionToHero * focusDistance
            + Vector3.up * focusHeight;

        transform.position = camPos;
        transform.LookAt(target.transform.position + Vector3.up * -0.5f);

        yield return null;
    }

    void SetupBossCamera()
    {
        isOrbiting = false;

        // Find the boss — assume it's the first living enemy in the formation
        Transform boss = null;
        if (BattleManager.Instance != null && BattleManager.Instance.enemies.Count > 0)
            boss = BattleManager.Instance.enemies[0].transform;

        if (boss == null || orbitTarget == null) return;

        // Direction from heroes to boss (use orbitTarget as battlefield center)
        Vector3 directionToBoss = (boss.position - orbitTarget.position).normalized;

        // Position behind the heroes' side, pulled back and raised
        Vector3 camPos = orbitTarget.position
            - directionToBoss * bossDistance
            + Vector3.up * bossHeight
            + Vector3.Cross(directionToBoss, Vector3.up) * bossSideOffset;

        transform.position = camPos;
        Vector3 lookPoint = boss.position - directionToBoss * 2f; // 2 units in front of boss
        lookPoint.y = boss.position.y; // ground level (or wherever the boss's feet are)
        transform.LookAt(lookPoint);

        if (Camera.main != null)
            Camera.main.fieldOfView = bossFOV;

        bossBasePosition = transform.position;
        bossBaseRotation = transform.rotation;
        bossCamReady = true;
    }
}