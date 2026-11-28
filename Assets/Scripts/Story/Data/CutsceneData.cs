using System;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Single camera beat and subtitle inside a CutsceneData asset.
    /// </summary>
    [Serializable]
    public class CutsceneShot
    {
        [Tooltip("Name of the Transform inside StoryLevel/CutsceneAnchors where the cutscene camera moves.")]
        public string anchorName;

        [Tooltip("Optional speaker shown before the subtitle text.")]
        public SpeakerData speaker;

        [TextArea(2, 5)]
        [Tooltip("Subtitle or narration text for this shot.")]
        public string subtitle;

        [Tooltip("Duration in seconds before advancing to the next shot.")]
        public float duration = 4f;
    }

    /// <summary>
    /// ScriptableObject defining an in-engine Cinemachine cutscene or opening text crawl.
    /// </summary>
    [CreateAssetMenu(fileName = "CUT_New", menuName = "Wildlock/Story/Cutscene Data")]
    public class CutsceneData : ScriptableObject
    {
        [Tooltip("Unique identifier matching the GDD beat table (e.g., CUT_L1_Intro).")]
        public string id;

        [Tooltip("Ordered sequence of camera anchors and subtitles.")]
        public CutsceneShot[] shots;

        [Tooltip("Show cinematic top/bottom letterbox bars during playback.")]
        public bool letterbox = true;

        [Tooltip("Display shots as centered narrative crawl cards rather than bottom subtitles.")]
        public bool isTextCrawl;

        [Tooltip("Story flag guaranteed to be set whether the cutscene finishes normally or is skipped.")]
        public string flagOnFinish;
    }
}
