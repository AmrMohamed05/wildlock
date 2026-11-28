using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wildlock.Story
{
    /// <summary>
    /// In-game Pause menu toggled with [P] (Resume, Audio Volume, Restart Level, Main Menu, Quit).
    /// </summary>
    public class PauseMenuView : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        [Header("UI References")]
        public GameObject panelRoot;
        public Button resumeButton;
        public Button audioVolumeButton;
        public TMP_Text audioVolumeLabel;
        public Button restartLevelButton;
        public Button mainMenuButton;
        public Button quitButton;

        private void Awake()
        {
            IsOpen = false;
            if (panelRoot != null) panelRoot.SetActive(false);

            Bind(resumeButton, Close);
            Bind(audioVolumeButton, () =>
            {
                StoryAudioSettings.CyclePreset();
                RefreshAudioLabel();
                StoryUiSfx.PlayClick();
            });
            Bind(restartLevelButton, () =>
            {
                Close();
                LevelTransitionManager.Instance?.RestartCurrentLevel();
            });
            Bind(mainMenuButton, () =>
            {
                Close();
                LevelTransitionManager.Instance?.LoadMainMenu();
            });
            Bind(quitButton, QuitGame);
            RefreshAudioLabel();
        }

        private void RefreshAudioLabel()
        {
            if (audioVolumeLabel != null)
            {
                audioVolumeLabel.text = StoryAudioSettings.GetFormattedLabel();
            }
        }

        private void Bind(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(action);
        }

        private void OnDestroy()
        {
            if (IsOpen) Close();
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.pKey.wasPressedThisFrame)
            {
                if (IsOpen) Close();
                else if (!StoryInputGate.IsBlocked) Open();
            }
            else if (IsOpen && kb.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
#endif
        }

        public void Open()
        {
            IsOpen = true;
            RefreshAudioLabel();
            StoryInputGate.Push(this);
            Time.timeScale = 0f;
            StoryUiSfx.PlayOpen();
            if (panelRoot != null) panelRoot.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Time.timeScale = 1f;
            if (panelRoot != null) panelRoot.SetActive(false);
            StoryInputGate.Pop(this);
            StoryUiSfx.PlayClick();
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
