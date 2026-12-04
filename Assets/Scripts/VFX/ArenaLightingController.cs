using System;
using SwordDuel.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SwordDuel.VFX
{
    /// <summary>
    /// Arena ışık yönetimi: güneş (directional) ve meşaleler (point light).
    /// İki ruh hali arasında yumuşak geçiş yapar: gündüz düellosu ve
    /// boss Faz 2'de alacakaranlık / meşale ağırlıklı Mehter atmosferi.
    /// </summary>
    public class ArenaLightingController : MonoBehaviour
    {
        [Serializable]
        public class Mood
        {
            public Color sunColor = Color.white;
            public float sunIntensity = 1.2f;
            public Vector3 sunEuler = new Vector3(50f, -30f, 0f);
            public Color ambientColor = new Color(0.45f, 0.45f, 0.5f);
            public Color torchColor = new Color(1f, 0.6f, 0.25f);
            public float torchIntensity = 1.5f;
        }

        [Header("Işıklar")]
        [SerializeField] private Light sun;
        [SerializeField] private Light[] torches;

        [Header("Ruh Halleri")]
        [SerializeField] private Mood dayMood = new Mood
        {
            sunColor = new Color(1f, 0.95f, 0.84f),
            sunIntensity = 1.3f,
            sunEuler = new Vector3(48f, -35f, 0f),
            ambientColor = new Color(0.5f, 0.5f, 0.55f),
            torchColor = new Color(1f, 0.62f, 0.28f),
            torchIntensity = 1.2f
        };

        [SerializeField] private Mood mehterMood = new Mood
        {
            sunColor = new Color(1f, 0.45f, 0.25f),
            sunIntensity = 0.55f,
            sunEuler = new Vector3(12f, -60f, 0f),
            ambientColor = new Color(0.22f, 0.14f, 0.16f),
            torchColor = new Color(1f, 0.42f, 0.15f),
            torchIntensity = 3.4f
        };

        [SerializeField] private float transitionTime = 2.5f;
        [Tooltip("Ambient rengi bu script yönetsin (Environment Lighting = Color).")]
        [SerializeField] private bool controlAmbient = true;

        [Header("Meşale Titremesi")]
        [Range(0f, 1f)]
        [SerializeField] private float flickerAmount = 0.25f;
        [SerializeField] private float flickerSpeed = 7f;

        private float _blend;       // 0 = gündüz, 1 = mehter
        private float _targetBlend;

        private void Awake()
        {
            if (controlAmbient) RenderSettings.ambientMode = AmbientMode.Flat;
            ApplyMood();
        }

        private void OnEnable()
        {
            GameEvents.BossPhaseChanged += HandlePhaseChanged;
        }

        private void OnDisable()
        {
            GameEvents.BossPhaseChanged -= HandlePhaseChanged;
        }

        private void HandlePhaseChanged(int phase)
        {
            SetMehterMood(phase >= 2);
        }

        public void SetMehterMood(bool enabled)
        {
            _targetBlend = enabled ? 1f : 0f;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (!Mathf.Approximately(_blend, _targetBlend))
            {
                float step = transitionTime > 0f ? dt / transitionTime : 1f;
                _blend = Mathf.MoveTowards(_blend, _targetBlend, step);
            }

            ApplyMood();
        }

        private void ApplyMood()
        {
            float t = Mathf.SmoothStep(0f, 1f, _blend);

            if (sun != null)
            {
                sun.color = Color.Lerp(dayMood.sunColor, mehterMood.sunColor, t);
                sun.intensity = Mathf.Lerp(dayMood.sunIntensity, mehterMood.sunIntensity, t);
                sun.transform.rotation = Quaternion.Slerp(
                    Quaternion.Euler(dayMood.sunEuler),
                    Quaternion.Euler(mehterMood.sunEuler), t);
            }

            if (controlAmbient)
                RenderSettings.ambientLight = Color.Lerp(dayMood.ambientColor, mehterMood.ambientColor, t);

            if (torches == null) return;

            Color torchColor = Color.Lerp(dayMood.torchColor, mehterMood.torchColor, t);
            float torchIntensity = Mathf.Lerp(dayMood.torchIntensity, mehterMood.torchIntensity, t);
            float time = Time.unscaledTime * flickerSpeed;

            for (int i = 0; i < torches.Length; i++)
            {
                Light torch = torches[i];
                if (torch == null) continue;

                // Her meşale kendi gürültü satırını okur; hepsi aynı anda titremesin.
                float noise = Mathf.PerlinNoise(time, i * 13.37f) * 2f - 1f;
                torch.color = torchColor;
                torch.intensity = torchIntensity * (1f + noise * flickerAmount);
            }
        }
    }
}
