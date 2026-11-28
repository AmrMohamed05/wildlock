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
        private static HUDView _instance;

        [Header("Status Indicators")]
        public Image healthFillImage;
        public TMP_Text healthText;
        public TMP_Text rubyCountText;
        public TMP_Text countdownText;
        public TMP_Text weaponAndLanternText;
        public TMP_Text controlsHintText;

        [Header("Compass & Reticle Polish")]
        public GameObject compassRoot;
        public TMP_Text compassText;
        public TMP_Text crosshairText;
        public TMP_Text hitmarkerText;

        private float _hitmarkerTimer;
        private bool _hitmarkerWasElim;
        private float _waypointScanTimer;
        private Transform _cachedWaypoint;
        private string _cachedWaypointLabel = string.Empty;

        private void Awake()
        {
            _instance = this;
            if (hitmarkerText != null) hitmarkerText.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// Flashes the center hit-confirm reticle when player shots connect with an outlaw or destructible crate.
        /// </summary>
        public static void NotifyHit(bool isElimination = false)
        {
            if (_instance == null) return;
            _instance._hitmarkerTimer = isElimination ? 0.28f : 0.16f;
            _instance._hitmarkerWasElim = isElimination;
        }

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

            UpdateCompassAndReticle(pc);
        }

        private void UpdateCompassAndReticle(WildlockPlayerController pc)
        {
            bool blocked = StoryInputGate.IsBlocked;

            if (crosshairText != null)
            {
                if (blocked || pc == null)
                {
                    if (crosshairText.gameObject.activeSelf) crosshairText.gameObject.SetActive(false);
                }
                else
                {
                    if (!crosshairText.gameObject.activeSelf) crosshairText.gameObject.SetActive(true);
                    bool hasTarget = pc.HoveredInteractable is WildlockNpcAgent || pc.HoveredInteractable is WildlockDestructibleProp;
                    crosshairText.color = hasTarget
                        ? new Color(1f, 0.78f, 0.25f, 0.95f)
                        : new Color(1f, 0.96f, 0.88f, 0.72f);
                }
            }

            if (hitmarkerText != null)
            {
                if (_hitmarkerTimer > 0f && !blocked)
                {
                    _hitmarkerTimer -= Time.deltaTime;
                    if (!hitmarkerText.gameObject.activeSelf) hitmarkerText.gameObject.SetActive(true);
                    hitmarkerText.color = _hitmarkerWasElim
                        ? new Color(1f, 0.30f, 0.25f, 1f)
                        : new Color(1f, 0.86f, 0.35f, 0.95f);
                    float s = 1f + (_hitmarkerTimer * 2.2f);
                    hitmarkerText.rectTransform.localScale = new Vector3(s, s, 1f);
                }
                else if (hitmarkerText.gameObject.activeSelf)
                {
                    hitmarkerText.gameObject.SetActive(false);
                }
            }

            if (compassText == null) return;
            GameObject cRoot = compassRoot != null ? compassRoot : compassText.gameObject;
            Camera cam = Camera.main;
            if (blocked || pc == null || cam == null)
            {
                if (cRoot.activeSelf) cRoot.SetActive(false);
                return;
            }

            _waypointScanTimer -= Time.deltaTime;
            if (_waypointScanTimer <= 0f)
            {
                _waypointScanTimer = 0.25f;
                ResolveActiveWaypoint(pc.transform.position, out _cachedWaypoint, out _cachedWaypointLabel);
            }

            if (!cRoot.activeSelf) cRoot.SetActive(true);
            string cardinal = FormatCardinal(cam.transform.eulerAngles.y);

            if (_cachedWaypoint != null)
            {
                Vector3 toTarget = _cachedWaypoint.position - pc.transform.position;
                float dist = new Vector2(toTarget.x, toTarget.z).magnitude;
                Vector3 flatFwd = new Vector3(cam.transform.forward.x, 0f, cam.transform.forward.z).normalized;
                Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z).normalized;
                float signedAngle = flatFwd.sqrMagnitude > 0.001f && flatDir.sqrMagnitude > 0.001f
                    ? Vector3.SignedAngle(flatFwd, flatDir, Vector3.up)
                    : 0f;

                string arrow = Mathf.Abs(signedAngle) <= 18f ? "AHEAD"
                             : signedAngle < -65f ? "<<<"
                             : signedAngle < -18f ? "<"
                             : signedAngle > 65f ? ">>>"
                             : ">";

                compassText.text = $"[ {cardinal} ]   {arrow}  {_cachedWaypointLabel} ({Mathf.Max(1, Mathf.RoundToInt(dist))}m)";
            }
            else
            {
                compassText.text = $"[ {cardinal} ]";
            }
        }

        private static string FormatCardinal(float yaw)
        {
            string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            int idx = Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 45f) % 8;
            return dirs[idx];
        }

        private static void ResolveActiveWaypoint(Vector3 playerPos, out Transform target, out string label)
        {
            target = null;
            label = string.Empty;

            StoryStateManager state = StoryStateManager.Instance;
            LevelStoryDirector dir = FindAnyObjectByType<LevelStoryDirector>();
            if (state == null || dir == null) return;

            // Level 1: Silver Horseshoe
            if (dir.enableLevel1GemBridge)
            {
                bool insideSaloon = playerPos.x > 80f;
                if (!state.HasFlag("metSilas"))
                {
                    if (insideSaloon) { target = FindTransform("Trigger_MeetSilas"); label = "Silas Hollis"; }
                    else { target = FindTransform("Saloon_EnterDoorTrigger"); label = "Silver Horseshoe Saloon"; }
                }
                else if (insideSaloon)
                {
                    target = FindTransform("Saloon_ExitDoorTrigger");
                    label = "Main Street Exit";
                }
                else if (!state.HasFlag("gemsRecovered"))
                {
                    target = FindNearestGemOrCrate(playerPos);
                    label = "Stolen Ruby";
                }
                else if (!state.HasFlag("brassConfronted"))
                {
                    target = FindTransform("NPC_BrassHarlan_L1");
                    label = "Brass Harlan";
                }
                else
                {
                    target = FindTransform("Trigger_MineRoadGate");
                    label = "Hollow Mine Gate";
                }
                return;
            }

            // Level 2: The Hollow Mine
            if (dir.forceDarkCaveMode)
            {
                if (!state.HasFlag("hasDynamite")) { target = FindTransform("Trigger_DynamitePickup"); label = "Blasting Bundle"; }
                else if (!state.HasFlag("rubbleCleared")) { target = FindTransform("Trigger_BlastRubble"); label = "Cave-In Rubble"; }
                else if (state.HasFlag("spareBrass") && !state.HasFlag("brassShortcutOpened")) { target = FindTransform("NPC_BrassHarlan_L2"); label = "Brass Harlan"; }
                else if (state.HasFlag("turnedInBrass") && !state.HasFlag("hasDetonator")) { target = FindTransform("Trigger_Detonator"); label = "Detonator"; }
                else { target = FindTransform("Trigger_ShaftLift"); label = "Mine Shaft Lift"; }
                return;
            }

            // Level 3: Ruby Ridge
            if (dir.enableLevel3ShowdownBridge)
            {
                if (!state.HasFlag("metLu"))
                {
                    target = FindTransform("Trigger_MeetLu_Spared") ?? FindTransform("Trigger_MeetLu_TurnedIn");
                    label = "Ruby Ridge";
                }
                else if (!state.HasFlag("gemsHeld"))
                {
                    target = FindNearestGemOrCrate(playerPos);
                    if (target == null && WildlockGameManager.Instance != null) target = WildlockGameManager.Instance.centralMineCartTransform;
                    label = "Showdown Rubies";
                }
                else
                {
                    target = FindTransform("Trigger_SealMotherVein");
                    label = "Mother Vein Charges";
                }
            }
        }

        private static Transform FindTransform(string goName)
        {
            GameObject go = GameObject.Find(goName);
            return (go != null && go.activeInHierarchy) ? go.transform : null;
        }

        private static Transform FindNearestGemOrCrate(Vector3 fromPos)
        {
            WildlockGemPickup[] gems = FindObjectsByType<WildlockGemPickup>(FindObjectsSortMode.None);
            Transform best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < gems.Length; i++)
            {
                if (gems[i] == null || !gems[i].gameObject.activeInHierarchy) continue;
                float d = Vector3.SqrMagnitude(gems[i].transform.position - fromPos);
                if (d < bestDist) { bestDist = d; best = gems[i].transform; }
            }
            if (best != null) return best;

            WildlockDestructibleProp[] crates = FindObjectsByType<WildlockDestructibleProp>(FindObjectsSortMode.None);
            for (int i = 0; i < crates.Length; i++)
            {
                if (crates[i] == null || !crates[i].gameObject.activeInHierarchy) continue;
                float d = Vector3.SqrMagnitude(crates[i].transform.position - fromPos);
                if (d < bestDist) { bestDist = d; best = crates[i].transform; }
            }
            return best;
        }
    }
}
