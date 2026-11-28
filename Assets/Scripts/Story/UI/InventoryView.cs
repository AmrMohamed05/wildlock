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
    /// Lore-rich Inventory screen toggled with [I]. Lists all collected story items
    /// and displays each item's narrative lore description when clicked.
    /// </summary>
    public class InventoryView : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        [Header("UI References")]
        public GameObject panelRoot;
        public Button[] itemButtons;
        public TMP_Text[] itemButtonLabels;
        public TMP_Text detailTitleText;
        public TMP_Text detailBodyText;
        public Button closeButton;

        private List<ItemData> _items = new List<ItemData>();

        private void Awake()
        {
            IsOpen = false;
            if (panelRoot != null) panelRoot.SetActive(false);
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

            if (itemButtons != null)
            {
                for (int i = 0; i < itemButtons.Length; i++)
                {
                    int idx = i;
                    if (itemButtons[i] != null)
                    {
                        itemButtons[i].onClick.RemoveAllListeners();
                        itemButtons[i].onClick.AddListener(() => SelectItem(idx));
                    }
                }
            }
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

            if (kb.iKey.wasPressedThisFrame)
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
            _items = InventoryManager.Instance != null ? InventoryManager.Instance.GetOwnedItems() : new List<ItemData>();

            if (itemButtons != null)
            {
                for (int i = 0; i < itemButtons.Length; i++)
                {
                    bool active = i < _items.Count;
                    if (itemButtons[i] != null) itemButtons[i].gameObject.SetActive(active);
                    if (active && itemButtonLabels != null && i < itemButtonLabels.Length && itemButtonLabels[i] != null)
                    {
                        itemButtonLabels[i].text = _items[i].displayName;
                    }
                }
            }

            if (_items.Count > 0)
            {
                SelectItem(0);
            }
            else
            {
                if (detailTitleText != null) detailTitleText.text = "Saddlebag Empty";
                if (detailBodyText != null) detailBodyText.text = "Key story items and physical clues you recover in Wildlock will appear here with lore notes.";
            }
        }

        private void SelectItem(int index)
        {
            if (index < 0 || index >= _items.Count) return;
            StoryUiSfx.PlaySelect();
            ItemData item = _items[index];
            if (detailTitleText != null) detailTitleText.text = item.displayName;
            if (detailBodyText != null) detailBodyText.text = item.loreDescription;
        }
    }
}
