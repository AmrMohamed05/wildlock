using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Central registry of all generated Story ScriptableObjects and valid story flags.
    /// Placed at Assets/Resources/StoryDatabase.asset so persistent managers can load it across scenes.
    /// </summary>
    [CreateAssetMenu(fileName = "StoryDatabase", menuName = "Wildlock/Story/Story Database")]
    public class StoryDatabase : ScriptableObject
    {
        public string[] allFlags;
        public SpeakerData[] speakers;
        public DialogueData[] dialogues;
        public ObjectiveData[] objectives;
        public ItemData[] items;
        public JournalEntryData[] journalEntries;
        public CutsceneData[] cutscenes;
        public LevelData[] levels;

        public LevelData FindLevelById(string levelId)
        {
            if (levels == null || string.IsNullOrEmpty(levelId)) return null;
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] != null && levels[i].id == levelId) return levels[i];
            }
            return null;
        }

        public LevelData FindLevelBySceneName(string sceneName)
        {
            if (levels == null || string.IsNullOrEmpty(sceneName)) return null;
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] != null && levels[i].sceneName == sceneName) return levels[i];
            }
            return null;
        }
    }
}
