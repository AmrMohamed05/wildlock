using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Wildlock.Story
{
    /// <summary>
    /// Derives active mission objectives directly from StoryStateManager flags so the UI tracker
    /// always reflects exact narrative state across level loads and choices.
    /// </summary>
    public class ObjectiveManager : MonoBehaviour
    {
        public static ObjectiveManager Instance { get; private set; }

        private ObjectiveView _view;
        private readonly List<ObjectiveData> _activeObjectives = new List<ObjectiveData>();
        private string _lastObjectiveSignature = string.Empty;
        private int _lastKnownGems = -1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet += HandleFlagChanged;
                StoryStateManager.Instance.OnStateReset += RefreshObjectives;
            }
        }

        private void Start()
        {
            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet -= HandleFlagChanged;
                StoryStateManager.Instance.OnFlagSet += HandleFlagChanged;
                StoryStateManager.Instance.OnStateReset -= RefreshObjectives;
                StoryStateManager.Instance.OnStateReset += RefreshObjectives;
            }
            RefreshObjectives();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet -= HandleFlagChanged;
                StoryStateManager.Instance.OnStateReset -= RefreshObjectives;
            }
        }

        /// <summary>
        /// Registers the active scene's ObjectiveView HUD widget.
        /// </summary>
        public void RegisterView(ObjectiveView view)
        {
            _view = view;
            PushToView(false);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _lastKnownGems = -1;
            RefreshObjectives();
        }

        private void HandleFlagChanged(string flag)
        {
            RefreshObjectives();
        }

        private void Update()
        {
            // Keep live gem counter inside objective text synchronized (e.g., "{gems}/5")
            if (WildlockGameManager.Instance != null && WildlockGameManager.Instance.playerGems != _lastKnownGems)
            {
                _lastKnownGems = WildlockGameManager.Instance.playerGems;
                PushToView(false);
            }
        }

        /// <summary>
        /// Recomputes which objectives should display based on current scene levelId and StoryStateManager flags.
        /// </summary>
        public void RefreshObjectives()
        {
            StoryStateManager state = StoryStateManager.Instance;
            if (state == null || state.database == null) return;

            if (_view == null)
            {
                _view = FindAnyObjectByType<ObjectiveView>(FindObjectsInactive.Include);
            }

            string levelId = ResolveCurrentLevelId(state.database);
            _activeObjectives.Clear();

            ObjectiveData[] all = state.database.objectives;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    ObjectiveData obj = all[i];
                    if (obj == null) continue;
                    if (!string.IsNullOrEmpty(obj.levelId) && obj.levelId != levelId) continue;
                    if (!state.HasAll(obj.requiredFlags)) continue;
                    if (!state.HasAny(obj.requiredAnyFlags)) continue;
                    if (!string.IsNullOrEmpty(obj.completeFlag) && state.HasFlag(obj.completeFlag)) continue;

                    _activeObjectives.Add(obj);
                }
            }

            _activeObjectives.Sort((a, b) => a.order.CompareTo(b.order));

            string sig = string.Empty;
            for (int i = 0; i < _activeObjectives.Count; i++) sig += _activeObjectives[i].id + ";";
            bool changed = !string.IsNullOrEmpty(_lastObjectiveSignature) && sig != _lastObjectiveSignature && _activeObjectives.Count > 0;
            _lastObjectiveSignature = sig;

            PushToView(changed);
        }

        /// <summary>
        /// Returns a formatted summary of the first primary active objective for a target level (used by LoadingScreen).
        /// </summary>
        public string GetNextObjectiveSummary(LevelData level)
        {
            StoryStateManager state = StoryStateManager.Instance;
            if (state == null || state.database == null || level == null || state.database.objectives == null)
            {
                return string.Empty;
            }

            ObjectiveData best = null;
            for (int i = 0; i < state.database.objectives.Length; i++)
            {
                ObjectiveData obj = state.database.objectives[i];
                if (obj == null || obj.levelId != level.id || obj.optional) continue;
                if (best == null || obj.order < best.order) best = obj;
            }

            return best != null ? FormatObjectiveText(best.text) : string.Empty;
        }

        private string ResolveCurrentLevelId(StoryDatabase db)
        {
            LevelStoryDirector dir = FindAnyObjectByType<LevelStoryDirector>();
            if (dir != null && dir.levelData != null) return dir.levelData.id;

            LevelData byScene = db.FindLevelBySceneName(SceneManager.GetActiveScene().name);
            return byScene != null ? byScene.id : string.Empty;
        }

        private void PushToView(bool animateUpdate)
        {
            if (_view == null) return;
            List<ObjectiveView.Entry> lines = new List<ObjectiveView.Entry>(_activeObjectives.Count);
            for (int i = 0; i < _activeObjectives.Count; i++)
            {
                lines.Add(new ObjectiveView.Entry
                {
                    text = FormatObjectiveText(_activeObjectives[i].text),
                    optional = _activeObjectives[i].optional
                });
            }
            _view.SetObjectives(lines, animateUpdate);
        }

        private string FormatObjectiveText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            int gems = WildlockGameManager.Instance != null ? WildlockGameManager.Instance.playerGems : 0;
            return raw.Replace("{gems}", gems.ToString());
        }
    }
}
