using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wildlock.Story
{
    /// <summary>
    /// Journal / Codex screen toggled with [J]. Allows filtering unlocked entries by category
    /// (All, Character, Lore, Document, Clue) and reading backstory discoveries.
    /// </summary>
    public class JournalView : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        [Header("UI References")]
        public GameObject panelRoot;
        public Button[] entryButtons;
        public TMP_Text[] entryButtonLabels;
        public TMP_Text entryTitleText;
        public TMP_Text entryCategoryText;
        public TMP_Text entryBodyText;
        public Button allFilterBtn;
        public Button charFilterBtn;
        public Button loreFilterBtn;
        public Button docFilterBtn;
        public Button closeButton;

        private JournalCategory? _activeFilter;
        private List<JournalEntryData> _entries = new List<JournalEntryData>();

        private void Awake()
        {
            IsOpen = false;
            if (panelRoot != null) panelRoot.SetActive(false);

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

            BindFilter(allFilterBtn, null);
            BindFilter(charFilterBtn, JournalCategory.Character);
            BindFilter(loreFilterBtn, JournalCategory.Lore);
            BindFilter(docFilterBtn, JournalCategory.Document);

            if (entryButtons != null)
            {
                for (int i = 0; i < entryButtons.Length; i++)
                {
                    int idx = i;
                    if (entryButtons[i] != null)
                    {
                        entryButtons[i].onClick.RemoveAllListeners();
                        entryButtons[i].onClick.AddListener(() => SelectEntry(idx));
                    }
                }
            }
        }

        private void BindFilter(Button btn, JournalCategory? cat)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                _activeFilter = cat;
                StoryUiSfx.PlayClick();
                Populate();
            });
        }

        private void OnDestroy()
        {
            if (IsOpen) Close();
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.jKey.wasPressedThisFrame)
            {
                if (IsOpen) Close();
                else if (!StoryInputGate.IsBlocked) Open();
            }
            else if (IsOpen && kb.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
#endif
        }

        public void Open()
        {
            IsOpen = true;
            StoryInputGate.Push(this);
            Time.timeScale = 0f;
            StoryUiSfx.PlayOpen();
            if (panelRoot != null) panelRoot.SetActive(true);
            Populate();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Time.timeScale = 1f;
            if (panelRoot != null) panelRoot.SetActive(false);
            StoryInputGate.Pop(this);
            StoryUiSfx.PlayClick();
        }

        private void Populate()
        {
            _entries = JournalManager.Instance != null
                ? JournalManager.Instance.GetUnlockedEntries(_activeFilter)
                : new List<JournalEntryData>();

            if (entryButtons != null)
            {
                for (int i = 0; i < entryButtons.Length; i++)
                {
                    bool active = i < _entries.Count;
                    if (entryButtons[i] != null) entryButtons[i].gameObject.SetActive(active);
                    if (active && entryButtonLabels != null && i < entryButtonLabels.Length && entryButtonLabels[i] != null)
                    {
                        entryButtonLabels[i].text = _entries[i].title;
                    }
                }
            }

            if (_entries.Count > 0)
            {
                SelectEntry(0);
            }
            else
            {
                if (entryTitleText != null) entryTitleText.text = "No Entries Recorded";
                if (entryCategoryText != null) entryCategoryText.text = "";
                if (entryBodyText != null) entryBodyText.text = "Speak with allies and inspect posters, ledgers, and letters to record Wildlock lore.";
            }
        }

        private void SelectEntry(int index)
        {
            if (index < 0 || index >= _entries.Count) return;
            StoryUiSfx.PlaySelect();
            JournalEntryData e = _entries[index];
            if (entryTitleText != null) entryTitleText.text = e.title;
            if (entryCategoryText != null) entryCategoryText.text = e.category.ToString().ToUpperInvariant();
            if (entryBodyText != null) entryBodyText.text = e.body;
        }
    }
}
