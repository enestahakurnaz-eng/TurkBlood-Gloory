using UnityEngine;

namespace SwordDuel.Core
{
    /// <summary>
    /// Time.timeScale'in tek sahibi. Hit-stop, ağır çekim ve duraklatmayı
    /// birbirini ezmeden birleştirir. Tüm sayaçlar gerçek (unscaled) zamanla işler.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class TimeController : MonoBehaviour
    {
        public static TimeController Instance { get; private set; }

        private float _baseFixedDelta;
        private float _hitStopTimer;
        private float _hitStopScale;
        private float _slowScale = 1f;
        private float _slowTimer;
        private bool _paused;

        public bool IsHitStopActive { get { return _hitStopTimer > 0f; } }
        public bool IsSlowMotionActive { get { return _slowScale < 1f; } }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _baseFixedDelta = Time.fixedDeltaTime;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = _baseFixedDelta;
        }

        /// <summary>Mikro duraksama. Süre gerçek saniyedir.</summary>
        public void HitStop(float duration, float scale = 0f)
        {
            if (duration <= 0f) return;
            _hitStopTimer = Mathf.Max(_hitStopTimer, duration);
            _hitStopScale = Mathf.Clamp01(scale);
            Apply();
        }

        /// <summary>Ağır çekim. realDuration dolunca kendiliğinden biter.</summary>
        public void SetSlowMotion(float scale, float realDuration)
        {
            _slowScale = Mathf.Clamp(scale, 0.01f, 1f);
            _slowTimer = Mathf.Max(0.01f, realDuration);
            Apply();
        }

        public void ClearSlowMotion()
        {
            _slowScale = 1f;
            _slowTimer = 0f;
            Apply();
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            Apply();
        }

        public void ResetAll()
        {
            _hitStopTimer = 0f;
            _slowScale = 1f;
            _slowTimer = 0f;
            _paused = false;
            Apply();
        }

        private void Update()
        {
            if (_paused) return;

            // Sekme arka plana gidince oluşan dev delta'lar sayaçları bir karede bitirmesin.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (_hitStopTimer > 0f) _hitStopTimer -= dt;

            if (_slowTimer > 0f)
            {
                _slowTimer -= dt;
                if (_slowTimer <= 0f) _slowScale = 1f;
            }

            Apply();
        }

        private void Apply()
        {
            float target;
            if (_paused) target = 0f;
            else if (_hitStopTimer > 0f) target = Mathf.Min(_hitStopScale, _slowScale);
            else target = _slowScale;

            Time.timeScale = target;
            Time.fixedDeltaTime = _baseFixedDelta * Mathf.Max(target, 0.01f);
        }
    }
}
