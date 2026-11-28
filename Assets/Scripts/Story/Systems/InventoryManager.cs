using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Tracks story items acquired by the player. Owned items are derived directly from
    /// StoryStateManager flags so inventory persists seamlessly across scene transitions.
    /// </summary>
    public class InventoryManager : MonoBehaviour
    {
        public static InventoryManager Instance { get; private set; }

        /// <summary>
        /// Raised when a new story item is picked up during gameplay.
        /// </summary>
        public event Action<ItemData> OnItemAcquired;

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
        /// Grants an item by setting its flagOnPickup (no duplicate pickups if already owned).
        /// </summary>
        public void AddItem(ItemData item)
        {
            if (item == null || StoryStateManager.Instance == null) return;
            if (!string.IsNullOrEmpty(item.flagOnPickup) && !StoryStateManager.Instance.HasFlag(item.flagOnPickup))
            {
                StoryStateManager.Instance.SetFlag(item.flagOnPickup);
            }
        }

        /// <summary>
        /// Returns all story items whose pickup flag is currently active.
        /// </summary>
        public List<ItemData> GetOwnedItems()
        {
            List<ItemData> result = new List<ItemData>();
            StoryStateManager state = StoryStateManager.Instance;
            if (state == null || state.database == null || state.database.items == null) return result;

            ItemData[] all = state.database.items;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && state.HasFlag(all[i].flagOnPickup))
                {
                    result.Add(all[i]);
                }
            }
            return result;
        }

        private void HandleFlagSet(string flag)
        {
            StoryDatabase db = StoryStateManager.Instance != null ? StoryStateManager.Instance.database : null;
            if (db == null || db.items == null) return;

            for (int i = 0; i < db.items.Length; i++)
            {
                ItemData item = db.items[i];
                if (item != null && item.flagOnPickup == flag)
                {
                    OnItemAcquired?.Invoke(item);
                    BannerView.ShowToast($"Item Acquired: {item.displayName}");
                    StoryUiSfx.PlayConfirm();
                }
            }
        }
    }
}
