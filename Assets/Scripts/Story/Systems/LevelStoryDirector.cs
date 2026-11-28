using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Coordinates level-specific story startup, intro cutscenes, ambient audio, lighting overrides,
    /// and bridging Assignment 1/2 gameplay milestones (such as Gem Grab counts) into StoryStateManager flags.
    /// </summary>
    public class LevelStoryDirector : MonoBehaviour
    {
        [Header("Chapter Identity")]
        public LevelData levelData;
        public CutsceneData introCutscene;

        [Header("Level Lighting & Bounds")]
        [Tooltip("When true, forces Midnight/Cavern darkness and disables directional sun light (Level 2).")]
        public bool forceDarkCaveMode;
        [Range(0f, 1f)]
        public float overrideTimeOfDay = -1f;
        public float overrideFogDensity = -1f;
        public Color overrideFogColor = Color.black;

        [Header("Ambience & Music")]
        public AudioClip levelMusicClip;
        public float musicVolume = 0.22f;
        public AudioClip levelAmbienceClip;
        public float ambienceVolume = 0.30f;

        [Header("Gameplay-to-Story Flag Bridges")]
        [Tooltip("If true (Level 1), reaching 5 gems after meeting Silas sets 'gemsRecovered'.")]
        public bool enableLevel1GemBridge;
        [Tooltip("If true (Level 3), winning the 30-second Gem Grab hold after meeting Lu sets 'gemsHeld'.")]
        public bool enableLevel3ShowdownBridge;

        [Header("Optional Consequence Actors (Activated by Flag)")]
        [Tooltip("Friendly NPC activated only in the spareBrass branch (e.g., Brass at Level 3).")]
        public GameObject allyBrassOnSpare;
        public string allyRequiredFlag = "spareBrass";

        private AudioSource _musicSource;
        private AudioSource _ambienceSource;

        private void Start()
        {
            if (LevelTransitionManager.Instance == null || !LevelTransitionManager.Instance.IsTransitioning)
            {
                StoryInputGate.ClearAll();
            }

            if (WildlockGameManager.Instance != null)
            {
                WildlockGameManager.Instance.legacyHudEnabled = false;
                WildlockGameManager.Instance.showChecklistOverlay = false;
            }

            if (WildlockPlayerController.Instance != null)
            {
                WildlockPlayerController.Instance.LockToCharacterSkin("Adam");
            }

            CleanUpArenaPrimitives();
            LevelTransitionManager.Instance?.CaptureLevelSnapshot(levelData);
            ApplyLightingPreset();
            StartLevelAudio();
            RefreshBranchActors();

            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet += OnFlagUpdated;
            }

            ObjectiveManager.Instance?.RefreshObjectives();

            // Play the chapter's opening cutscene once if its finish flag is not yet set
            if (introCutscene != null &&
                (string.IsNullOrEmpty(introCutscene.flagOnFinish) ||
                 StoryStateManager.Instance == null ||
                 !StoryStateManager.Instance.HasFlag(introCutscene.flagOnFinish)))
            {
                CutsceneController.Instance?.Play(introCutscene);
            }
        }

        private void OnDestroy()
        {
            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet -= OnFlagUpdated;
            }
        }

        private void OnFlagUpdated(string flag)
        {
            RefreshBranchActors();
        }

        private void Update()
        {
            StoryStateManager state = StoryStateManager.Instance;
            WildlockGameManager gm = WildlockGameManager.Instance;
            if (state == null || gm == null) return;

            // Beat B5 (Level 1): Recover 5 gems after speaking with Silas
            if (enableLevel1GemBridge && !state.HasFlag("gemsRecovered"))
            {
                if (state.HasFlag("metSilas") && gm.playerGems >= 5)
                {
                    state.SetFlag("gemsRecovered");
                    BannerView.ShowToast("5 Rubies Recovered — Brass Harlan spotted behind the stables!");
                }
            }

            // Beat B17 (Level 3): Hold 10 gems for 30s (matchWon) after confronting Lu Vance
            if (enableLevel3ShowdownBridge && !state.HasFlag("gemsHeld"))
            {
                if (state.HasFlag("metLu") && gm.matchWon)
                {
                    state.SetFlag("gemsHeld");
                    BannerView.ShowToast("Showdown Held! Seal the Mother Vein at the Mine Cart!");
                }
            }
        }

        private void RefreshBranchActors()
        {
            if (allyBrassOnSpare != null && StoryStateManager.Instance != null)
            {
                bool active = StoryStateManager.Instance.HasFlag(allyRequiredFlag);
                if (allyBrassOnSpare.activeSelf != active)
                {
                    allyBrassOnSpare.SetActive(active);
                }
            }
        }

        /// <summary>
        /// Removes unnecessary Assignment 2 primitive arena clutter (spheres, cylinders, jump pads,
        /// lever orbs, rising cubes, duplicate Sheriff Adam, and placeholder grave/bar blocks) at chapter start
        /// while ensuring Level 1 has street-level ruby pickups so the 5-gem beat plays smoothly.
        /// </summary>
        private void CleanUpArenaPrimitives()
        {
            string[] clutterNames =
            {
                "Interactive_Arena_Mechanics",
                "Sheriff_Adam (Duo Partner)",
                "player",
                "player (1)",
                "player (2)",
                "player (3)",
                "Env_GraveMound",
                "Env_GraveCrossV",
                "Env_GraveCrossH",
                "BarCounterMarker"
            };

            foreach (string goName in clutterNames)
            {
                GameObject go = GameObject.Find(goName);
                if (go != null) go.SetActive(false);
            }

            WildlockGameManager gm = WildlockGameManager.Instance;
            if (gm != null)
            {
                gm.sheriffArmoryGate = null;
                if (enableLevel1GemBridge)
                {
                    Vector3[] streetRubies =
                    {
                        new Vector3(-118.5f, 0.65f, -8.5f),
                        new Vector3(-124.5f, 0.65f, -4.0f),
                        new Vector3(-129.5f, 0.65f, 1.5f),
                        new Vector3(-133.0f, 0.65f, -12.0f)
                    };
                    foreach (Vector3 pos in streetRubies)
                    {
                        gm.SpawnCollectibleGemAt(pos);
                    }
                }
            }
        }

        private void ApplyLightingPreset()
        {
            WildlockLightingManager lm = WildlockLightingManager.Instance;
            if (lm != null && overrideTimeOfDay >= 0f)
            {
                lm.timeOfDay = overrideTimeOfDay;
                lm.autoCycleTime = false;
            }

            if (forceDarkCaveMode)
            {
                if (lm != null)
                {
                    lm.lockEnvironmentLighting = true;
                    if (lm.directionalSunLight != null) lm.directionalSunLight.enabled = false;
                    lm.ApplyLanternState(false, false); // Let player light it via [F] as prompted by objective
                    lm.isPlayerInDarkZone = true;
                    lm.currentDarkZoneName = "The Hollow Mine";
                }
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.16f, 0.14f, 0.22f);
                RenderSettings.ambientIntensity = 0.55f;
            }

            if (overrideFogDensity >= 0f)
            {
                RenderSettings.fog = true;
                RenderSettings.fogDensity = overrideFogDensity;
                if (overrideFogColor != Color.black) RenderSettings.fogColor = overrideFogColor;
            }
        }

        private void StartLevelAudio()
        {
            if (levelMusicClip != null)
            {
                _musicSource = gameObject.AddComponent<AudioSource>();
                _musicSource.clip = levelMusicClip;
                _musicSource.loop = true;
                _musicSource.volume = musicVolume;
                _musicSource.spatialBlend = 0f;
                _musicSource.Play();
            }

            if (levelAmbienceClip != null)
            {
                _ambienceSource = gameObject.AddComponent<AudioSource>();
                _ambienceSource.clip = levelAmbienceClip;
                _ambienceSource.loop = true;
                _ambienceSource.volume = ambienceVolume;
                _ambienceSource.spatialBlend = 0f;
                _ambienceSource.Play();
            }
        }
    }
}
