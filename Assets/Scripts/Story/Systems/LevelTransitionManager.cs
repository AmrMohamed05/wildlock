using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wildlock.Story
{
    /// <summary>
    /// Handles story-gated level transitions with an asynchronous LoadingScreen displaying chapter titles,
    /// choice-sensitive story recaps, and the upcoming objective.
    /// </summary>
    public class LevelTransitionManager : MonoBehaviour
    {
        public static LevelTransitionManager Instance { get; private set; }

        [Header("Scene & UI References")]
        public LoadingScreen loadingScreen;
        public float minimumLoadSeconds = 2.4f;

        private bool _isTransitioning;
        private List<string> _levelStartSnapshot;
        private LevelData _currentLevelData;

        /// <summary>
        /// True while an async scene transition is in progress.
        /// </summary>
        public bool IsTransitioning => _isTransitioning;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            if (loadingScreen != null) loadingScreen.Hide();
        }

        /// <summary>
        /// Called by LevelStoryDirector when a gameplay level begins so Restart Level can restore pre-level flags.
        /// </summary>
        public void CaptureLevelSnapshot(LevelData levelData)
        {
            _currentLevelData = levelData;
            if (StoryStateManager.Instance != null)
            {
                _levelStartSnapshot = StoryStateManager.Instance.Snapshot();
            }
        }

        /// <summary>
        /// Attempts to load a story level asynchronously. Refuses unless the level's unlockFlag is set in StoryStateManager.
        /// </summary>
        public bool LoadLevel(LevelData level, bool bypassStoryGate = false)
        {
            if (_isTransitioning || level == null) return false;

            StoryStateManager state = StoryStateManager.Instance;
            if (!bypassStoryGate && !string.IsNullOrEmpty(level.unlockFlag) && (state == null || !state.HasFlag(level.unlockFlag)))
            {
                StoryUiSfx.PlayError();
                BannerView.ShowToast("Trail Locked — finish the previous story objective first.");
                Debug.LogWarning($"[LevelTransitionManager] Transition to '{level.sceneName}' blocked: missing flag '{level.unlockFlag}'.");
                return false;
            }

            StartCoroutine(LoadSceneAsyncRoutine(level));
            return true;
        }

        /// <summary>
        /// Returns cleanly to the MainMenu scene via the loading overlay.
        /// </summary>
        public void LoadMainMenu()
        {
            LevelData menuData = StoryStateManager.Instance?.database?.FindLevelById("LVL_MainMenu");
            if (menuData != null)
            {
                LoadLevel(menuData, true);
            }
            else
            {
                StoryInputGate.ClearAll();
                SceneManager.LoadScene("MainMenu");
            }
        }

        /// <summary>
        /// Restores the flag snapshot from when this chapter started and reloads the current scene.
        /// </summary>
        public void RestartCurrentLevel()
        {
            if (_isTransitioning) return;

            if (StoryStateManager.Instance != null && _levelStartSnapshot != null)
            {
                StoryStateManager.Instance.Restore(_levelStartSnapshot);
            }

            if (_currentLevelData != null)
            {
                LoadLevel(_currentLevelData, true);
            }
            else
            {
                StoryInputGate.ClearAll();
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        private IEnumerator LoadSceneAsyncRoutine(LevelData target)
        {
            _isTransitioning = true;
            Time.timeScale = 1f;
            StoryInputGate.Push(this);

            string recap = target.ResolveRecap(StoryStateManager.Instance);
            string nextObj = ObjectiveManager.Instance != null ? ObjectiveManager.Instance.GetNextObjectiveSummary(target) : string.Empty;

            if (loadingScreen != null)
            {
                loadingScreen.Show(target.chapterTitle, recap, nextObj);
                loadingScreen.SetProgress(0f);
                loadingScreen.SetReadyToContinue(false);
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(target.sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                Debug.LogError($"[LevelTransitionManager] Could not load scene '{target.sceneName}'. Check Build Settings.");
                if (loadingScreen != null) loadingScreen.Hide();
                StoryInputGate.Pop(this);
                _isTransitioning = false;
                yield break;
            }

            op.allowSceneActivation = false;

            float elapsed = 0f;
            while (elapsed < minimumLoadSeconds || op.progress < 0.9f)
            {
                elapsed += Time.unscaledDeltaTime;
                float loadNorm = Mathf.Clamp01(op.progress / 0.9f);
                float timeNorm = Mathf.Clamp01(elapsed / minimumLoadSeconds);
                if (loadingScreen != null) loadingScreen.SetProgress(Mathf.Min(loadNorm, timeNorm));
                yield return null;
            }

            if (loadingScreen != null)
            {
                loadingScreen.SetProgress(1f);
                loadingScreen.SetReadyToContinue(true);
            }

            // Wait for player confirmation so story recaps are comfortably readable
            yield return WaitForContinueInput();

            op.allowSceneActivation = true;
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;
            if (loadingScreen != null) loadingScreen.Hide();
            StoryInputGate.ClearAll();
            _isTransitioning = false;
        }

        private static IEnumerator WaitForContinueInput()
        {
            // Small grace yield so a held key doesn't instantly skip the recap screen
            yield return new WaitForSecondsRealtime(0.25f);
            while (true)
            {
#if ENABLE_INPUT_SYSTEM
                Keyboard kb = Keyboard.current;
                Mouse mouse = Mouse.current;
                if ((kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                                    kb.numpadEnterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame))
                {
                    StoryUiSfx.PlayConfirm();
                    yield break;
                }
#endif
                yield return null;
            }
        }
    }
}
