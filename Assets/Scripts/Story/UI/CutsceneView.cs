using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wildlock.Story
{
    /// <summary>
    /// Display-only cutscene overlay showing letterbox bars, speaker subtitles,
    /// centered text crawls, and a Skip button.
    /// </summary>
    public class CutsceneView : MonoBehaviour
    {
        [Header("UI Elements")]
        public GameObject panelRoot;
        public GameObject topBar;
        public GameObject bottomBar;
        public TMP_Text subtitleText;
        public TMP_Text crawlText;
        public Button skipButton;

        private void Awake()
        {
            if (skipButton != null)
            {
                skipButton.onClick.RemoveAllListeners();
                skipButton.onClick.AddListener(() => CutsceneController.Instance?.RequestSkip());
            }
            CutsceneController.Instance?.RegisterView(this);
        }

        public void Show(bool letterbox, bool isTextCrawl)
        {
            if (panelRoot != null) panelRoot.SetActive(true);
            if (topBar != null) topBar.SetActive(letterbox || isTextCrawl);
            if (bottomBar != null) bottomBar.SetActive(letterbox || isTextCrawl);
            if (subtitleText != null) subtitleText.gameObject.SetActive(!isTextCrawl);
            if (crawlText != null) crawlText.gameObject.SetActive(isTextCrawl);
        }

        public void Hide()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void SetSubtitle(string speakerName, Color speakerColor, string text, bool isTextCrawl)
        {
            if (isTextCrawl)
            {
                if (crawlText != null)
                {
                    string prefix = string.IsNullOrEmpty(speakerName) ? "" : $"<color=#{ColorUtility.ToHtmlStringRGB(speakerColor)}>{speakerName}</color>\n\n";
                    crawlText.text = prefix + text;
                }
            }
            else if (subtitleText != null)
            {
                string hex = ColorUtility.ToHtmlStringRGB(speakerColor);
                string prefix = string.IsNullOrEmpty(speakerName) ? "" : $"<b><color=#{hex}>{speakerName}:</color></b> ";
                subtitleText.text = prefix + text;
            }
        }

        public void UpdateCrawlProgress(float t)
        {
            if (crawlText == null) return;
            // Subtle fade-in / vertical drift during crawl cards
            float alpha = Mathf.Clamp01(Mathf.Min(t * 4f, (1f - t) * 5f + 0.15f));
            Color c = crawlText.color;
            c.a = Mathf.Max(0.25f, alpha);
            crawlText.color = c;
        }
    }
}
