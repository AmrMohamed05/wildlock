using System;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Conditional loading-screen recap text shown when a specific choice/progress flag is set.
    /// </summary>
    [Serializable]
    public class RecapVariant
    {
        [Tooltip("Flag that activates this variant recap on the loading screen.")]
        public string requiredFlag;

        [TextArea(2, 5)]
        [Tooltip("Variant recap text reflecting player choices or outcomes.")]
        public string text;
    }

    /// <summary>
    /// Scene, chapter, unlock gating, and loading-screen metadata for a story level.
    /// </summary>
    [CreateAssetMenu(fileName = "LVL_New", menuName = "Wildlock/Story/Level Data")]
    public class LevelData : ScriptableObject
    {
        [Tooltip("Unique identifier (e.g., LVL_1, LVL_2, LVL_3, LVL_MainMenu).")]
        public string id;

        [Tooltip("Unity scene name added to Build Settings.")]
        public string sceneName;

        [Tooltip("Chapter display title shown on Main Menu Level Select and Loading Screen.")]
        public string chapterTitle;

        [Tooltip("Narrative order index (1..3 for playable chapters, 0 for Main Menu).")]
        public int chapterNumber;

        [Tooltip("Required story flag to enter or unlock this level. Leave empty for Chapter 1 and Main Menu.")]
        public string unlockFlag;

        [TextArea(2, 5)]
        [Tooltip("Default recap / next-objective summary displayed during async scene loading.")]
        public string defaultRecap;

        [Tooltip("Choice-sensitive or epilogue recap variants checked in order before falling back to defaultRecap.")]
        public RecapVariant[] variants;

        /// <summary>
        /// Selects the first variant whose requiredFlag is active, or falls back to defaultRecap.
        /// </summary>
        public string ResolveRecap(StoryStateManager state)
        {
            if (state != null && variants != null)
            {
                for (int i = 0; i < variants.Length; i++)
                {
                    RecapVariant v = variants[i];
                    if (v != null && !string.IsNullOrEmpty(v.requiredFlag) && state.HasFlag(v.requiredFlag))
                    {
                        return v.text;
                    }
                }
            }
            return defaultRecap;
        }
    }
}
