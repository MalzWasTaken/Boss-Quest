using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;


public class BattleResultUI : MonoBehaviour {
    public static BattleResultUI Instance;

    [Header("Panels")]
    public GameObject victoryPanel;
    public GameObject gameOverPanel;

    [Header("Victory UI")]
    public TMP_Text victoryExpText;
    public TMP_Text victoryGoldText;
    public TMP_Text victoryLevelUpText;
    public Button victoryContinueButton;

    [Header("Game Over UI")]
    public Button gameOverReturnButton;

    [Header("Shared")]
    public Image fadeImage;
    public float fadeInDuration = 1f;

    [Header("New style")]
    [Tooltip("Use the slanted victory / defeat screens. Untick for the original panels.")]
    public bool useStyledScreens = true;
    [Range(0.2f, 1f)] public float panelOpacity = 0.65f;
    StyledMenuScreen styled;
    public StyledMenuScreen StyledScreen => styled;

    StyledMenuScreen EnsureStyled()
    {
        if (styled == null)
        {
            styled = StyledMenuScreen.Create("StyledResultScreen", 20);   // over the battle canvas and its fade
            styled.PanelOpacity = panelOpacity;
        }
        styled.SetVisible(true);
        return styled;
    }

    void OnDestroy()
    {
        if (styled != null) StyledMenuScreen.DestroyGameObject(styled.gameObject);
    }

    void Awake()
    {
        Instance = this;
        victoryPanel.SetActive(false);
        gameOverPanel.SetActive(false);
    } 

    public void ShowVictory(int expGained, int goldGained, List<string> levelUps)
    {
        StartCoroutine(ShowVictoryRoutine(expGained, goldGained, levelUps));
    }

    public void ShowGameOver()
    {
        StartCoroutine(ShowGameOverRoutine());
    }

    IEnumerator ShowVictoryRoutine(int expGained, int goldGained, List<string> levelUps)
    {
        yield return StartCoroutine(FadeIn());

        AudioManager.Instance?.PlayVictoryJingle();
        if (useStyledScreens)
        {
            StyledScreens.Victory(EnsureStyled(), expGained, goldGained, levelUps, () => StartCoroutine(ReturnToOverworld()));
            yield break;
        }
        victoryPanel.SetActive(true);
        victoryExpText.text = $"EXP Gained: {expGained}";
        victoryGoldText.text = $"Gold Gained: {goldGained}";

        if(levelUps.Count > 0)
            victoryLevelUpText.text = string.Join("\n", levelUps);
        else
            victoryLevelUpText.text = "";
        
        victoryContinueButton.onClick.AddListener(() =>
        {
            victoryContinueButton.interactable = false; // ignore double-clicks
            StartCoroutine(ReturnToOverworld());
        });

    }

    IEnumerator ShowGameOverRoutine()
    {
        AudioManager.Instance?.PlayGameOverJingle();
        yield return StartCoroutine(FadeIn());
        if (useStyledScreens)
        {
            StyledScreens.GameOver(EnsureStyled(), ReturnToTitleAfterGameOver);
            yield break;
        }
        gameOverPanel.SetActive(true);

        gameOverReturnButton.onClick.AddListener(() =>
        {
            gameOverReturnButton.interactable = false; // ignore double-clicks
            AudioManager.Instance?.ResetSavedTime();
            AudioManager.Instance?.PlayOverworldMusic();
            UnityEngine.SceneManagement.SceneManager.LoadScene(BattleData.gameOverScene);
        });
    }

    void ReturnToTitleAfterGameOver()
    {
        AudioManager.Instance?.ResetSavedTime();
        AudioManager.Instance?.PlayOverworldMusic();
        UnityEngine.SceneManagement.SceneManager.LoadScene(BattleData.gameOverScene);
    }

    IEnumerator FadeIn()
    {
        float elapsed = 0f;
        Color color = fadeImage.color;
        color.a = 0f;
        fadeImage.color = color;

        while (elapsed < fadeInDuration)
        {
            elapsed += Time.deltaTime;
            color.a = Mathf.Clamp01(elapsed / fadeInDuration);
            fadeImage.color = color;
            yield return null;
        }
    }

    IEnumerator ReturnToOverworld()
    {
        AudioManager.Instance?.PlayOverworldMusic();
        BattleData.heroStats.Clear();
        foreach (var hero in BattleManager.Instance.heroes)
        {
            BattleData.heroStats.Add(HeroData.FromHero(hero));
        }
        BattleData.enemiesToSpawn.Clear();
        UnityEngine.SceneManagement.SceneManager.LoadScene(BattleData.returnScene);
        yield return null;
    }
    
}