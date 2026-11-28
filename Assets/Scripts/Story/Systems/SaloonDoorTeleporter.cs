using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Seamless doorway teleporter connecting the exterior town street in Level 1
    /// with the furnished Silver Horseshoe Saloon interior room via the existing [E] prompt system.
    /// </summary>
    public class SaloonDoorTeleporter : MonoBehaviour
    {
        [Header("Prompt & Destination")]
        public string promptLabel = "Enter Silver Horseshoe Saloon";
        public Transform destination;
        public float interactRadius = 3.6f;
        public bool useBoundsZone;
        public Vector3 zoneCenter;
        public Vector3 zoneSize = new Vector3(12f, 8f, 12f);
        public AudioClip doorSfxClip;

        [Header("Updated Player Arena Bounds Upon Entry")]
        public bool overrideBounds;
        public float newMinX;
        public float newMaxX;
        public float newMinZ;
        public float newMaxZ;

        private static SaloonDoorTeleporter _activeDoor;
        private static int _lastSelectionFrame = -1;
        private static int _lastTeleportFrame = -1;
        private static float _globalCooldownUntil;
        private static bool _doorOwnsPrompt;

        private void LateUpdate()
        {
            if (Time.frameCount == _lastSelectionFrame) return;
            _lastSelectionFrame = Time.frameCount;

            SelectAndProcessActiveDoor();
        }

        private static void SelectAndProcessActiveDoor()
        {
            _activeDoor = null;

            if (StoryInputGate.IsBlocked ||
                ScreenFader.IsFading ||
                NarrativeTrigger.HasActivePrompt ||
                Time.frameCount == _lastTeleportFrame ||
                Time.unscaledTime < _globalCooldownUntil ||
                WildlockPlayerController.Instance == null)
            {
                ReleasePromptIfOwned();
                return;
            }

            WildlockPlayerController pc = WildlockPlayerController.Instance;
            Vector3 playerPos = pc.transform.position;
            SaloonDoorTeleporter[] all = FindObjectsByType<SaloonDoorTeleporter>(FindObjectsSortMode.None);
            float bestDist = float.MaxValue;

            for (int i = 0; i < all.Length; i++)
            {
                SaloonDoorTeleporter door = all[i];
                if (door == null || !door.isActiveAndEnabled || door.destination == null) continue;

                float dist = door.MeasureDistance(playerPos);
                if (dist <= door.interactRadius && dist < bestDist)
                {
                    bestDist = dist;
                    _activeDoor = door;
                }
            }

            if (_activeDoor != null)
            {
                _doorOwnsPrompt = true;
                InteractionPromptView.ShowPrompt($"[E] {_activeDoor.promptLabel}");

#if ENABLE_INPUT_SYSTEM
                UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    SaloonDoorTeleporter target = _activeDoor;
                    _activeDoor = null;
                    _lastTeleportFrame = Time.frameCount;
                    _globalCooldownUntil = Time.unscaledTime + 0.75f;
                    ReleasePromptIfOwned();
                    target.TeleportPlayer(pc);
                }
#endif
            }
            else
            {
                ReleasePromptIfOwned();
            }
        }

        private float MeasureDistance(Vector3 playerPos)
        {
            if (useBoundsZone)
            {
                Bounds b = new Bounds(zoneCenter, zoneSize);
                Vector3 flatPlayer = new Vector3(playerPos.x, zoneCenter.y, playerPos.z);
                Vector3 closest = b.ClosestPoint(flatPlayer);
                return Vector3.Distance(flatPlayer, closest);
            }
            return Vector3.Distance(playerPos, transform.position);
        }

        private void OnDisable()
        {
            if (_activeDoor == this)
            {
                _activeDoor = null;
                ReleasePromptIfOwned();
            }
        }

        private void OnDestroy()
        {
            if (_activeDoor == this)
            {
                _activeDoor = null;
                ReleasePromptIfOwned();
            }
        }

        private static void ReleasePromptIfOwned()
        {
            if (_doorOwnsPrompt)
            {
                _doorOwnsPrompt = false;
                InteractionPromptView.HidePrompt();
            }
        }

        private void TeleportPlayer(WildlockPlayerController pc)
        {
            if (doorSfxClip != null)
            {
                AudioSource.PlayClipAtPoint(doorSfxClip, transform.position, 0.85f);
            }
            else
            {
                WildlockAudioSynth.PlaySoundAt(transform.position, WildlockAudioSynth.SoundType.DoorSwing, 0.8f);
            }

            StartCoroutine(AnimateNearbySaloonDoors());

            ScreenFader.PlayQuickDip(0.12f, () =>
            {
                if (pc == null || destination == null) return;
                if (overrideBounds)
                {
                    pc.minBoundX = newMinX;
                    pc.maxBoundX = newMaxX;
                    pc.minBoundZ = newMinZ;
                    pc.maxBoundZ = newMaxZ;
                }

                CharacterController cc = pc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                pc.transform.SetPositionAndRotation(destination.position, destination.rotation);
                if (cc != null) cc.enabled = true;
                pc.SnapCameraFollowTarget();
            }, 0.20f);
        }

        private System.Collections.IEnumerator AnimateNearbySaloonDoors()
        {
            GameObject doorsGo = GameObject.Find("SaloonInteriorDoors");
            if (doorsGo == null) yield break;

            Quaternion baseRot = doorsGo.transform.localRotation;
            float elapsed = 0f;
            const float dur = 0.34f;
            while (elapsed < dur && doorsGo != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float swing = Mathf.Sin((elapsed / dur) * Mathf.PI * 2f) * 38f * (1f - elapsed / dur);
                doorsGo.transform.localRotation = baseRot * Quaternion.Euler(0f, swing, 0f);
                yield return null;
            }
            if (doorsGo != null) doorsGo.transform.localRotation = baseRot;
        }
    }
}
