using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class GameClearUI : MonoBehaviour
{
    public static GameClearUI Instance;

    [Header("Panel")]
    public GameObject clearPanel;

    [Header("Stats")]
    public TMP_Text titleText;
    public TMP_Text levelText;
    public TMP_Text flavorText;

    [Header("Button")]
    public Button mainMenuButton;

    [Header("Fade")]
    public Image fadeImage;
    public float fadeInDuration = 1.5f;

    [Header("New style")]
    [Tooltip("Use the slanted ending screen. Untick for the original panel.")]
    public bool useStyledScreen = true;
    [Range(0.2f, 1f)] public float panelOpacity = 0.65f;
    StyledMenuScreen styled;
    public StyledMenuScreen StyledScreen => styled;

    void OnDestroy()
    {
        if (styled != null) StyledMenuScreen.DestroyGameObject(styled.gameObject);
    }

    void BackToMainMenu()
    {
        BattleData.heroStats.Clear();
        BattleData.defeatedEnemyIDs.Clear();
        BattleData.isFinalBoss = false;
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    void Awake()
    {
        Instance = this;
        if (clearPanel != null) clearPanel.SetActive(false);
    }

    public void ShowGameClear()
    {
        StartCoroutine(ShowGameClearRoutine());
    }

    IEnumerator ShowGameClearRoutine()
    {
        yield return StartCoroutine(FadeIn());

        int highestLevel = 1;
        foreach (var hero in BattleData.heroStats)
        {
            if (hero.level > highestLevel) highestLevel = hero.level;
        }

        if (useStyledScreen)
        {
            if (styled == null) styled = StyledMenuScreen.Create("StyledGameClear", 21);
            styled.PanelOpacity = panelOpacity;
            StyledScreens.GameClear(styled, highestLevel, BackToMainMenu);
            AudioManager.Instance?.PlayVictoryJingle();
            yield break;
        }

        if (clearPanel != null) clearPanel.SetActive(true);

        if (titleText != null) titleText.text = "The Overlord has fallen.";
        if (levelText != null) levelText.text = $"Party Level: {highestLevel}";
        // if (goldText != null) goldText.text = $"Gold: {totalGold}";
        if (flavorText != null) flavorText.text = "Your divine powers are restored.\nThe world is saved.";

        if (mainMenuButton != null)
            mainMenuButton.onClick.AddListener(() =>
            {
                mainMenuButton.interactable = false; // ignore double-clicks
                BackToMainMenu();
            });

        AudioManager.Instance?.PlayVictoryJingle();
    }

    IEnumerator FadeIn()
    {
        float elapsed = 0f;
        Color c = fadeImage.color;
        c.a = 0f;
        fadeImage.color = c;

        while (elapsed < fadeInDuration)
        {
            elapsed += Time.deltaTime;
            c.a = Mathf.Clamp01(elapsed / fadeInDuration);
            fadeImage.color = c;
            yield return null;
        }
    }
}
