using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using UnityEngine.InputSystem;

public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance;

    [Header("Panels")]
    public GameObject pausePanel;
    public GameObject settingsPanel;

    [Header("Settings")]
    public Slider volumeSlider;

    [Header("Save feedback")]
    public TMP_Text saveConfirmText;

    [Header("New style")]
    [Tooltip("Use the slanted gold pause menu. Untick for the original panels.")]
    public bool useStyledMenu = true;
    [Range(0.2f, 1f)] public float panelOpacity = 0.65f;

    private bool isPaused = false;
    StyledMenuScreen styled;
    bool styledSettingsOpen;
    public StyledMenuScreen StyledScreen => styled;
    public bool IsPaused => isPaused;
    bool SettingsOpen => styled != null ? styledSettingsOpen : settingsPanel.activeSelf;

    void Awake()
    {
        Instance = this;
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        EnsureStyled();
    }

    public void EnsureStyled()
    {
        if (!useStyledMenu || styled != null) return;
        styled = StyledMenuScreen.Create("StyledPauseScreen", 50);
        styled.PanelOpacity = panelOpacity;
        styled.panelPos = new Vector2(690, 150);
        styled.SetVisible(false);
    }

    void OnDestroy()
    {
        if (styled != null) StyledMenuScreen.DestroyGameObject(styled.gameObject);
    }

    void ShowStyledPause()
    {
        styledSettingsOpen = false;
        styled.SetVisible(true);
        StyledScreens.PauseDecor(styled, BattleData.heroStats);
        int slot = GameManager.Instance != null ? GameManager.Instance.currentSlot + 1 : 0;
        bool hasSave = GameManager.Instance?.currentSave != null;
        styled.ShowMenu("PAUSED", new System.Collections.Generic.List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "RESUME", description = "Back to the adventure.", onSubmit = OnResumePressed },
            new StyledMenuScreen.Item { label = "SAVE GAME",
                description = hasSave ? $"Save your progress to slot {slot}." : "No save slot in use.", onSubmit = OnSavePressed },
            new StyledMenuScreen.Item { label = "SETTINGS", description = "Music volume.", onSubmit = OnSettingsPressed },
            new StyledMenuScreen.Item { label = "MAIN MENU", description = "Back to the title screen. Unsaved progress is lost.", onSubmit = OnMainMenuPressed },
            new StyledMenuScreen.Item { label = "QUIT", description = "Close the game. Unsaved progress is lost.", onSubmit = OnQuitPressed },
        }, null, 0, "ENTER  SELECT      ESC  RESUME");
    }

    void ShowStyledSettings()
    {
        styledSettingsOpen = true;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.musicVolume : 1f;
        styled.ShowMenu("SETTINGS", new System.Collections.Generic.List<StyledMenuScreen.Item>
        {
            new StyledMenuScreen.Item { label = "MUSIC", isSlider = true, value = volume,
                description = "Left / right (or drag) to change the music volume.", onValueChanged = OnVolumeChanged },
            new StyledMenuScreen.Item { label = "BACK", description = "Back to the pause menu.", onSubmit = OnSettingsBackPressed },
        }, null, 0, "ENTER  SELECT      ESC  BACK");
    }

    void Update()
    {
        if (CameraFollow.SuppressCursorLock)
        {
            // do nothing - another UI controls the cursor
        }
        else if (isPaused)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (SettingsOpen)
                OnSettingsBackPressed();
            else
                TogglePause();
        }
    }

    public void TogglePause()
    {
        isPaused = !isPaused;
        Time.timeScale = isPaused ? 0f : 1f;
        if (styled != null)
        {
            if (isPaused) ShowStyledPause();
            else { styledSettingsOpen = false; styled.SetVisible(false); }
            return;
        }
        pausePanel.SetActive(isPaused);
    }

    public void OnResumePressed()
    {
        isPaused = false;
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        Time.timeScale = 1f;
        if (styled != null) { styledSettingsOpen = false; styled.SetVisible(false); }
    }

    public void OnSavePressed()
    {
        if (GameManager.Instance?.currentSave == null)
        {
            ShowSaveConfirm("No active save slot!");
            return;
        }

        // Find player position
        GameObject player = GameObject.FindWithTag("Player");
        Vector3 pos = player != null ? player.transform.position : Vector3.zero;

        // Build hero list from BattleData
        // We don't have direct hero references in overworld so save from BattleData
        GameManager.Instance.currentSave.playerX = pos.x;
        GameManager.Instance.currentSave.playerY = pos.y;
        GameManager.Instance.currentSave.playerZ = pos.z;

        // Update heroes from BattleData
        GameManager.Instance.currentSave.heroes.Clear();
        foreach (var h in BattleData.heroStats)
        {
            GameManager.Instance.currentSave.heroes.Add(HeroSaveData.From(h));
        }

        SaveSystem.Save(GameManager.Instance.currentSlot, GameManager.Instance.currentSave);
        ShowSaveConfirm("Game Saved!");
    }

    public void OnSettingsPressed()
    {
        if (styled != null) { ShowStyledSettings(); return; }
        settingsPanel.SetActive(true);
        if (volumeSlider != null && AudioManager.Instance != null)
        {
            volumeSlider.onValueChanged.RemoveAllListeners();
            volumeSlider.value = AudioManager.Instance.musicVolume;
            volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        }
    }

    public void OnSettingsBackPressed()
    {
        if (styled != null) { ShowStyledPause(); return; }
        settingsPanel.SetActive(false);
    }

    public void OnVolumeChanged(float value)
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.musicVolume = value;
            if (AudioManager.Instance.musicSource.isPlaying)
                AudioManager.Instance.musicSource.volume = value;
        }
    }

    public void OnMainMenuPressed()
    {
        Time.timeScale = 1f;
        AudioManager.Instance?.PlayOverworldMusic();
        UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
    }

    public void OnQuitPressed()
    {
        Application.Quit();
        Debug.Log("Quit");
    }

    void ShowSaveConfirm(string message)
    {
        if (styled != null) { styled.Toast(message.ToUpperInvariant()); return; }
        if (saveConfirmText == null) return;
        StopAllCoroutines();
        StartCoroutine(SaveConfirmRoutine(message));
    }

    IEnumerator SaveConfirmRoutine(string message)
    {
        saveConfirmText.text = message;
        saveConfirmText.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(2f);
        saveConfirmText.gameObject.SetActive(false);
    }
}