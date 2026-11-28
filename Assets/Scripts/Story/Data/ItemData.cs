using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Collectible story item stored in InventoryManager when picked up.
    /// </summary>
    [CreateAssetMenu(fileName = "ITEM_New", menuName = "Wildlock/Story/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Tooltip("Unique item identifier matching story.json.")]
        public string id;

        [Tooltip("Item title displayed in inventory slots and pickup banners.")]
        public string displayName;

        [Tooltip("Optional icon sprite; falls back to a styled badge if unassigned.")]
        public Sprite icon;

        [TextArea(3, 6)]
        [Tooltip("Lore-tied item description displayed when inspecting the item in the Inventory screen.")]
        public string loreDescription;

        [Tooltip("Story flag associated with owning this item so inventory persists cleanly across scenes.")]
        public string flagOnPickup;
    }
}
