using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Persists Master Audio Volume in PlayerPrefs and applies it to AudioListener.volume across all scenes.
    /// </summary>
    public static class StoryAudioSettings
    {
        private const string VolumePrefKey = "Wildlock.Story.MasterVolume";
        private static readonly float[] Presets = { 1.0f, 0.75f, 0.50f, 0.25f, 0.0f };

        public static float MasterVolume { get; private set; } = 1.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeOnLoad()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, 1.0f));
            AudioListener.volume = MasterVolume;
        }

        public static void SetVolume(float volume)
        {
            MasterVolume = Mathf.Clamp01(volume);
            AudioListener.volume = MasterVolume;
            PlayerPrefs.SetFloat(VolumePrefKey, MasterVolume);
            PlayerPrefs.Save();
        }

        public static float CyclePreset()
        {
            int nextIndex = 0;
            for (int i = 0; i < Presets.Length; i++)
            {
                if (Mathf.Abs(MasterVolume - Presets[i]) < 0.08f)
                {
                    nextIndex = (i + 1) % Presets.Length;
                    break;
                }
            }
            SetVolume(Presets[nextIndex]);
            return MasterVolume;
        }

        public static string GetFormattedLabel()
        {
            int pct = Mathf.RoundToInt(MasterVolume * 100f);
            return pct <= 0 ? "Audio: MUTED" : $"Audio Volume: {pct}%";
        }
    }
}
