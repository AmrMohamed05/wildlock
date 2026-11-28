using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Gently orbits/drifts the Main Menu backdrop camera and flickers any campfire point light
    /// so the 3D frontier diorama feels alive behind the campaign UI.
    /// </summary>
    public class MenuDioramaCamera : MonoBehaviour
    {
        public Vector3 basePosition;
        public Vector3 baseEuler;
        public float posAmplitudeX = 0.75f;
        public float posAmplitudeY = 0.22f;
        public float rotAmplitudeYaw = 2.6f;
        public float cycleSpeed = 0.28f;

        [Header("Optional Campfire Flicker")]
        public Light campfireLight;
        public float baseFireIntensity = 6.5f;

        private float _t;

        private void Awake()
        {
            if (basePosition == Vector3.zero) basePosition = transform.position;
            if (baseEuler == Vector3.zero) baseEuler = transform.eulerAngles;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;

            float sx = Mathf.Sin(_t * cycleSpeed);
            float sy = Mathf.Cos(_t * cycleSpeed * 0.73f);
            transform.position = basePosition + new Vector3(sx * posAmplitudeX, sy * posAmplitudeY, 0f);
            transform.rotation = Quaternion.Euler(
                baseEuler.x + Mathf.Sin(_t * cycleSpeed * 0.6f) * 0.8f,
                baseEuler.y + sx * rotAmplitudeYaw,
                baseEuler.z);

            if (campfireLight != null)
            {
                float n = Mathf.Sin(_t * 7.3f) * 0.55f + Mathf.Cos(_t * 13.1f) * 0.35f;
                campfireLight.intensity = Mathf.Max(2.5f, baseFireIntensity + n);
            }
        }
    }
}
