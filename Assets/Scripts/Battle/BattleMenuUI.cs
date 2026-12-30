using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using System.Collections;
using UnityEngine.EventSystems;

public enum MenuState
{
    ActionSelect,
    AbilitySelect,
    ItemSelect,
    EnemySelect,
    AllySelect,
    Inactive
}

public class BattleMenuUI : MonoBehaviour
{
    public GameObject actionPanel; //Attack / abilitiy / item / defend
    public GameObject abilityPanel; //List of ablities
    public GameObject itemPanel; //List of items
    public GameObject enemyPanel; //Enemy select

    public GameObject allyPanel; //ally select

    public GameObject heroStatusPanel;

    public GameObject buttonPrefab;

    public TMP_Text statusText;

    public BattleAction attackAction;
    public BattleAction defendAction;

    public Button abilitiesButton;


    private MenuState state;
    private BattleAction pendingAction; //holds chosen action
    
    private BaseHero currentHero;

    public Button runButton;

    [Header("New slanted battle menu (B2)")]
    [Tooltip("On: the new slanted gold menu with the triangle from the hero. Off: the original menu.")]
    public bool useStyledMenu = true;
    [Tooltip("How the triangle ends at the hero. Can be changed while playing.")]
    public StyledBattleMenu.TipStyle triangleTip = StyledBattleMenu.TipStyle.InkedPoint;
    [Tooltip("Nudge where the triangle's point lands on the hero, in menu pixels (X: + right, Y: + up). Can be changed while playing.")]
    public Vector2 trianglePointOffset = Vector2.zero;
    [Tooltip("How solid the gold menu panel and triangle are. Text and the selected option stay solid. Can be changed while playing.")]
    [Range(0.2f, 1f)] public float panelOpacity = 0.65f;
    private StyledBattleMenu styledMenu;
    public StyledBattleMenu StyledMenu => styledMenu;
    public BaseHero CurrentHero => currentHero;

    public void ShowForHero(BaseHero hero)
    {
        currentHero = hero;
        if (useStyledMenu)
        {
            ShowStyledMenu(hero);
            return;
        }
        statusText.text = $"{hero.combatantName} is deciding...";

        //grey out abilities button if none
        abilitiesButton.interactable = hero.abilities != null && hero.abilities.Count > 0;
        runButton.interactable = !BattleData.isFinalBoss;
        SetState(MenuState.ActionSelect);
    }

    void ShowStyledMenu(BaseHero hero)
    {
        EnsureStyledMenu();
        // the old panels and the big status box make way for the new menu and party cards
        SetState(MenuState.Inactive);
        HideOldStatusPanel();
        BattleCameraController.Instance?.FocusPlanning(hero);
        if (statusText != null) statusText.text = "";
        styledMenu.ShowForHero(hero);
    }

    void Awake()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (GetComponent<BattleCaptureTool>() == null) gameObject.AddComponent<BattleCaptureTool>();   // F9: clean renders
#endif
        EnemyIndicator.hideAll = useStyledMenu;   // no floating names or 3D diamonds with the new menu
    }

    void OnDestroy()
    {
        if (styledMenu != null) Destroy(styledMenu.gameObject);
    }

    void SetState(MenuState newState)
    {
        state = newState;

        //hide all panels first
        if (actionPanel != null) actionPanel.SetActive(false);
        if (abilityPanel != null) abilityPanel.SetActive(false);
        if (itemPanel != null) itemPanel.SetActive(false);
        if (enemyPanel != null) enemyPanel.SetActive(false);
        if (allyPanel != null) allyPanel.SetActive(false);

        switch (state)
        {
            case MenuState.ActionSelect:
                actionPanel.SetActive(true);
                break;
            case MenuState.AbilitySelect:
                abilityPanel.SetActive(true);
                break;
            case MenuState.ItemSelect:
                itemPanel.SetActive(true);
                break;
            case MenuState.AllySelect:
                allyPanel.SetActive(true);
                BuildAllyList();
                break;
            case MenuState.EnemySelect:
                enemyPanel.SetActive(true);
                BuildEnemyList();
                break;
        }
    }

    //action menu buttons
    public void OnAttackPressed()
    {
        Debug.Log("Attack button pressed!");
        pendingAction = attackAction;
        SetState(MenuState.EnemySelect);
    }

    public void OnAbilityPressed()
    {
        SetState(MenuState.AbilitySelect);
        BuildAbilityList(currentHero);
    }

    public void OnItemPressed()
    {
        SetState(MenuState.ItemSelect);
        BuildItemList();
    }

    public void OnDefendPressed()
    {
        SetState(MenuState.Inactive);
        
        BattleManager.Instance.OnActionConfirmed(defendAction, null);
    }

    public void OnRunPressed()
    {
        if (BattleData.isFinalBoss)
        {
            BattleLogUI.Instance?.AddMessage("There is no escape!");
            return;
        }

        SetState(MenuState.Inactive);

        if (Random.value > 0.5f)
        {
            BattleLogUI.Instance?.AddMessage("Successfully fled the battle!");
            StartCoroutine(RunSuccess());
            // load overworld scene etc
        }
        else
        {
            BattleLogUI.Instance?.AddMessage("Couldn't escape!");
            StartCoroutine(RunFailed());
        }
    }

    IEnumerator RunSuccess()
    {
        yield return new WaitForSeconds(1.5f);
        AudioManager.Instance?.PlayOverworldMusic();
        

        BattleData.heroStats.Clear();
        foreach (var hero in BattleManager.Instance.heroes)
        {
            BattleData.heroStats.Add(HeroData.FromHero(hero));
        }
        BattleData.enemiesToSpawn.Clear();
        UnityEngine.SceneManagement.SceneManager.LoadScene(BattleData.returnScene);
    }

    IEnumerator RunFailed()
    {
        yield return new WaitForSeconds(1.2f);
        BattleManager.Instance.OnActionConfirmed(null,null);
    }

    public void ClearStatusText()
    {
        if (statusText != null) statusText.text = "";
    }

    //abilty and item submenus
    public void OnAbilitySelected(BattleAction ability)
    {
        pendingAction = ability;
        if(ability.targetsAllies)
        SetState(MenuState.AllySelect);
        else
        SetState(MenuState.EnemySelect);
    }

    public void OnItemSelected(BattleAction item)
    {
        pendingAction = item;
        SetState(MenuState.EnemySelect);
    }


    //enemy select

    public void OnEnemySelected(BaseEnemy enemy)
    {
        Debug.Log($"Enemy selected: {enemy.combatantName}");
        statusText.text = "";
        SetState(MenuState.Inactive);
        BattleManager.Instance?.OnActionConfirmed(pendingAction, enemy);
        
    }

    public void OnAllySelected(BaseHero hero)
    {
        Debug.Log($"Ally selected: {hero.combatantName}");
        statusText.text = "";
        SetState(MenuState.Inactive);
        BattleManager.Instance?.OnActionConfirmed(pendingAction, hero);
    }

    //back button
    public void OnBackPressed()
    {
        switch (state)
        {
            case MenuState.AbilitySelect:
            case MenuState.ItemSelect:
            HideAllIndicators();
                SetState(MenuState.ActionSelect); //back one level
                break;
            case MenuState.EnemySelect:
            //go back to where we came from
            HideAllIndicators();
               SetState(MenuState.ActionSelect);
               break;
            case MenuState.AllySelect:
            HideAllIndicators();
                SetState(MenuState.ActionSelect);
                break;
        }
    }

    void BuildAbilityList(BaseHero hero)
{
    List<GameObject> toDestroy = new List<GameObject>();
    foreach (Transform child in abilityPanel.transform)
        if (child.name != "OUTLINE" && child.name != "BACKBUTTON")
            toDestroy.Add(child.gameObject);
    foreach (GameObject obj in toDestroy)
        DestroyImmediate(obj);

    if (hero.abilities == null || hero.abilities.Count == 0)
    {
        SetState(MenuState.ActionSelect);
        return;
    }

    foreach (BattleAction action in hero.abilities)
    {
        GameObject btn = Instantiate(buttonPrefab, abilityPanel.transform);
        btn.GetComponentInChildren<TMP_Text>().text = action.actionName;
        btn.GetComponent<Button>().interactable = hero.currMP >= action.mpCost;

        BattleAction actionRef = action;
        btn.GetComponent<Button>().onClick.AddListener(() => OnAbilitySelected(actionRef));
    }
}


    public void BuildEnemyList()
    {
        List<GameObject> toDestroy = new List<GameObject>();
        foreach (Transform child in enemyPanel.transform)
        if (child.name != "OUTLINE" && child.name != "BACKBUTTON")
        toDestroy.Add(child.gameObject);

        foreach (GameObject obj in toDestroy)
            DestroyImmediate(obj);

        foreach (BaseEnemy enemy in BattleManager.Instance.GetLivingEnemies())
        {
            GameObject btn = Instantiate(buttonPrefab, enemyPanel.transform);
            btn.GetComponentInChildren<TMP_Text>().text = enemy.combatantName;

            BaseEnemy enemyRef = enemy;

            EnemyIndicator indicator = enemy.GetComponent<EnemyIndicator>();
            Debug.Log($"Enemy: {enemy.combatantName}, Indicator: {indicator}");

            // Hover events
            EventTrigger trigger = btn.AddComponent<EventTrigger>();

            EventTrigger.Entry enterEntry = new EventTrigger.Entry();
            enterEntry.eventID = EventTriggerType.PointerEnter;
            enterEntry.callback.AddListener((_) =>
            {
                Debug.Log("Hovering over enemy button");
                HideAllIndicators();
                if (indicator != null) indicator.ShowIndicator();
                else Debug.Log("Indicator is null");
            });
            trigger.triggers.Add(enterEntry);

            EventTrigger.Entry exitEntry = new EventTrigger.Entry();
            exitEntry.eventID = EventTriggerType.PointerExit;
            exitEntry.callback.AddListener((_) =>
            {
                if (indicator != null)
                {
                    indicator.HideIndicator();
                    indicator.ShowNameOnly();
                }
            });
            trigger.triggers.Add(exitEntry);

            btn.GetComponent<Button>().onClick.AddListener(() => { HideAllIndicators();OnEnemySelected(enemyRef);});
        }
    }

    void HideAllIndicators()
    {
        foreach (var enemy in BattleManager.Instance.GetLivingEnemies())
        {
            EnemyIndicator indicator = enemy.GetComponent<EnemyIndicator>();
            if (indicator != null) indicator.HideIndicator();
        }
    }

    public void BuildAllyList()
    {
        Debug.Log($"Living allies: {BattleManager.Instance?.GetLivingHeroes().Count}");
        List<GameObject> toDestroy = new List<GameObject>();
        foreach (Transform child in allyPanel.transform)
        if (child.name != "OUTLINE" && child.name != "BACKBUTTON")
        toDestroy.Add(child.gameObject);

        foreach (GameObject obj in toDestroy)
            DestroyImmediate(obj);

        foreach (BaseHero hero in BattleManager.Instance.GetLivingHeroes())
        {
            GameObject btn = Instantiate(buttonPrefab, allyPanel.transform);
            btn.GetComponentInChildren<TMP_Text>().text = hero.combatantName;

            BaseHero heroRef = hero;
            btn.GetComponent<Button>().onClick.AddListener(() => OnAllySelected(heroRef));
        }
    }

    public void HideAllBattleUI()
    {
        if (actionPanel != null) actionPanel.SetActive(false);
        if (abilityPanel != null) abilityPanel.SetActive(false);
        if (itemPanel != null) itemPanel.SetActive(false);
        if (enemyPanel != null) enemyPanel.SetActive(false);
        if (allyPanel != null) allyPanel.SetActive(false);
        if (heroStatusPanel != null) heroStatusPanel.SetActive(false);
        if (statusText != null) statusText.gameObject.SetActive(false);
        if (styledMenu != null) styledMenu.HideEverything();
    }


    public void OnEnemy1Selected()
    {
        OnEnemySelected(BattleManager.Instance.enemies[0]);
    }

    public void OnEnemy2Selected()
    {
        OnEnemySelected(BattleManager.Instance.enemies[1]);
    }

    void BuildItemList()
    {
        //populate later
    }


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (actionPanel != null) actionPanel.SetActive(false);
        if (abilityPanel != null) abilityPanel.SetActive(false);
        if (itemPanel != null) itemPanel.SetActive(false);
        if (enemyPanel != null) enemyPanel.SetActive(false);

        // new style from the very first frame: no old party box during the "draws near" intro
        if (useStyledMenu)
        {
            HideOldStatusPanel();
            EnsureStyledMenu().ShowParty();
        }
    }

    void HideOldStatusPanel()
    {
        if (heroStatusPanel == null) heroStatusPanel = GameObject.Find("HeroPanel"); // not wired in the scenes
        if (heroStatusPanel != null) heroStatusPanel.SetActive(false);
    }

    StyledBattleMenu EnsureStyledMenu()
    {
        if (styledMenu == null)
        {
            styledMenu = StyledBattleMenu.Create();
            styledMenu.attackAction = attackAction;
            styledMenu.defendAction = defendAction;
            styledMenu.onRun = OnRunPressed;
            styledMenu.tipStyle = triangleTip;
            styledMenu.pointOffset = trianglePointOffset;
            styledMenu.PanelOpacity = panelOpacity;
            EnemyIndicator.hideAll = true;
        }
        return styledMenu;
    }

    // Update is called once per frame
    void Update()
    {
        if (styledMenu == null) return;
        styledMenu.tipStyle = triangleTip;               // live switching from the Inspector
        styledMenu.pointOffset = trianglePointOffset;
        styledMenu.PanelOpacity = panelOpacity;
    }

    
}
