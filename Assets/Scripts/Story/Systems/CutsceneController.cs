using System;
using System.Collections;
using UnityEngine;
using Unity.Cinemachine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wildlock.Story
{
    /// <summary>
    /// Plays in-engine Cinemachine cutscenes and opening text crawls from CutsceneData ScriptableObjects.
    /// Always skippable via Enter/Backspace and guarantees flagOnFinish is set when ended.
    /// </summary>
    public class CutsceneController : MonoBehaviour
    {
        public static CutsceneController Instance { get; private set; }

        private CutsceneView _view;
        private bool _isPlaying;
        private bool _skipRequested;

        /// <summary>
        /// True while any cutscene or opening crawl is currently playing.
        /// </summary>
        public bool IsPlaying => _isPlaying;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        /// <summary>
        /// Registers the active scene's CutsceneView display panel.
        /// </summary>
        public void RegisterView(CutsceneView view)
        {
            _view = view;
            if (_view != null && !_isPlaying) _view.Hide();
        }

        /// <summary>
        /// Plays a CutsceneData sequence, moving StoryCutsceneCam across named scene anchors.
        /// </summary>
        public void Play(CutsceneData data, Action onComplete = null)
        {
            if (data == null || data.shots == null || data.shots.Length == 0)
            {
                if (data != null && !string.IsNullOrEmpty(data.flagOnFinish))
                {
                    StoryStateManager.Instance?.SetFlag(data.flagOnFinish);
                }
                onComplete?.Invoke();
                return;
            }

            StartCoroutine(PlayRoutine(data, onComplete));
        }

        private void Update()
        {
            if (!_isPlaying) return;
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
            {
                _skipRequested = true;
            }
#endif
        }

        /// <summary>
        /// Triggers an immediate skip of the active cutscene (bound to UI skip button or keyboard).
        /// </summary>
        public void RequestSkip()
        {
            if (_isPlaying) _skipRequested = true;
        }

        private IEnumerator PlayRoutine(CutsceneData data, Action onComplete)
        {
            _isPlaying = true;
            _skipRequested = false;
            StoryInputGate.Push(this);

            if (_view == null)
            {
                _view = FindAnyObjectByType<CutsceneView>(FindObjectsInactive.Include);
            }

            CinemachineCamera cutCam = FindCutsceneCamera();
            Transform anchorsRoot = FindAnchorsRoot();

            if (cutCam != null)
            {
                cutCam.Priority = new PrioritySettings { Enabled = true, Value = 100 };
            }

            if (_view != null)
            {
                _view.Show(data.letterbox, data.isTextCrawl);
            }

            // Advance one frame so Enter presses from preceding prompts don't immediately skip
            yield return null;
            _skipRequested = false;

            for (int i = 0; i < data.shots.Length; i++)
            {
                if (_skipRequested) break;

                CutsceneShot shot = data.shots[i];
                Vector3 shotBasePos = cutCam != null ? cutCam.transform.position : Vector3.zero;
                Quaternion shotBaseRot = cutCam != null ? cutCam.transform.rotation : Quaternion.identity;
                bool hasValidAnchor = false;
                if (cutCam != null && anchorsRoot != null && !string.IsNullOrEmpty(shot.anchorName))
                {
                    Transform anchor = anchorsRoot.Find(shot.anchorName);
                    if (anchor != null)
                    {
                        shotBasePos = anchor.position;
                        shotBaseRot = anchor.rotation;
                        cutCam.transform.SetPositionAndRotation(shotBasePos, shotBaseRot);
                        hasValidAnchor = true;
                    }
                }

                if (_view != null)
                {
                    string spk = shot.speaker != null ? shot.speaker.displayName : string.Empty;
                    Color spkCol = shot.speaker != null ? shot.speaker.nameColor : new Color(0.95f, 0.78f, 0.35f);
                    _view.SetSubtitle(spk, spkCol, shot.subtitle, data.isTextCrawl);
                }

                float elapsed = 0f;
                float dur = Mathf.Max(0.5f, shot.duration);
                while (elapsed < dur && !_skipRequested)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float norm = Mathf.Clamp01(elapsed / dur);
                    if (cutCam != null && hasValidAnchor)
                    {
                        float smooth = Mathf.SmoothStep(0f, 1f, norm);
                        Vector3 drift = (shotBaseRot * Vector3.forward) * (smooth * 0.85f)
                                      + (shotBaseRot * Vector3.right) * (Mathf.Sin(smooth * Mathf.PI) * 0.35f);
                        cutCam.transform.SetPositionAndRotation(shotBasePos + drift, shotBaseRot);
                    }
                    if (_view != null && data.isTextCrawl)
                    {
                        _view.UpdateCrawlProgress(norm);
                    }
                    yield return null;
                }
            }

            if (cutCam != null)
            {
                cutCam.Priority = new PrioritySettings { Enabled = true, Value = 1 };
            }

            if (_view != null) _view.Hide();
            _isPlaying = false;
            StoryInputGate.Pop(this);

            if (!string.IsNullOrEmpty(data.flagOnFinish))
            {
                StoryStateManager.Instance?.SetFlag(data.flagOnFinish);
            }

            onComplete?.Invoke();
        }

        private static CinemachineCamera FindCutsceneCamera()
        {
            GameObject camGo = GameObject.Find("StoryCutsceneCam");
            return camGo != null ? camGo.GetComponent<CinemachineCamera>() : null;
        }

        private static Transform FindAnchorsRoot()
        {
            GameObject root = GameObject.Find("CutsceneAnchors");
            return root != null ? root.transform : null;
        }
    }
}
