using TMPro;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Top-center story toast banner used for item pickups, journal unlocks, and story milestones.
    /// </summary>
    public class BannerView : MonoBehaviour
    {
        public static BannerView Instance { get; private set; }

        public GameObject panelRoot;
        public TMP_Text messageText;

        private float _timer;

        private void Awake()
        {
            Instance = this;
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public static void ShowToast(string message, float duration = 3.8f)
        {
            if (Instance == null || Instance.panelRoot == null) return;
            Instance.panelRoot.SetActive(true);
            if (Instance.messageText != null) Instance.messageText.text = message;
            Instance._timer = duration;
        }

        private void Update()
        {
            if (_timer > 0f && panelRoot != null && panelRoot.activeSelf)
            {
                _timer -= Time.unscaledDeltaTime;
                if (_timer <= 0f)
                {
                    panelRoot.SetActive(false);
                }
            }
        }
    }
}
