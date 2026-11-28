using TMPro;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Displays the context-sensitive bottom-center interaction prompt (e.g., "[E] Speak with Silas").
    /// </summary>
    public class InteractionPromptView : MonoBehaviour
    {
        public static InteractionPromptView Instance { get; private set; }

        public GameObject panelRoot;
        public TMP_Text promptText;

        private void Awake()
        {
            Instance = this;
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public static void ShowPrompt(string text)
        {
            if (Instance == null || Instance.panelRoot == null) return;
            Instance.panelRoot.SetActive(true);
            if (Instance.promptText != null) Instance.promptText.text = text;
        }

        public static void HidePrompt()
        {
            if (Instance == null || Instance.panelRoot == null) return;
            Instance.panelRoot.SetActive(false);
        }
    }
}
