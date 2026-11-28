using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wildlock.Story
{
    /// <summary>
    /// Full-screen parchment reader popup shown when inspecting found documents (wanted posters,
    /// foreman letters, camp ledgers) directly in the world.
    /// </summary>
    public class DocumentView : MonoBehaviour
    {
        public static DocumentView Instance { get; private set; }
        public static bool IsOpen { get; private set; }

        public GameObject panelRoot;
        public TMP_Text titleText;
        public TMP_Text bodyText;
        public Button closeButton;

        private Action _onClosed;
        private bool _skipFirstFrame;

        private void Awake()
        {
            Instance = this;
            IsOpen = false;
            if (panelRoot != null) panelRoot.SetActive(false);
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }
        }

        private void OnDestroy()
        {
            if (IsOpen) Close();
        }

        public static void ShowDocument(JournalEntryData entry, Action onClosed = null)
        {
            if (Instance == null || entry == null)
            {
                onClosed?.Invoke();
                return;
            }
            Instance.OpenInternal(entry, onClosed);
        }

        private void OpenInternal(JournalEntryData entry, Action onClosed)
        {
            IsOpen = true;
            _onClosed = onClosed;
            _skipFirstFrame = true;
            StoryInputGate.Push(this);
            StoryUiSfx.PlayOpen();

            if (panelRoot != null) panelRoot.SetActive(true);
            if (titleText != null) titleText.text = entry.title;
            if (bodyText != null) bodyText.text = entry.body;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_skipFirstFrame)
            {
                _skipFirstFrame = false;
                return;
            }

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                Close();
            }
#endif
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (panelRoot != null) panelRoot.SetActive(false);
            StoryInputGate.Pop(this);
            StoryUiSfx.PlayClick();

            Action cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }
    }
}
