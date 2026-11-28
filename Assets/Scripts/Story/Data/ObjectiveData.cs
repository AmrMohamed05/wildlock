using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Data asset defining one story-driven mission objective.
    /// ObjectiveManager evaluates its required/completion flags dynamically against StoryStateManager.
    /// </summary>
    [CreateAssetMenu(fileName = "OBJ_New", menuName = "Wildlock/Story/Objective Data")]
    public class ObjectiveData : ScriptableObject
    {
        [Tooltip("Unique identifier for this objective.")]
        public string id;

        [Tooltip("Level identifier where this objective applies (e.g., LVL_1, LVL_2, LVL_3).")]
        public string levelId;

        [TextArea(1, 3)]
        [Tooltip("HUD objective text. Supports the {gems} token for live gem counts.")]
        public string text;

        [Tooltip("Display sort order when multiple objectives are active simultaneously.")]
        public int order;

        [Tooltip("All of these flags must be set for the objective to become active.")]
        public string[] requiredFlags;

        [Tooltip("If non-empty, at least one of these flags must be set for the objective to become active.")]
        public string[] requiredAnyFlags;

        [Tooltip("Flag that marks this objective complete and hides it from the active tracker.")]
        public string completeFlag;

        [Tooltip("Optional side objectives are styled differently and do not block story progression.")]
        public bool optional;
    }
}
