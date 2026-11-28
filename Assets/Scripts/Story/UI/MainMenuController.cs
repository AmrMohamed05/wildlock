using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wildlock.Story
{
    /// <summary>
    /// Controls the MainMenu scene: New Game, Continue, Level Select (chapters unlocked in narrative order
    /// by StoryStateManager flags), Restart Story, and Quit.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Serializable]
        public class ChapterButtonSlot
        {
            public string levelId;
            public Button button;
            public TMP_Text labelText;
            public TMP_Text statusText;
        }

        [Header("Primary Buttons")]
        public Button newGameButton;
        public Button continueButton;
        public Button levelSelectToggleButton;
        public Button restartStoryButton;
        public Button audioVolumeButton;
        public TMP_Text audioVolumeLabel;
        public Button quitButton;

        [Header("Panels & Status")]
        public GameObject levelSelectPanel;
        public Button closeLevelSelectButton;
        public TMP_Text campaignStatusText;

        [Header("Chapters in Narrative Order")]
        public ChapterButtonSlot[] chapterSlots;

        private void Start()
        {
            StoryInputGate.ClearAll();
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (levelSelectPanel != null) levelSelectPanel.SetActive(false);

            BindButton(newGameButton, OnNewGame);
            BindButton(continueButton, OnContinue);
            BindButton(levelSelectToggleButton, () =>
            {
                StoryUiSfx.PlayClick();
                if (levelSelectPanel != null)
                {
                    levelSelectPanel.SetActive(!levelSelectPanel.activeSelf);
                    RefreshUI();
                }
            });
            BindButton(closeLevelSelectButton, () =>
            {
                StoryUiSfx.PlayClick();
                if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
            });
            BindButton(restartStoryButton, OnRestartStory);
            BindButton(audioVolumeButton, () =>
            {
                StoryAudioSettings.CyclePreset();
                if (audioVolumeLabel != null) audioVolumeLabel.text = StoryAudioSettings.GetFormattedLabel();
                StoryUiSfx.PlayClick();
            });
            BindButton(quitButton, OnQuit);

            if (audioVolumeLabel != null) audioVolumeLabel.text = StoryAudioSettings.GetFormattedLabel();
            RefreshUI();
        }

        private void BindButton(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }

        private void RefreshUI()
        {
            StoryStateManager state = StoryStateManager.Instance;
            StoryDatabase db = state != null ? state.database : Resources.Load<StoryDatabase>("StoryDatabase");

            bool hasProgress = state != null && state.HasAnyProgress();
            if (continueButton != null) continueButton.interactable = hasProgress;

            if (campaignStatusText != null)
            {
                if (state != null && state.HasFlag("endingSeen"))
                    campaignStatusText.text = "Chapter Complete — To be continued…";
                else if (state != null && state.HasFlag("act2Complete"))
                    campaignStatusText.text = "Progress: Chapter III — Ruby Ridge Unlocked";
                else if (state != null && state.HasFlag("act1Complete"))
                    campaignStatusText.text = "Progress: Chapter II — The Hollow Mine Unlocked";
                else if (hasProgress)
                    campaignStatusText.text = "Progress: Chapter I — Silver Horseshoe";
                else
                    campaignStatusText.text = "A Wildlock Single-Player Story Campaign";
            }

            if (chapterSlots == null || db == null) return;

            for (int i = 0; i < chapterSlots.Length; i++)
            {
                ChapterButtonSlot slot = chapterSlots[i];
                if (slot == null) continue;
                LevelData lvl = db.FindLevelById(slot.levelId);
                if (lvl == null) continue;

                bool unlocked = string.IsNullOrEmpty(lvl.unlockFlag) || (state != null && state.HasFlag(lvl.unlockFlag));

                if (slot.labelText != null) slot.labelText.text = lvl.chapterTitle;
                if (slot.statusText != null)
                {
                    slot.statusText.text = unlocked
                        ? "UNLOCKED — Click to Ride"
                        : $"LOCKED — Finish Chapter {Mathf.Max(1, lvl.chapterNumber - 1)}";
                    slot.statusText.color = unlocked ? new Color(0.45f, 0.95f, 0.55f) : new Color(0.85f, 0.45f, 0.40f);
                }

                if (slot.button != null)
                {
                    slot.button.interactable = unlocked;
                    slot.button.onClick.RemoveAllListeners();
                    LevelData captured = lvl;
                    slot.button.onClick.AddListener(() =>
                    {
                        StoryUiSfx.PlayConfirm();
                        LevelTransitionManager.Instance?.LoadLevel(captured);
                    });
                }
            }
        }

        private void OnNewGame()
        {
            StoryUiSfx.PlayConfirm();
            StoryStateManager.Instance?.ClearAll();
            LoadChapter("LVL_1");
        }

        private void OnContinue()
        {
            StoryUiSfx.PlayConfirm();
            StoryStateManager state = StoryStateManager.Instance;
            if (state != null && state.HasFlag("act2Complete")) LoadChapter("LVL_3");
            else if (state != null && state.HasFlag("act1Complete")) LoadChapter("LVL_2");
            else LoadChapter("LVL_1");
        }

        private void OnRestartStory()
        {
            StoryUiSfx.PlayError();
            StoryStateManager.Instance?.ClearAll();
            BannerView.ShowToast("Story progress reset.");
            RefreshUI();
        }

        private void LoadChapter(string levelId)
        {
            StoryDatabase db = StoryStateManager.Instance?.database ?? Resources.Load<StoryDatabase>("StoryDatabase");
            LevelData lvl = db != null ? db.FindLevelById(levelId) : null;
            if (lvl != null)
            {
                LevelTransitionManager.Instance?.LoadLevel(lvl, levelId == "LVL_1");
            }
        }

        private static void OnQuit()
        {
            StoryUiSfx.PlayClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
