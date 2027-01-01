using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class MainMenuUI : MonoBehaviour
{
    [Header("Panels")]
    public GameObject mainPanel;
    public GameObject saveSlotPanel;
    public GameObject settingsPanel;

    [Header("Save Slot Buttons")]
    public Button slot1Button;
    public Button slot2Button;
    public Button slot3Button;
    public TMP_Text slot1Text;
    public TMP_Text slot2Text;
    public TMP_Text slot3Text;
    public Button saveSlotBackButton;

    [Header("Settings")]
    public Slider volumeSlider;
    public Button settingsBackButton;

    [Header("Fade")]
    public Image fadeImage;
    public float fadeDuration = 1f;

    [Header("New style")]
    [Tooltip("Use the slanted gold menus. Untick for the original panels.")]
    public bool useStyledMenu = true;
    [Range(0.2f, 1f)] public float panelOpacity = 0.65f;

    private bool isNewGame = false;
    StyledMenuScreen styled;
    public StyledMenuScreen StyledScreen => styled;

    // Where save slot info comes from (tests swap these out)
    public System.Func<int, bool> slotExists = SaveSystem.SlotExists;
    public System.Func<int, SaveData> loadSlot = SaveSystem.Load;

    void Start()
    {
        EnsureStyled();
        ShowPanel(mainPanel);
        StartCoroutine(FadeIn());
    }

    public void EnsureStyled()
    {
        if (!useStyledMenu || styled != null) return;
        // hide the old title box; the fade image stays (it covers the new menu during fades)
        var oldTitle = GameObject.Find("TitlePanel");
        if (oldTitle != null) oldTitle.SetActive(false);
        if (fadeImage != null) fadeImage.raycastTarget = false;   // don't block clicks on the menu underneath
        styled = StyledMenuScreen.Create("StyledTitleScreen", -1);  // under the old canvas, so fades cover it
        styled.PanelOpacity = panelOpacity;
        StyledScreens.TitleLogo(styled);
    }

    void OnDestroy()
    {
        if (styled != null) StyledMenuScreen.DestroyGameObject(styled.gameObject);
    }

    // ---------- styled screens ----------

    void ShowStyledMain()
    {
        bool anySave = slotExists(0) || slotExists(1) || slotExists(2);
        styled.ShowMenu("MAIN MENU", new System.Collections.Generic.List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "NEW GAME", description = "Start a fresh adventure in one of three save slots.", onSubmit = OnNewGamePressed },
            new StyledMenuScreen.Item { label = "CONTINUE", enabled = anySave,
                description = anySave ? "Pick up where you left off." : "No saved games yet.", onSubmit = OnContinuePressed },
            new StyledMenuScreen.Item { label = "SETTINGS", description = "Music volume.", onSubmit = OnSettingsPressed },
            new StyledMenuScreen.Item { label = "QUIT", description = "Close the game.", onSubmit = OnQuitPressed },
        }, null, anySave ? 1 : 0);
    }

    void ShowStyledSlots()
    {
        var items = new System.Collections.Generic.List<StyledMenuScreen.Item>();
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            bool exists = slotExists(i);
            string detail = "EMPTY";
            if (exists)
            {
                var data = loadSlot(i);
                int lvl = data != null && data.heroes.Count > 0 ? data.heroes[0].level : 1;
                detail = $"LV {lvl}   {data?.saveDateTime}";
            }
            string description = isNewGame
                ? (exists ? "Start a new game here. This replaces the save in this slot." : "Start a new game in this empty slot.")
                : (exists ? "Continue from this save." : "Nothing saved here.");
            items.Add(new StyledMenuScreen.Item
            {
                label = $"SLOT {i + 1}", detail = detail, description = description,
                enabled = isNewGame || exists,
                onSubmit = () => { styled.Locked = true; OnSlotSelected(slot); },
            });
        }
        items.Add(new StyledMenuScreen.Item { label = "BACK", description = "Back to the main menu.", onSubmit = OnSaveSlotBackPressed });
        int first = isNewGame ? 0 : Mathf.Max(0, items.FindIndex(x => x.enabled));
        styled.ShowMenu(isNewGame ? "NEW GAME" : "CONTINUE", items, OnSaveSlotBackPressed, first);
    }

    void ShowStyledSettings()
    {
        float volume = AudioManager.Instance != null ? AudioManager.Instance.musicVolume : 1f;
        styled.ShowMenu("SETTINGS", new System.Collections.Generic.List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "MUSIC", isSlider = true, value = volume,
                description = "Left / right (or drag) to change the music volume.", onValueChanged = OnVolumeChanged },
            new StyledMenuScreen.Item { label = "BACK", description = "Back to the main menu.", onSubmit = OnSettingsBackPressed },
        }, OnSettingsBackPressed);
    }

    // Main buttons
    public void OnNewGamePressed()
    {
        isNewGame = true;
        RefreshSaveSlots();
        ShowPanel(saveSlotPanel);
    }

    public void OnContinuePressed()
    {
        isNewGame = false;
        RefreshSaveSlots();
        ShowPanel(saveSlotPanel);
    }

    public void OnSettingsPressed()
    {
        ShowPanel(settingsPanel);
        if (volumeSlider != null && AudioManager.Instance != null)
        {
            volumeSlider.onValueChanged.RemoveAllListeners();
            volumeSlider.value = AudioManager.Instance.musicVolume;
            volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        }
    }

    public void OnSaveSlotBackPressed()
    {
        ShowPanel(mainPanel);
    }

    public void OnSettingsBackPressed()
    {
        ShowPanel(mainPanel);
    }

    public void OnQuitPressed()
    {
        Application.Quit();
        Debug.Log("Quit");
    }

    // Settings
    public void OnVolumeChanged(float value)
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.musicVolume = value;
            if (AudioManager.Instance.musicSource.isPlaying)
            {
                AudioManager.Instance.musicSource.volume = value;
            }
        }
    }

    // Save slots
    void RefreshSaveSlots()
    {
        if (styled != null) return;   // the styled slot list reads the saves itself
        UpdateSlotText(slot1Text, 0);
        UpdateSlotText(slot2Text, 1);
        UpdateSlotText(slot3Text, 2);

        // If continuing, grey out empty slots
        if (!isNewGame)
        {
            slot1Button.interactable = SaveSystem.SlotExists(0);
            slot2Button.interactable = SaveSystem.SlotExists(1);
            slot3Button.interactable = SaveSystem.SlotExists(2);
        }
        else
        {
            slot1Button.interactable = true;
            slot2Button.interactable = true;
            slot3Button.interactable = true;
        }
    }

    void UpdateSlotText(TMP_Text text, int slot)
    {
        if (text == null) return;
        if (SaveSystem.SlotExists(slot))
        {
            SaveData data = SaveSystem.Load(slot);
            text.text = $"Slot {slot + 1}  |  LVL {(data.heroes.Count > 0 ? data.heroes[0].level : 1)}  |  {data.saveDateTime}";
        }
        else
        {
            text.text = $"Slot {slot + 1}  |  Empty";
        }
    }

    public void OnSlotSelected(int slot)
    {
        if (isNewGame)
        {
            ResetBattleData();
            BattleData.hasShownIntro = false;
            GameManager.Instance.NewGame(slot);
            StartCoroutine(LoadOverworld());
        }
        else
        {
            if (SaveSystem.SlotExists(slot))
            {
                ResetBattleData();
                BattleData.hasShownIntro = true;
                GameManager.Instance.LoadGame(slot);
                ApplySaveToHeroData();
                StartCoroutine(LoadOverworld());
            }
        }
    }

    void ResetBattleData()
    {
        BattleData.heroStats.Clear();
        BattleData.enemiesToSpawn.Clear();
        BattleData.defeatedEnemyIDs.Clear();
        BattleData.isFinalBoss = false;
        BattleData.hasShownIntro = false;
        BattleData.triggeredEnemyID = "";
        BattleData.playerReturnPosition = Vector3.zero;
        BattleData.returnScene = "";
    }

    void ApplySaveToHeroData()
    {
        SaveData save = GameManager.Instance.currentSave;
        if (save == null) return;

        BattleData.heroStats.Clear();
        foreach (var h in save.heroes)
        {
            BattleData.heroStats.Add(h.ToHeroData());
        }

        // Restore defeated enemies
        foreach (var id in save.defeatedEnemyIDs)
            BattleData.defeatedEnemyIDs.Add(id);

        // Restore player position
        BattleData.playerReturnPosition = GameManager.Instance.GetPlayerPosition();
    }

    void ShowPanel(GameObject panel)
    {
        mainPanel.SetActive(false);
        saveSlotPanel.SetActive(false);
        settingsPanel.SetActive(false);
        if (styled != null)
        {
            if (panel == saveSlotPanel) ShowStyledSlots();
            else if (panel == settingsPanel) ShowStyledSettings();
            else ShowStyledMain();
            return;
        }
        panel.SetActive(true);
    }

    IEnumerator LoadOverworld()
    {
        yield return StartCoroutine(FadeOut());
        UnityEngine.SceneManagement.SceneManager.LoadScene("Overworld");
    }

    IEnumerator FadeIn()
    {
        float elapsed = 0f;
        Color c = fadeImage.color;
        c.a = 1f;
        fadeImage.color = c;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            c.a = 1f - Mathf.Clamp01(elapsed / fadeDuration);
            fadeImage.color = c;
            yield return null;
        }
        c.a = 0f;
        fadeImage.color = c;
    }

    IEnumerator FadeOut()
    {
        float elapsed = 0f;
        Color c = fadeImage.color;
        c.a = 0f;
        fadeImage.color = c;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            c.a = Mathf.Clamp01(elapsed / fadeDuration);
            fadeImage.color = c;
            yield return null;
        }
    }
}