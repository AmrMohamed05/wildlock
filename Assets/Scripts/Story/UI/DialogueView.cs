using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wildlock.Story
{
    /// <summary>
    /// Display-only UI view for the bottom dialogue box, speaker portrait, typewriter text,
    /// Continue hint, and up to 3 branching choice buttons.
    /// </summary>
    public class DialogueView : MonoBehaviour
    {
        [Header("Panel & Speaker")]
        public GameObject panelRoot;
        public Image portraitImage;
        public TMP_Text speakerNameText;
        public TMP_Text bodyText;
        public GameObject continueHintObject;
        public Button nextButton;

        [Header("Choice Buttons")]
        public GameObject choicesContainer;
        public Button[] choiceButtons;
        public TMP_Text[] choiceButtonLabels;

        private Action<int> _onChoiceCallback;

        private void Awake()
        {
            if (nextButton != null)
            {
                nextButton.onClick.RemoveAllListeners();
                nextButton.onClick.AddListener(OnNextClicked);
            }

            if (choiceButtons != null)
            {
                for (int i = 0; i < choiceButtons.Length; i++)
                {
                    int captured = i;
                    if (choiceButtons[i] != null)
                    {
                        choiceButtons[i].onClick.RemoveAllListeners();
                        choiceButtons[i].onClick.AddListener(() => _onChoiceCallback?.Invoke(captured));
                    }
                }
            }

            DialogueManager.Instance?.RegisterView(this);
        }

        public void Show()
        {
            if (panelRoot != null) panelRoot.SetActive(true);
        }

        public void Hide()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            HideChoices();
        }

        public void SetSpeaker(string speakerName, Sprite portrait, Color nameColor)
        {
            if (speakerNameText != null)
            {
                speakerNameText.text = speakerName;
                speakerNameText.color = nameColor;
            }

            if (portraitImage != null)
            {
                portraitImage.sprite = portrait;
                portraitImage.enabled = portrait != null;
            }
        }

        public void SetBodyText(string text)
        {
            if (bodyText != null) bodyText.text = text;
        }

        public void SetContinueHintVisible(bool visible)
        {
            if (continueHintObject != null) continueHintObject.SetActive(visible);
        }

        public void ShowChoices(DialogueChoice[] choices, Action<int> onSelected)
        {
            _onChoiceCallback = onSelected;
            if (continueHintObject != null) continueHintObject.SetActive(false);
            if (choicesContainer != null) choicesContainer.SetActive(true);

            if (choiceButtons == null) return;
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool active = choices != null && i < choices.Length;
                if (choiceButtons[i] != null) choiceButtons[i].gameObject.SetActive(active);
                if (active && choiceButtonLabels != null && i < choiceButtonLabels.Length && choiceButtonLabels[i] != null)
                {
                    choiceButtonLabels[i].text = $"[{i + 1}] {choices[i].text}";
                }
            }
        }

        public void HideChoices()
        {
            if (choicesContainer != null) choicesContainer.SetActive(false);
        }

        private void OnNextClicked()
        {
            DialogueManager.Instance?.Advance();
        }
    }
}
