using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SwordDuel.VFX
{
    /// <summary>
    /// URP Post-Processing kontrolcüsü: Bloom (metal parlamaları), Vignette ve
    /// Color Adjustments. Global bir Volume'e eklenir; eksik override'ları kendisi ekler.
    /// Kamerada "Post Processing" işaretli olmalıdır.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public class PostProcessController : MonoBehaviour
    {
        public static PostProcessController Instance { get; private set; }

        [Header("Temel Görünüm")]
        [SerializeField] private float bloomIntensity = 1.2f;
        [SerializeField] private float bloomThreshold = 0.95f;
        [Range(0f, 1f)]
        [SerializeField] private float bloomScatter = 0.65f;
        [Range(0f, 1f)]
        [SerializeField] private float vignetteIntensity = 0.26f;
        [SerializeField] private Color vignetteColor = Color.black;
        [SerializeField] private float saturation = 8f;
        [SerializeField] private float contrast = 12f;
        [SerializeField] private Color colorFilter = Color.white;

        [Header("Öfke / Mehter Modu (Faz 2)")]
        [SerializeField] private float rageBloomIntensity = 1.9f;
        [Range(0f, 1f)]
        [SerializeField] private float rageVignetteIntensity = 0.42f;
        [SerializeField] private Color rageVignetteColor = new Color(0.35f, 0.02f, 0.02f);
        [SerializeField] private float rageContrast = 24f;
        [SerializeField] private Color rageColorFilter = new Color(1f, 0.86f, 0.8f);

        [Header("Ağır Çekim (Özel Yetenek)")]
        [SerializeField] private float slowMoSaturation = -35f;
        [Range(0f, 1f)]
        [SerializeField] private float slowMoVignetteIntensity = 0.5f;

        [Header("Geçişler")]
        [SerializeField] private float blendSpeed = 4f;
        [SerializeField] private float pulseDecay = 6f;

        private Bloom _bloom;
        private Vignette _vignette;
        private ColorAdjustments _color;

        private bool _rageMode;
        private bool _slowMoLook;
        private float _bloomPulse;
        private float _vignettePulse;

        private float _curBloom;
        private float _curVignette;
        private Color _curVignetteColor;
        private float _curSaturation;
        private float _curContrast;
        private Color _curFilter;

        private void Awake()
        {
            Instance = this;

            Volume volume = GetComponent<Volume>();
            VolumeProfile profile = volume.profile; // paylaşılan asset'i değil, çalışma zamanı kopyasını düzenler

            if (!profile.TryGet(out _bloom)) _bloom = profile.Add<Bloom>(true);
            if (!profile.TryGet(out _vignette)) _vignette = profile.Add<Vignette>(true);
            if (!profile.TryGet(out _color)) _color = profile.Add<ColorAdjustments>(true);

            _bloom.active = true;
            _vignette.active = true;
            _color.active = true;

            _bloom.threshold.Override(bloomThreshold);
            _bloom.scatter.Override(bloomScatter);
            _vignette.smoothness.Override(0.45f);

            _curBloom = bloomIntensity;
            _curVignette = vignetteIntensity;
            _curVignetteColor = vignetteColor;
            _curSaturation = saturation;
            _curContrast = contrast;
            _curFilter = colorFilter;
            Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Darbe anında kısa süreli parlama. Değerler temel değerin üzerine eklenir.</summary>
        public void Pulse(float bloomAdd, float vignetteAdd)
        {
            _bloomPulse = Mathf.Max(_bloomPulse, bloomAdd);
            _vignettePulse = Mathf.Max(_vignettePulse, vignetteAdd);
        }

        public void SetRageMode(bool enabled) { _rageMode = enabled; }
        public void SetSlowMoLook(bool enabled) { _slowMoLook = enabled; }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = 1f - Mathf.Exp(-blendSpeed * dt);

            float targetBloom = _rageMode ? rageBloomIntensity : bloomIntensity;
            float targetVignette = _rageMode ? rageVignetteIntensity : vignetteIntensity;
            Color targetVignetteColor = _rageMode ? rageVignetteColor : vignetteColor;
            float targetContrast = _rageMode ? rageContrast : contrast;
            Color targetFilter = _rageMode ? rageColorFilter : colorFilter;
            float targetSaturation = saturation;

            if (_slowMoLook)
            {
                targetSaturation = slowMoSaturation;
                targetVignette = Mathf.Max(targetVignette, slowMoVignetteIntensity);
            }

            _curBloom = Mathf.Lerp(_curBloom, targetBloom, k);
            _curVignette = Mathf.Lerp(_curVignette, targetVignette, k);
            _curVignetteColor = Color.Lerp(_curVignetteColor, targetVignetteColor, k);
            _curSaturation = Mathf.Lerp(_curSaturation, targetSaturation, k);
            _curContrast = Mathf.Lerp(_curContrast, targetContrast, k);
            _curFilter = Color.Lerp(_curFilter, targetFilter, k);

            float decay = Mathf.Exp(-pulseDecay * dt);
            _bloomPulse *= decay;
            _vignettePulse *= decay;

            Apply();
        }

        private void Apply()
        {
            _bloom.intensity.Override(_curBloom + _bloomPulse);
            _vignette.intensity.Override(Mathf.Clamp01(_curVignette + _vignettePulse));
            _vignette.color.Override(_curVignetteColor);
            _color.saturation.Override(_curSaturation);
            _color.contrast.Override(_curContrast);
            _color.colorFilter.Override(_curFilter);
        }
    }
}
