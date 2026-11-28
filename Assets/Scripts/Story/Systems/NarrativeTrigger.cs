using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wildlock.Story
{
    /// <summary>
    /// Connects world objects, trigger zones, NPCs, documents, and pickups to the story system.
    /// Supports ZoneEnter, Interact ("Press E"), and AutoOnStart modes, gates on StoryStateManager flags,
    /// plays lockedDialogue if prerequisites are unmet, and fires once unless intentionally reset.
    /// </summary>
    public class NarrativeTrigger : MonoBehaviour
    {
        public enum TriggerMode
        {
            Interact = 0,
            ZoneEnter = 1,
            AutoOnStart = 2
        }

        private static NarrativeTrigger _activePromptTrigger;
        private static int _lastPromptFrame = -1;
        private static bool _narrativeOwnsPrompt;

        /// <summary>
        /// True during frames when a nearby Interact NarrativeTrigger holds the E prompt.
        /// </summary>
        public static bool HasActivePrompt => _activePromptTrigger != null;

        [Header("Trigger Identity & Mode")]
        public string beatId;
        public TriggerMode mode = TriggerMode.Interact;
        public float interactRadius = 3.4f;
        public string promptLabel = "Inspect";
        public bool fireOnce = true;

        [Header("Story Gate Conditions")]
        [Tooltip("All of these flags must be set for the main sequence to trigger.")]
        public string[] requiredFlags;
        [Tooltip("If non-empty, at least one of these flags must be set.")]
        public string[] requiredAnyFlags;
        [Tooltip("If any of these flags is set, this trigger stays silent/inactive.")]
        public string[] blockedFlags;

        [Header("Narrative Payloads (ScriptableObjects Only)")]
        public DialogueData lockedDialogue;
        public CutsceneData cutscene;
        public DialogueData dialogue;
        public ItemData itemToGive;
        public JournalEntryData documentToShow;
        public string flagOnComplete;
        public LevelData levelToLoad;

        [Header("World Effects on Completion")]
        public bool playExplosionSfx;
        public bool playDoorSfx;
        public AudioClip customDoorClip;
        public GameObject[] activateOnComplete;
        public GameObject[] deactivateOnComplete;

        private bool _hasFiredThisSession;
        private bool _isExecuting;

        /// <summary>
        /// True once this trigger has already completed (checked against flagOnComplete so state persists across reloads).
        /// </summary>
        public bool IsAlreadyCompleted
        {
            get
            {
                if (!fireOnce) return false;
                if (_hasFiredThisSession) return true;
                if (StoryStateManager.Instance == null) return false;
                if (!string.IsNullOrEmpty(flagOnComplete) && StoryStateManager.Instance.HasFlag(flagOnComplete)) return true;
                return dialogue != null &&
                       !string.IsNullOrEmpty(dialogue.flagToSetWhenFinished) &&
                       StoryStateManager.Instance.HasFlag(dialogue.flagToSetWhenFinished);
            }
        }

        private void Start()
        {
            ApplyPersistentVisualState();

            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet += HandleStoryChanged;
                StoryStateManager.Instance.OnStateReset += ApplyPersistentVisualState;
            }

            if (mode == TriggerMode.AutoOnStart && !IsAlreadyCompleted && ArePrerequisitesMet() && !IsBlocked())
            {
                ExecuteSequence();
            }
        }

        private void OnDestroy()
        {
            if (_activePromptTrigger == this) _activePromptTrigger = null;
            if (StoryStateManager.Instance != null)
            {
                StoryStateManager.Instance.OnFlagSet -= HandleStoryChanged;
                StoryStateManager.Instance.OnStateReset -= ApplyPersistentVisualState;
            }
        }

        private void HandleStoryChanged(string flag)
        {
            ApplyPersistentVisualState();
        }

        private void ApplyPersistentVisualState()
        {
            if (IsAlreadyCompleted)
            {
                SetWorldObjectsState(true);
            }
        }

        private void Update()
        {
            if (mode != TriggerMode.Interact) return;
            if (Time.frameCount == _lastPromptFrame) return; // Process selection once per frame across all triggers

            SelectBestInteractTriggerThisFrame();

#if ENABLE_INPUT_SYSTEM
            if (_activePromptTrigger != null && !StoryInputGate.IsBlocked)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    NarrativeTrigger target = _activePromptTrigger;
                    _activePromptTrigger = null;
                    InteractionPromptView.HidePrompt();
                    target.TryTrigger();
                }
            }
#endif
        }

        private static void SelectBestInteractTriggerThisFrame()
        {
            _lastPromptFrame = Time.frameCount;
            _activePromptTrigger = null;

            if (StoryInputGate.IsBlocked || WildlockPlayerController.Instance == null)
            {
                if (_narrativeOwnsPrompt)
                {
                    _narrativeOwnsPrompt = false;
                    InteractionPromptView.HidePrompt();
                }
                return;
            }

            Vector3 playerPos = WildlockPlayerController.Instance.transform.position;
            NarrativeTrigger[] all = FindObjectsByType<NarrativeTrigger>(FindObjectsSortMode.None);
            float bestDist = float.MaxValue;

            for (int i = 0; i < all.Length; i++)
            {
                NarrativeTrigger nt = all[i];
                if (nt == null || nt.mode != TriggerMode.Interact || !nt.CanDisplayPrompt()) continue;

                float d = Vector3.Distance(playerPos, nt.transform.position);
                if (d <= nt.interactRadius && d < bestDist)
                {
                    bestDist = d;
                    _activePromptTrigger = nt;
                }
            }

            if (_activePromptTrigger != null)
            {
                _narrativeOwnsPrompt = true;
                InteractionPromptView.ShowPrompt($"[E] {_activePromptTrigger.promptLabel}");
            }
            else if (_narrativeOwnsPrompt)
            {
                _narrativeOwnsPrompt = false;
                InteractionPromptView.HidePrompt();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (mode != TriggerMode.ZoneEnter) return;
            if (other.GetComponentInParent<WildlockPlayerController>() == null) return;
            TryTrigger();
        }

        /// <summary>
        /// Evaluates gating flags and either executes the main narrative sequence or plays lockedDialogue.
        /// </summary>
        public void TryTrigger()
        {
            if (_isExecuting || IsAlreadyCompleted || IsBlocked()) return;

            if (!ArePrerequisitesMet())
            {
                if (lockedDialogue != null && DialogueManager.Instance != null)
                {
                    DialogueManager.Instance.StartDialogue(lockedDialogue);
                }
                else
                {
                    StoryUiSfx.PlayError();
                    BannerView.ShowToast("Not ready yet — check your active objective.");
                }
                return;
            }

            ExecuteSequence();
        }

        private bool CanDisplayPrompt()
        {
            if (_isExecuting || IsAlreadyCompleted || IsBlocked()) return false;
            return ArePrerequisitesMet() || lockedDialogue != null;
        }

        private bool ArePrerequisitesMet()
        {
            StoryStateManager state = StoryStateManager.Instance;
            if (state == null) return true;
            return state.HasAll(requiredFlags) && state.HasAny(requiredAnyFlags);
        }

        private bool IsBlocked()
        {
            StoryStateManager state = StoryStateManager.Instance;
            return state != null && state.HasAnyBlocked(blockedFlags);
        }

        private void ExecuteSequence()
        {
            _isExecuting = true;

            if (playExplosionSfx)
            {
                WildlockAudioSynth.PlaySoundAt(transform.position, WildlockAudioSynth.SoundType.Explosion, 0.9f);
            }
            if (playDoorSfx)
            {
                if (customDoorClip != null)
                {
                    AudioSource.PlayClipAtPoint(customDoorClip, transform.position, 0.85f);
                }
                else
                {
                    WildlockAudioSynth.PlaySoundAt(transform.position, WildlockAudioSynth.SoundType.DoorSwing, 0.8f);
                }
            }

            if (cutscene != null && CutsceneController.Instance != null)
            {
                CutsceneController.Instance.Play(cutscene, OnCutsceneStepDone);
            }
            else
            {
                OnCutsceneStepDone();
            }
        }

        private void OnCutsceneStepDone()
        {
            if (dialogue != null && DialogueManager.Instance != null)
            {
                DialogueManager.Instance.StartDialogue(dialogue, OnDialogueStepDone);
            }
            else
            {
                OnDialogueStepDone();
            }
        }

        private void OnDialogueStepDone()
        {
            if (itemToGive != null)
            {
                InventoryManager.Instance?.AddItem(itemToGive);
            }

            if (documentToShow != null)
            {
                if (!string.IsNullOrEmpty(documentToShow.unlockFlag))
                {
                    StoryStateManager.Instance?.SetFlag(documentToShow.unlockFlag);
                }
                DocumentView.ShowDocument(documentToShow, CompleteTrigger);
                return;
            }

            CompleteTrigger();
        }

        private void CompleteTrigger()
        {
            _hasFiredThisSession = true;
            _isExecuting = false;

            if (!string.IsNullOrEmpty(flagOnComplete))
            {
                StoryStateManager.Instance?.SetFlag(flagOnComplete);
            }

            SetWorldObjectsState(true);

            if (levelToLoad != null && LevelTransitionManager.Instance != null)
            {
                LevelTransitionManager.Instance.LoadLevel(levelToLoad);
            }
        }

        private void SetWorldObjectsState(bool triggered)
        {
            if (activateOnComplete != null)
            {
                for (int i = 0; i < activateOnComplete.Length; i++)
                {
                    if (activateOnComplete[i] != null) activateOnComplete[i].SetActive(triggered);
                }
            }

            if (deactivateOnComplete != null)
            {
                for (int i = 0; i < deactivateOnComplete.Length; i++)
                {
                    if (deactivateOnComplete[i] != null) deactivateOnComplete[i].SetActive(!triggered);
                }
            }
        }

        /// <summary>
        /// Allows designers to intentionally reset a single-fire trigger during Editor testing.
        /// </summary>
        [ContextMenu("Reset Narrative Trigger")]
        public void ResetTrigger()
        {
            _hasFiredThisSession = false;
            _isExecuting = false;
            SetWorldObjectsState(false);
        }
    }
}
