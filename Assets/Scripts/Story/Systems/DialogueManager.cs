using System;
using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wildlock.Story
{
    /// <summary>
    /// Controls playback of DialogueData ScriptableObjects with typewriter reveal,
    /// keyboard/click advancement, and branching player choices.
    /// Keeps narrative data (ScriptableObject) and rendering (DialogueView) decoupled.
    /// </summary>
    public class DialogueManager : MonoBehaviour
    {
        public static DialogueManager Instance { get; private set; }

        [Header("Typewriter Settings")]
        [Tooltip("Characters revealed per second during typewriter playback.")]
        public float charsPerSecond = 52f;

        private DialogueView _view;
        private DialogueData _current;
        private int _lineIndex;
        private bool _isPlaying;
        private bool _isTyping;
        private bool _waitingForChoice;
        private string _currentFullLine;
        private Coroutine _typingCoroutine;
        private Action _onFinishedCallback;
        private bool _skipNextFrameInput;

        /// <summary>
        /// True while a conversation box is open on screen.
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
        /// Registers the active scene's DialogueView so this persistent manager can drive UI display.
        /// </summary>
        public void RegisterView(DialogueView view)
        {
            _view = view;
            if (_view != null && !_isPlaying)
            {
                _view.Hide();
            }
        }

        /// <summary>
        /// Begins playing a DialogueData asset and invokes onFinished once the full chain completes.
        /// </summary>
        public void StartDialogue(DialogueData data, Action onFinished = null)
        {
            if (data == null || data.lines == null || data.lines.Length == 0)
            {
                if (data != null && !string.IsNullOrEmpty(data.flagToSetWhenFinished))
                {
                    StoryStateManager.Instance?.SetFlag(data.flagToSetWhenFinished);
                }
                onFinished?.Invoke();
                return;
            }

            if (_view == null)
            {
                _view = FindAnyObjectByType<DialogueView>(FindObjectsInactive.Include);
            }

            _current = data;
            _lineIndex = 0;
            _isPlaying = true;
            _waitingForChoice = false;
            _onFinishedCallback = onFinished;
            _skipNextFrameInput = true; // Ignore the same-frame E key press that triggered the conversation

            StoryInputGate.Push(this);
            StoryUiSfx.PlayOpen();

            if (_view != null) _view.Show();
            ShowCurrentLine();
        }

        private void Update()
        {
            if (!_isPlaying) return;

            if (_skipNextFrameInput)
            {
                _skipNextFrameInput = false;
                return;
            }

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (_waitingForChoice)
            {
                if (kb.digit1Key.wasPressedThisFrame) SelectChoice(0);
                else if (kb.digit2Key.wasPressedThisFrame) SelectChoice(1);
                else if (kb.digit3Key.wasPressedThisFrame) SelectChoice(2);
                return;
            }

            if (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame ||
                kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                Advance();
            }
#endif
        }

        /// <summary>
        /// Completes the currently typing line immediately, or moves to the next line/choice.
        /// Called by keyboard input and the DialogueView Next button.
        /// </summary>
        public void Advance()
        {
            if (!_isPlaying || _waitingForChoice) return;

            if (_isTyping)
            {
                if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
                _isTyping = false;
                if (_view != null)
                {
                    _view.SetBodyText(_currentFullLine);
                    _view.SetContinueHintVisible(true);
                }
                StoryUiSfx.PlayClick();
                return;
            }

            _lineIndex++;
            if (_current.lines != null && _lineIndex < _current.lines.Length)
            {
                StoryUiSfx.PlayClick();
                ShowCurrentLine();
                return;
            }

            // Reached end of lines: show choices if present
            if (_current.choices != null && _current.choices.Length > 0)
            {
                _waitingForChoice = true;
                if (_view != null)
                {
                    _view.ShowChoices(_current.choices, SelectChoice);
                }
                return;
            }

            CompleteCurrentAsset();
        }

        /// <summary>
        /// Resolves a player dialogue choice, sets flags, and plays follow-up dialogue if assigned.
        /// </summary>
        public void SelectChoice(int choiceIndex)
        {
            if (!_isPlaying || !_waitingForChoice || _current == null || _current.choices == null) return;
            if (choiceIndex < 0 || choiceIndex >= _current.choices.Length) return;

            DialogueChoice choice = _current.choices[choiceIndex];
            _waitingForChoice = false;
            StoryUiSfx.PlayConfirm();

            if (_view != null) _view.HideChoices();

            // Set both the choice flag and the node completion flag so story gating sees the outcome
            if (!string.IsNullOrEmpty(choice.flagToSet))
            {
                StoryStateManager.Instance?.SetFlag(choice.flagToSet);
            }
            if (!string.IsNullOrEmpty(_current.flagToSetWhenFinished))
            {
                StoryStateManager.Instance?.SetFlag(_current.flagToSetWhenFinished);
            }

            if (choice.next != null)
            {
                StartDialogue(choice.next, _onFinishedCallback);
            }
            else
            {
                CloseDialogueAndInvokeCallback();
            }
        }

        private void CompleteCurrentAsset()
        {
            string finishFlag = _current.flagToSetWhenFinished;
            DialogueData chained = _current.nextDialogue;

            if (!string.IsNullOrEmpty(finishFlag))
            {
                StoryStateManager.Instance?.SetFlag(finishFlag);
            }

            if (chained != null)
            {
                StartDialogue(chained, _onFinishedCallback);
            }
            else
            {
                CloseDialogueAndInvokeCallback();
            }
        }

        private void CloseDialogueAndInvokeCallback()
        {
            _isPlaying = false;
            _isTyping = false;
            _waitingForChoice = false;
            _current = null;

            if (_view != null) _view.Hide();
            StoryInputGate.Pop(this);

            Action cb = _onFinishedCallback;
            _onFinishedCallback = null;
            cb?.Invoke();
        }

        private void ShowCurrentLine()
        {
            DialogueLine line = _current.lines[_lineIndex];
            _currentFullLine = line.text ?? string.Empty;

            if (_view != null)
            {
                string speakerName = line.speaker != null ? line.speaker.displayName : "Narrator";
                Sprite portrait = line.speaker != null ? line.speaker.portrait : null;
                Color nameColor = line.speaker != null ? line.speaker.nameColor : Color.white;
                _view.SetSpeaker(speakerName, portrait, nameColor);
                _view.HideChoices();
                _view.SetContinueHintVisible(false);
            }

            if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
            _typingCoroutine = StartCoroutine(TypeLineRoutine(_currentFullLine));
        }

        private IEnumerator TypeLineRoutine(string fullText)
        {
            _isTyping = true;
            float visible = 0f;
            int lastCount = -1;

            while (visible < fullText.Length)
            {
                visible += Time.unscaledDeltaTime * charsPerSecond;
                int count = Mathf.Clamp(Mathf.FloorToInt(visible), 0, fullText.Length);
                if (count != lastCount)
                {
                    lastCount = count;
                    if (_view != null) _view.SetBodyText(fullText.Substring(0, count));
                }
                yield return null;
            }

            if (_view != null)
            {
                _view.SetBodyText(fullText);
                _view.SetContinueHintVisible(true);
            }
            _isTyping = false;
        }
    }
}
