using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Categories displayed in the Journal/Codex screen.
    /// </summary>
    public enum JournalCategory
    {
        Character = 0,
        Lore = 1,
        Document = 2,
        Clue = 3
    }

    /// <summary>
    /// Lore or clue discovery entry shown in the Journal/Codex and found-document popups.
    /// </summary>
    [CreateAssetMenu(fileName = "JRN_New", menuName = "Wildlock/Story/Journal Entry Data")]
    public class JournalEntryData : ScriptableObject
    {
        [Tooltip("Unique identifier for this journal entry.")]
        public string id;

        [Tooltip("Entry title shown in the journal list and document reader.")]
        public string title;

        [Tooltip("Journal tab category.")]
        public JournalCategory category = JournalCategory.Lore;

        [TextArea(4, 10)]
        [Tooltip("Full backstory, letter, or clue text revealed once unlocked.")]
        public string body;

        [Tooltip("Story flag whose presence unlocks this entry in the player's codex.")]
        public string unlockFlag;
    }
}
