using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Persistent audio helper for story UI interactions (Kenney CC0 interface sounds).
    /// Lives on the StorySystems DontDestroyOnLoad prefab.
    /// </summary>
    public class StoryUiSfx : MonoBehaviour
    {
        public static StoryUiSfx Instance { get; private set; }

        [Header("Kenney UI Clips")]
        public AudioClip clickClip;
        public AudioClip selectClip;
        public AudioClip confirmClip;
        public AudioClip errorClip;
        public AudioClip openClip;
        public AudioClip scrollClip;

        private AudioSource _source;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _source = GetComponent<AudioSource>();
            if (_source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
            }
        }

        public static void PlayClick() => Play(Instance != null ? Instance.clickClip : null, 0.65f);
        public static void PlaySelect() => Play(Instance != null ? Instance.selectClip : null, 0.55f);
        public static void PlayConfirm() => Play(Instance != null ? Instance.confirmClip : null, 0.7f);
        public static void PlayError() => Play(Instance != null ? Instance.errorClip : null, 0.75f);
        public static void PlayOpen() => Play(Instance != null ? Instance.openClip : null, 0.6f);
        public static void PlayScroll() => Play(Instance != null ? Instance.scrollClip : null, 0.35f);

        private static void Play(AudioClip clip, float volume)
        {
            if (Instance == null || Instance._source == null || clip == null) return;
            Instance._source.PlayOneShot(clip, volume);
        }
    }
}
