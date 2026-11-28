using UnityEngine;

namespace Wildlock
{
    /// <summary>
    /// Attaches a 3D Colt Peacemaker Six-Shooter revolver to the active humanoid character's right hand
    /// (loading Resources/Weapons/PlayerRevolver if present, or constructing a multi-part 3D Peacemaker),
    /// routes bullet tracers/muzzle flashes to its barrel tip, and drives LateUpdate procedural upper-body
    /// aiming, head tracking, arm elevation, shot recoil, cylinder spin, and 1st-person viewmodel alignment.
    /// </summary>
    public class WildlockGunslingerRig : MonoBehaviour
    {
        private WildlockPlayerController _player;
        private Animator _animator;

        private Transform _spine;
        private Transform _chest;
        private Transform _upperChest;
        private Transform _head;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;

        private Transform _gunRoot;
        private Transform _cylinderTransform;
        private Transform _muzzleTip;

        private float _aimWeight;
        private float _aimHoldTimer;
        private float _recoilPitch;
        private float _reloadTimer;
        private float _cylinderSpinAngle;

        /// <summary>
        /// Binds this rig to the owning WildlockPlayerController and ensures its 3D revolver exists.
        /// </summary>
        public void Initialize(WildlockPlayerController player)
        {
            _player = player;
            _animator = GetComponent<Animator>();
            CacheBones();
            EnsureRevolverModel();
        }

        /// <summary>
        /// Triggers firing pose hold, upward muzzle recoil kick, and cylinder rotation.
        /// </summary>
        public void NotifyFire()
        {
            _aimHoldTimer = 1.5f;
            _recoilPitch = 24f;
            _cylinderSpinAngle = Mathf.Repeat(_cylinderSpinAngle + 60f, 360f);
        }

        /// <summary>
        /// Triggers the reload tilt pose and rapid cylinder spin for the specified duration.
        /// </summary>
        public void NotifyReload(float duration)
        {
            _reloadTimer = Mathf.Max(_reloadTimer, duration);
            _aimHoldTimer = Mathf.Max(_aimHoldTimer, duration);
        }

        private void OnDisable()
        {
            if (_gunRoot != null)
            {
                _gunRoot.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (_gunRoot != null)
            {
                _gunRoot.gameObject.SetActive(true);
            }
        }

        private void OnDestroy()
        {
            if (_gunRoot != null)
            {
                Destroy(_gunRoot.gameObject);
            }
        }

        private void CacheBones()
        {
            if (_animator == null || !_animator.isHuman) return;

            _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
            _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            _upperChest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        private void EnsureRevolverModel()
        {
            if (_gunRoot != null)
            {
                if (_player != null && _muzzleTip != null) _player.weaponMuzzlePoint = _muzzleTip;
                return;
            }

            // Use an imported external revolver asset first if Resources/Weapons/PlayerRevolver exists
            GameObject externalPrefab = Resources.Load<GameObject>("Weapons/PlayerRevolver");
            if (externalPrefab != null)
            {
                GameObject root = new GameObject("Held_PlayerRevolver");
                root.transform.SetParent(transform, false);
                GameObject model = Instantiate(externalPrefab, root.transform);
                model.name = "RevolverMesh";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);

                Transform existingMuzzle = model.transform.Find("MuzzleTip");
                if (existingMuzzle != null)
                {
                    _muzzleTip = existingMuzzle;
                }
                else
                {
                    GameObject muzzleGo = new GameObject("MuzzleTip");
                    muzzleGo.transform.SetParent(root.transform, false);
                    muzzleGo.transform.localPosition = new Vector3(0f, 0.056f, 0.315f);
                    _muzzleTip = muzzleGo.transform;
                }

                _gunRoot = root.transform;
                if (_player != null) _player.weaponMuzzlePoint = _muzzleTip;
                return;
            }

            // Procedural multi-part Colt Peacemaker Six-Shooter (zero colliders so Player physics stays clean)
            GameObject gunGo = new GameObject("Held_PeacemakerRevolver");
            gunGo.transform.SetParent(transform, false);
            _gunRoot = gunGo.transform;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material steelMat = MakeMetalMat(lit, new Color(0.18f, 0.20f, 0.24f), 0.85f, 0.65f);
            Material brassMat = MakeMetalMat(lit, new Color(0.78f, 0.62f, 0.28f), 0.90f, 0.72f);
            Material gripMat = MakeMetalMat(lit, new Color(0.32f, 0.16f, 0.08f), 0.12f, 0.35f);

            // Grip (angled backward/down in local +Z forward space)
            CreatePart(_gunRoot, "WalnutGrip", PrimitiveType.Cube,
                new Vector3(0f, -0.055f, -0.055f), new Vector3(-22f, 0f, 0f), new Vector3(0.032f, 0.125f, 0.052f), gripMat);

            // Brass grip cap
            CreatePart(_gunRoot, "GripPommel", PrimitiveType.Cube,
                new Vector3(0f, -0.112f, -0.078f), new Vector3(-22f, 0f, 0f), new Vector3(0.034f, 0.018f, 0.055f), brassMat);

            // Receiver frame
            CreatePart(_gunRoot, "ReceiverFrame", PrimitiveType.Cube,
                new Vector3(0f, 0.035f, 0.025f), Vector3.zero, new Vector3(0.034f, 0.058f, 0.145f), steelMat);

            // Brass trigger guard
            CreatePart(_gunRoot, "TriggerGuard", PrimitiveType.Cylinder,
                new Vector3(0f, -0.004f, 0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.042f, 0.008f, 0.042f), brassMat);

            // Hammer spur
            CreatePart(_gunRoot, "HammerSpur", PrimitiveType.Cube,
                new Vector3(0f, 0.072f, -0.042f), new Vector3(-35f, 0f, 0f), new Vector3(0.012f, 0.030f, 0.022f), steelMat);

            // Revolving 6-shot cylinder
            GameObject cyl = CreatePart(_gunRoot, "RevolvingCylinder", PrimitiveType.Cylinder,
                new Vector3(0f, 0.046f, 0.030f), new Vector3(90f, 0f, 0f), new Vector3(0.054f, 0.034f, 0.054f), steelMat);
            _cylinderTransform = cyl.transform;

            // Octagonal main barrel (+Z forward)
            CreatePart(_gunRoot, "OctagonalBarrel", PrimitiveType.Cylinder,
                new Vector3(0f, 0.056f, 0.185f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.115f, 0.024f), steelMat);

            // Under-barrel ejector rod housing
            CreatePart(_gunRoot, "EjectorRod", PrimitiveType.Cylinder,
                new Vector3(0f, 0.030f, 0.165f), new Vector3(90f, 0f, 0f), new Vector3(0.014f, 0.090f, 0.014f), brassMat);

            // Blade front sight
            CreatePart(_gunRoot, "FrontSight", PrimitiveType.Cube,
                new Vector3(0f, 0.074f, 0.282f), Vector3.zero, new Vector3(0.006f, 0.020f, 0.018f), brassMat);

            GameObject muzzle = new GameObject("MuzzleTip");
            muzzle.transform.SetParent(_gunRoot, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.056f, 0.315f);
            _muzzleTip = muzzle.transform;

            if (_player != null)
            {
                _player.weaponMuzzlePoint = _muzzleTip;
            }
        }

        private static Material MakeMetalMat(Shader s, Color col, float metallic, float smoothness)
        {
            Material m = new Material(s) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static GameObject CreatePart(Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
            return go;
        }

        private void LateUpdate()
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            if (_animator != null && _animator.applyRootMotion) _animator.applyRootMotion = false;

            if (_gunRoot == null) EnsureRevolverModel();
            if (_gunRoot == null) return;

            if (_aimHoldTimer > 0f) _aimHoldTimer -= Time.deltaTime;
            if (_recoilPitch > 0f) _recoilPitch = Mathf.MoveTowards(_recoilPitch, 0f, Time.deltaTime * 110f);
            if (_reloadTimer > 0f)
            {
                _reloadTimer = Mathf.Max(0f, _reloadTimer - Time.deltaTime);
                _cylinderSpinAngle = Mathf.Repeat(_cylinderSpinAngle + 720f * Time.deltaTime, 360f);
            }

            if (_cylinderTransform != null)
            {
                _cylinderTransform.localEulerAngles = new Vector3(90f, 0f, _cylinderSpinAngle);
            }

            bool blocked = Wildlock.Story.StoryInputGate.IsBlocked;
            bool isAds = WildlockCameraDirector.Instance != null && WildlockCameraDirector.Instance.isAimingDownSights;
            bool isFps = WildlockCameraDirector.Instance != null &&
                         WildlockCameraDirector.Instance.currentMode == WildlockCameraDirector.CameraMode.FirstPerson;

            float desiredAim = (!blocked && (isAds || isFps || _aimHoldTimer > 0f || _reloadTimer > 0f)) ? 1f : 0f;
            _aimWeight = Mathf.MoveTowards(_aimWeight, desiredAim, Time.deltaTime * 8f);

            Camera cam = Camera.main;
            Vector3 camForward = cam != null ? cam.transform.forward : transform.forward;
            Vector3 aimPoint = cam != null
                ? cam.transform.position + camForward * 40f
                : transform.position + Vector3.up * 1.45f + transform.forward * 40f;

            // Gentle upper-torso and head look tracking toward crosshair direction
            if (!blocked)
            {
                Transform torso = _upperChest != null ? _upperChest : (_chest != null ? _chest : _spine);
                Vector3 flatCam = new Vector3(camForward.x, 0f, camForward.z);
                if (torso != null && flatCam.sqrMagnitude > 0.001f && _aimWeight > 0.01f)
                {
                    Vector3 flatBody = new Vector3(transform.forward.x, 0f, transform.forward.z);
                    if (flatBody.sqrMagnitude > 0.001f)
                    {
                        Quaternion yawDelta = Quaternion.FromToRotation(flatBody.normalized, flatCam.normalized);
                        torso.rotation = Quaternion.Slerp(Quaternion.identity, yawDelta, 0.35f * _aimWeight) * torso.rotation;
                    }
                }

                if (_head != null)
                {
                    Quaternion headLook = Quaternion.FromToRotation(_head.forward, camForward);
                    _head.rotation = Quaternion.Slerp(Quaternion.identity, headLook, 0.45f * Mathf.Max(0.25f, _aimWeight)) * _head.rotation;
                }
            }

            // Right arm elevation in 3rd-person when aiming, shooting, or reloading
            if (!isFps && _aimWeight > 0.01f && _rightUpperArm != null && _rightLowerArm != null && _rightHand != null)
            {
                Vector3 handOrigin = _rightUpperArm.position;
                Vector3 desiredArmDir = (aimPoint - handOrigin).normalized;
                if (_reloadTimer > 0f)
                {
                    desiredArmDir = Quaternion.AngleAxis(34f, transform.right) * transform.forward;
                }

                Vector3 currentArmDir = (_rightHand.position - _rightUpperArm.position).normalized;
                if (currentArmDir.sqrMagnitude > 0.001f && desiredArmDir.sqrMagnitude > 0.001f)
                {
                    Quaternion armDelta = Quaternion.FromToRotation(currentArmDir, desiredArmDir);
                    _rightUpperArm.rotation = Quaternion.Slerp(Quaternion.identity, armDelta, _aimWeight) * _rightUpperArm.rotation;

                    Vector3 updatedForearm = (_rightHand.position - _rightLowerArm.position).normalized;
                    if (updatedForearm.sqrMagnitude > 0.001f)
                    {
                        Quaternion forearmDelta = Quaternion.FromToRotation(updatedForearm, desiredArmDir);
                        _rightLowerArm.rotation = Quaternion.Slerp(Quaternion.identity, forearmDelta, 0.55f * _aimWeight) * _rightLowerArm.rotation;
                    }
                }
            }

            // Place and orient revolver in First-Person viewmodel OR gripped in humanoid right hand
            if (isFps && cam != null)
            {
                float reloadDip = _reloadTimer > 0f ? Mathf.Sin((1f - _reloadTimer) * Mathf.PI) * 0.09f : 0f;
                Vector3 fpsPos = cam.transform.position
                                 + cam.transform.right * 0.24f
                                 - cam.transform.up * (0.20f + reloadDip)
                                 + cam.transform.forward * 0.44f;
                Quaternion fpsRot = cam.transform.rotation * Quaternion.Euler(-_recoilPitch + (_reloadTimer > 0f ? 28f : 0f), 0f, _reloadTimer > 0f ? -18f : 0f);
                _gunRoot.SetPositionAndRotation(fpsPos, fpsRot);
            }
            else if (_rightHand != null)
            {
                Vector3 gripPos = _rightHand.position + _rightHand.forward * 0.03f - _rightHand.up * 0.02f;
                Vector3 forearmDir = _rightLowerArm != null
                    ? (_rightHand.position - _rightLowerArm.position).normalized
                    : transform.forward;
                Vector3 targetDir = (aimPoint - gripPos).normalized;
                if (_reloadTimer > 0f)
                {
                    targetDir = (transform.forward - Vector3.up * 0.45f).normalized;
                }

                Vector3 finalDir = Vector3.Slerp(forearmDir, targetDir, _aimWeight);
                if (finalDir.sqrMagnitude < 0.001f) finalDir = transform.forward;

                Quaternion gunRot = Quaternion.LookRotation(finalDir, Vector3.up) * Quaternion.Euler(-_recoilPitch, 0f, 0f);
                _gunRoot.SetPositionAndRotation(gripPos, gunRot);
            }
            else
            {
                // Non-humanoid fallback attachment
                Vector3 fallbackPos = transform.position + transform.right * 0.28f + Vector3.up * 1.25f + transform.forward * 0.35f;
                Quaternion fallbackRot = Quaternion.LookRotation(aimPoint - fallbackPos, Vector3.up) * Quaternion.Euler(-_recoilPitch, 0f, 0f);
                _gunRoot.SetPositionAndRotation(fallbackPos, fallbackRot);
            }
        }
    }
}
