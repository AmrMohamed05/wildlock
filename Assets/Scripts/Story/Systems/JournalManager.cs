using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Manages unlocked Journal/Codex entries derived from StoryStateManager flags.
    /// Broadcasts discovery events so the HUD shows a toast whenever new lore is unlocked.
    /// </summary>
    public class JournalManager : MonoBehaviour
    {
        public static JournalManager Instance { get; private set; }

        /// <summary>
        /// Raised when a new journal entry becomes unlocked.
        /// </summary>
        public event Action<JournalEntryData> OnEntryUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet += HandleFlagSet;
            }
        }

        private void OnDestroy()
        {
            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet -= HandleFlagSet;
            }
        }

        /// <summary>
        /// Returns all unlocked journal entries, optionally filtered by category.
        /// </summary>
        public List<JournalEntryData> GetUnlockedEntries(JournalCategory? filter = null)
        {
            List<JournalEntryData> list = new List<JournalEntryData>();
            StoryStateManager state = StoryStateManager.Instance;
            if (state == null || state.database == null || state.database.journalEntries == null) return list;

            JournalEntryData[] all = state.database.journalEntries;
            for (int i = 0; i < all.Length; i++)
            {
                JournalEntryData entry = all[i];
                if (entry == null) continue;
                if (filter.HasValue && entry.category != filter.Value) continue;
                if (state.HasFlag(entry.unlockFlag))
                {
                    list.Add(entry);
                }
            }
            return list;
        }

        private void HandleFlagSet(string flag)
        {
            StoryDatabase db = StoryStateManager.Instance != null ? StoryStateManager.Instance.database : null;
            if (db == null || db.journalEntries == null) return;

            bool showedToast = false;
            for (int i = 0; i < db.journalEntries.Length; i++)
            {
                JournalEntryData entry = db.journalEntries[i];
                if (entry != null && entry.unlockFlag == flag)
                {
                    OnEntryUnlocked?.Invoke(entry);
                    if (!showedToast)
                    {
                        BannerView.ShowToast($"Journal Updated: {entry.title}");
                        showedToast = true;
                    }
                }
            }
        }
    }
}
