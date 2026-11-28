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

        private bool _wasPromptOwner;
        private float _cooldownUntil;

        private void LateUpdate()
        {
            if (StoryInputGate.IsBlocked || Time.time < _cooldownUntil)
            {
                ClearPromptIfOwned();
                return;
            }

            WildlockPlayerController pc = WildlockPlayerController.Instance;
            if (pc == null || destination == null) return;

            float dist;
            if (useBoundsZone)
            {
                Bounds b = new Bounds(zoneCenter, zoneSize);
                Vector3 flatPlayer = new Vector3(pc.transform.position.x, zoneCenter.y, pc.transform.position.z);
                Vector3 closest = b.ClosestPoint(flatPlayer);
                dist = Vector3.Distance(flatPlayer, closest);
            }
            else
            {
                dist = Vector3.Distance(pc.transform.position, transform.position);
            }

            if (dist <= interactRadius && !NarrativeTrigger.HasActivePrompt)
            {
                InteractionPromptView.ShowPrompt($"[E] {promptLabel}");
                _wasPromptOwner = true;

#if ENABLE_INPUT_SYSTEM
                UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    TeleportPlayer(pc);
                }
#endif
            }
            else
            {
                ClearPromptIfOwned();
            }
        }

        private void OnDisable() => ClearPromptIfOwned();
        private void OnDestroy() => ClearPromptIfOwned();

        private void ClearPromptIfOwned()
        {
            if (_wasPromptOwner)
            {
                _wasPromptOwner = false;
                InteractionPromptView.HidePrompt();
            }
        }

        private void TeleportPlayer(WildlockPlayerController pc)
        {
            _cooldownUntil = Time.time + 0.65f;
            ClearPromptIfOwned();

            if (doorSfxClip != null)
            {
                AudioSource.PlayClipAtPoint(doorSfxClip, transform.position, 0.85f);
            }
            else
            {
                WildlockAudioSynth.PlaySoundAt(transform.position, WildlockAudioSynth.SoundType.DoorSwing, 0.8f);
            }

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
        }
    }
}
