using System.Collections.Generic;
using UnityEngine;

namespace Wildlock.Story
{
    /// <summary>
    /// Chapter-aware atmospheric polish controller:
    /// 1) Smooth Perlin-noise flame flicker on warm frontier lanterns, campfires, and chandeliers.
    /// 2) Lightweight camera-following ambient particles (desert dust motes in Chapter I,
    ///    bioluminescent cave spores in Chapter II, and rising sunset embers in Chapter III).
    /// </summary>
    public class FrontierAtmosphere : MonoBehaviour
    {
        public enum AtmosphereProfile
        {
            DesertDust = 0,
            HollowMineSpores = 1,
            CrimsonSunsetEmbers = 2
        }

        private struct FlickerEntry
        {
            public Light light;
            public float baseIntensity;
            public float phaseSeed;
            public float speed;
            public float amplitude;
        }

        public AtmosphereProfile profile = AtmosphereProfile.DesertDust;

        private readonly List<FlickerEntry> _flickerLights = new List<FlickerEntry>();
        private Transform _particleAnchor;

        private void Start()
        {
            CollectFlickerLights();
            BuildAmbientParticleField();
        }

        private void CollectFlickerLights()
        {
            _flickerLights.Clear();
            Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allLights.Length; i++)
            {
                Light l = allLights[i];
                if (l == null || l.type != LightType.Point || l.intensity <= 0.2f) continue;

                string n = l.gameObject.name.ToLowerInvariant();
                bool isFlame = n.Contains("lantern") || n.Contains("fire") || n.Contains("torch") ||
                               n.Contains("chandelier") || n.Contains("warm") || n.Contains("lamp") ||
                               n.Contains("glow") || n.Contains("beacon");
                if (!isFlame) continue;

                bool isCampfire = n.Contains("fire") || n.Contains("torch");
                _flickerLights.Add(new FlickerEntry
                {
                    light = l,
                    baseIntensity = l.intensity,
                    phaseSeed = (i * 17.31f) % 100f,
                    speed = isCampfire ? 7.2f : 3.6f,
                    amplitude = isCampfire ? 0.20f : 0.10f
                });
            }
        }

        private void BuildAmbientParticleField()
        {
            GameObject go = new GameObject("ChapterAmbientParticles");
            go.transform.SetParent(transform, false);
            _particleAnchor = go.transform;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 55;

            var emission = ps.emission;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 7f, 22f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();

            if (profile == AtmosphereProfile.DesertDust)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                emission.rateOverTime = 8f;
                vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.12f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.95f, 0.82f, 0.58f), 0f), new GradientColorKey(new Color(0.88f, 0.72f, 0.48f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.28f, 0.3f), new GradientAlphaKey(0.28f, 0.7f), new GradientAlphaKey(0f, 1f) });
            }
            else if (profile == AtmosphereProfile.HollowMineSpores)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.20f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
                emission.rateOverTime = 9f;
                shape.scale = new Vector3(14f, 5f, 14f);
                vel.x = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.06f, 0.14f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.62f, 0.86f, 1.0f), 0f), new GradientColorKey(new Color(1.0f, 0.76f, 0.44f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.35f), new GradientAlphaKey(0.30f, 0.75f), new GradientAlphaKey(0f, 1f) });
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.55f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
                emission.rateOverTime = 11f;
                vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
                vel.y = new ParticleSystem.MinMaxCurve(0.28f, 0.75f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(1.0f, 0.58f, 0.20f), 0f), new GradientColorKey(new Color(1.0f, 0.22f, 0.18f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.25f), new GradientAlphaKey(0.35f, 0.75f), new GradientAlphaKey(0f, 1f) });
            }

            colOverLife.color = grad;

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = WildlockAudioSynth.GetUrpParticleMaterial();
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
        }

        private void LateUpdate()
        {
            float t = Time.time;
            for (int i = 0; i < _flickerLights.Count; i++)
            {
                FlickerEntry e = _flickerLights[i];
                if (e.light == null || !e.light.enabled) continue;
                float n = Mathf.PerlinNoise(e.phaseSeed, t * e.speed) * 2f - 1f;
                e.light.intensity = e.baseIntensity * (1f + n * e.amplitude);
            }

            if (_particleAnchor != null)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    _particleAnchor.position = cam.transform.position + cam.transform.forward * 5f;
                }
            }
        }
    }
}
