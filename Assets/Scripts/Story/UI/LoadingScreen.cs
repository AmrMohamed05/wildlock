using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wildlock.Story
{
    /// <summary>
    /// Full-screen async loading overlay displaying chapter titles, story recaps,
    /// next objectives, and loading progress bar between scenes.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        public GameObject panelRoot;
        public TMP_Text chapterTitleText;
        public TMP_Text recapText;
        public TMP_Text nextObjectiveText;
        public Image progressFillImage;
        public TMP_Text continuePromptText;

        public void Show(string chapterTitle, string recap, string nextObjective)
        {
            if (panelRoot != null) panelRoot.SetActive(true);
            if (chapterTitleText != null) chapterTitleText.text = chapterTitle;
            if (recapText != null) recapText.text = recap;
            if (nextObjectiveText != null)
            {
                nextObjectiveText.text = string.IsNullOrEmpty(nextObjective) ? "" : $"NEXT OBJECTIVE: {nextObjective}";
            }
        }

        public void SetProgress(float normalized)
        {
            if (progressFillImage != null)
            {
                progressFillImage.fillAmount = Mathf.Clamp01(normalized);
            }
        }

        public void SetReadyToContinue(bool ready)
        {
            if (continuePromptText != null)
            {
                continuePromptText.text = ready ? "Press [SPACE] or Click to Continue" : "Loading Wildlock...";
            }
        }

        public void Hide()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
        }
    }
}
