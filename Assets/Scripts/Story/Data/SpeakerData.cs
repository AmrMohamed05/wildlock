using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Stores identity and presentation metadata for a speaking character in dialogue and cutscenes.
    /// Kept separate from logic and UI so speakers can be authored as reusable assets.
    /// </summary>
    [CreateAssetMenu(fileName = "Speaker_New", menuName = "Wildlock/Story/Speaker Data")]
    public class SpeakerData : ScriptableObject
    {
        [Tooltip("Unique identifier matching story.json (e.g., Adam, Silas, Brass, Lu).")]
        public string id;

        [Tooltip("Character name shown in the dialogue header and cutscene subtitles.")]
        public string displayName;

        [Tooltip("Portrait sprite rendered inside the dialogue portrait frame.")]
        public Sprite portrait;

        [Tooltip("Accent color used for the speaker's name tag.")]
        public Color nameColor = new Color(0.95f, 0.78f, 0.35f, 1f);
    }
}
