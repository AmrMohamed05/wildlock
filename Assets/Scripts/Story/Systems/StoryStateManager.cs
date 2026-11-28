using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Singleton persistent story state manager storing boolean progression flags in a HashSet.
    /// Broadcasts OnFlagSet whenever a new flag is recorded and persists state in PlayerPrefs across sessions.
    /// </summary>
    public class StoryStateManager : MonoBehaviour
    {
        private const string PlayerPrefsKey = "Wildlock.Story.Flags.v1";

        [Serializable]
        private class FlagSavePayload
        {
            public List<string> flags = new List<string>();
        }

        public static StoryStateManager Instance { get; private set; }

        [Header("Data Registry")]
        [Tooltip("Central StoryDatabase loaded from Resources if not assigned.")]
        public StoryDatabase database;

        private readonly HashSet<string> _flags = new HashSet<string>();
        private readonly HashSet<string> _validFlagCache = new HashSet<string>();

        /// <summary>
        /// Fired once whenever a previously unset story flag transitions to set.
        /// </summary>
        public event Action<string> OnFlagSet;

        /// <summary>
        /// Fired after ClearAll or Restore replaces the active flag set.
        /// </summary>
        public event Action OnStateReset;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (database == null)
            {
                database = Resources.Load<StoryDatabase>("StoryDatabase");
            }
            RebuildValidFlagCache();
            LoadFromPrefs();
        }

        private void RebuildValidFlagCache()
        {
            _validFlagCache.Clear();
            if (database != null && database.allFlags != null)
            {
                for (int i = 0; i < database.allFlags.Length; i++)
                {
                    if (!string.IsNullOrEmpty(database.allFlags[i]))
                    {
                        _validFlagCache.Add(database.allFlags[i]);
                    }
                }
            }
        }

        /// <summary>
        /// Sets a story flag. Fires OnFlagSet and saves only if the flag was not already active.
        /// </summary>
        public void SetFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag)) return;

            if (_validFlagCache.Count > 0 && !_validFlagCache.Contains(flag))
            {
                Debug.LogWarning($"[StoryStateManager] Flag '{flag}' is not registered in StoryDatabase.allFlags.");
            }

            if (_flags.Add(flag))
            {
                SaveToPrefs();
                Debug.Log($"[StoryStateManager] Flag set: {flag}");
                OnFlagSet?.Invoke(flag);
            }
        }

        /// <summary>
        /// Returns true if the given story flag has been set.
        /// </summary>
        public bool HasFlag(string flag)
        {
            return !string.IsNullOrEmpty(flag) && _flags.Contains(flag);
        }

        /// <summary>
        /// Returns true when every flag in required is currently set (or array is null/empty).
        /// </summary>
        public bool HasAll(string[] required)
        {
            if (required == null || required.Length == 0) return true;
            for (int i = 0; i < required.Length; i++)
            {
                if (!HasFlag(required[i])) return false;
            }
            return true;
        }

        /// <summary>
        /// Returns true when at least one flag in requiredAny is set (or array is null/empty).
        /// </summary>
        public bool HasAny(string[] requiredAny)
        {
            if (requiredAny == null || requiredAny.Length == 0) return true;
            for (int i = 0; i < requiredAny.Length; i++)
            {
                if (HasFlag(requiredAny[i])) return true;
            }
            return false;
        }

        /// <summary>
        /// Returns true if at least one flag in blocked is currently set.
        /// </summary>
        public bool HasAnyBlocked(string[] blocked)
        {
            if (blocked == null || blocked.Length == 0) return false;
            for (int i = 0; i < blocked.Length; i++)
            {
                if (HasFlag(blocked[i])) return true;
            }
            return false;
        }

        /// <summary>
        /// True when any story progression exists in the save slot.
        /// </summary>
        public bool HasAnyProgress() => _flags.Count > 0;

        /// <summary>
        /// Returns a copy of all active flags for debugging or level-start snapshots.
        /// </summary>
        public List<string> Snapshot()
        {
            return new List<string>(_flags);
        }

        /// <summary>
        /// Restores a previously captured flag snapshot (used by Restart Level).
        /// </summary>
        public void Restore(List<string> snapshot)
        {
            _flags.Clear();
            if (snapshot != null)
            {
                for (int i = 0; i < snapshot.Count; i++)
                {
                    if (!string.IsNullOrEmpty(snapshot[i]))
                    {
                        _flags.Add(snapshot[i]);
                    }
                }
            }
            SaveToPrefs();
            OnStateReset?.Invoke();
        }

        /// <summary>
        /// Clears all story flags and deletes saved progress (New Game / Restart Story).
        /// </summary>
        public void ClearAll()
        {
            _flags.Clear();
            PlayerPrefs.DeleteKey(PlayerPrefsKey);
            PlayerPrefs.Save();
            Debug.Log("[StoryStateManager] All story flags cleared.");
            OnStateReset?.Invoke();
        }

        private void SaveToPrefs()
        {
            FlagSavePayload payload = new FlagSavePayload();
            payload.flags.AddRange(_flags);
            PlayerPrefs.SetString(PlayerPrefsKey, JsonUtility.ToJson(payload));
            PlayerPrefs.Save();
        }

        private void LoadFromPrefs()
        {
            _flags.Clear();
            if (!PlayerPrefs.HasKey(PlayerPrefsKey)) return;

            string json = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;

            FlagSavePayload payload = JsonUtility.FromJson<FlagSavePayload>(json);
            if (payload != null && payload.flags != null)
            {
                for (int i = 0; i < payload.flags.Count; i++)
                {
                    if (!string.IsNullOrEmpty(payload.flags[i]))
                    {
                        _flags.Add(payload.flags[i]);
                    }
                }
            }
        }
    }
}
