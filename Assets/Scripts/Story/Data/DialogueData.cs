using System;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Single spoken line inside a DialogueData asset.
    /// </summary>
    [Serializable]
    public class DialogueLine
    {
        [Tooltip("Character speaking this line.")]
        public SpeakerData speaker;

        [TextArea(2, 5)]
        [Tooltip("Dialogue text revealed with a typewriter effect.")]
        public string text;
    }

    /// <summary>
    /// Branching choice presented after the final line of a DialogueData asset.
    /// </summary>
    [Serializable]
    public class DialogueChoice
    {
        [Tooltip("Button label presented to the player.")]
        public string text;

        [Tooltip("Story flag recorded in StoryStateManager when this choice is selected.")]
        public string flagToSet;

        [Tooltip("Optional follow-up dialogue played immediately after choosing this option.")]
        public DialogueData next;
    }

    /// <summary>
    /// ScriptableObject representing a complete conversation or monologue beat.
    /// All narrative dialogue lives in generated .asset files rather than scripts.
    /// </summary>
    [CreateAssetMenu(fileName = "DLG_New", menuName = "Wildlock/Story/Dialogue Data")]
    public class DialogueData : ScriptableObject
    {
        [Tooltip("Unique identifier matching the GDD beat table (e.g., DLG_L1_MeetSilas).")]
        public string id;

        [Tooltip("Sequential dialogue lines shown one at a time.")]
        public DialogueLine[] lines;

        [Tooltip("Optional player choices shown after the final line. Leave empty for linear dialogue.")]
        public DialogueChoice[] choices;

        [Tooltip("Story flag automatically set once this conversation finishes (after lines and choice resolution).")]
        public string flagToSetWhenFinished;

        [Tooltip("Optional chained dialogue when no choices are defined.")]
        public DialogueData nextDialogue;
    }
}
