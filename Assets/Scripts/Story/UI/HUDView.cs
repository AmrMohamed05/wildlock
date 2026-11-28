using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wildlock.Story
{
    /// <summary>
    /// Gameplay status HUD displaying health bar, ruby gem count, Showdown countdown,
    /// six-shooter ammo, lantern status, and quick UI shortcuts.
    /// </summary>
    public class HUDView : MonoBehaviour
    {
        [Header("Status Indicators")]
        public Image healthFillImage;
        public TMP_Text healthText;
        public TMP_Text rubyCountText;
        public TMP_Text countdownText;
        public TMP_Text weaponAndLanternText;
        public TMP_Text controlsHintText;

        private void Update()
        {
            WildlockGameManager gm = WildlockGameManager.Instance;
            if (gm != null)
            {
                float ratio = gm.playerMaxHealth > 0 ? Mathf.Clamp01((float)gm.playerHealth / gm.playerMaxHealth) : 1f;
                if (healthFillImage != null) healthFillImage.fillAmount = ratio;
                if (healthText != null) healthText.text = $"HP  {gm.playerHealth} / {gm.playerMaxHealth}";

                if (rubyCountText != null)
                {
                    string targetStr = gm.targetGemsForCountdown <= 20 ? $" / {gm.targetGemsForCountdown}" : "";
                    rubyCountText.text = $"RUBIES  {gm.playerGems}{targetStr}";
                }

                if (countdownText != null)
                {
                    if (gm.matchWon)
                    {
                        countdownText.gameObject.SetActive(true);
                        countdownText.text = "SHOWDOWN WON!";
                        countdownText.color = new Color(0.45f, 1f, 0.55f);
                    }
                    else if (gm.isCountdownActive)
                    {
                        countdownText.gameObject.SetActive(true);
                        countdownText.text = $"HOLD GEMS: {gm.remainingCountdownSeconds:F1}s";
                        countdownText.color = new Color(1f, 0.35f, 0.32f);
                    }
                    else
                    {
                        countdownText.gameObject.SetActive(false);
                    }
                }
            }

            WildlockPlayerController pc = WildlockPlayerController.Instance;
            WildlockLightingManager lm = WildlockLightingManager.Instance;
            if (weaponAndLanternText != null)
            {
                string ammo = pc != null ? (pc.isReloading ? "RELOADING" : $"{pc.currentAmmo}/{pc.maxAmmo}") : "6/6";
                string lantern = (lm != null && lm.isLanternOn) ? "ON" : "OFF";
                weaponAndLanternText.text = $"Revolver: {ammo}   |   [F] Lantern: {lantern}";
            }
        }
    }
}
