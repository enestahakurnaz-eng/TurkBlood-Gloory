using UnityEngine;

namespace SwordDuel.VFX
{
    public enum TrailStyle
    {
        Normal,
        Critical,
        Heavy
    }

    /// <summary>
    /// Kılıç ucundaki TrailRenderer'ı yönetir. Kılıç ucuna (weaponTip) eklenir.
    /// Renkler HDR'dır; Bloom ile birlikte parlak bir savurma izi verir.
    /// </summary>
    [RequireComponent(typeof(TrailRenderer))]
    public class SwordTrailController : MonoBehaviour
    {
        [Header("Şekil")]
        [SerializeField] private float trailTime = 0.18f;
        [SerializeField] private float startWidth = 0.22f;
        [SerializeField] private float endWidth = 0f;
        [SerializeField] private float minVertexDistance = 0.02f;

        [Header("Renkler (HDR)")]
        [ColorUsage(true, true)]
        [SerializeField] private Color normalColor = new Color(1.6f, 1.6f, 1.8f, 1f);
        [ColorUsage(true, true)]
        [SerializeField] private Color criticalColor = new Color(3.2f, 2.2f, 0.5f, 1f);
        [ColorUsage(true, true)]
        [SerializeField] private Color heavyColor = new Color(3.5f, 0.5f, 0.3f, 1f);

        private TrailRenderer _trail;
        private Gradient _normal;
        private Gradient _critical;
        private Gradient _heavy;
        private float _stopAt;

        private void Awake()
        {
            _trail = GetComponent<TrailRenderer>();
            _trail.time = trailTime;
            _trail.startWidth = startWidth;
            _trail.endWidth = endWidth;
            _trail.minVertexDistance = minVertexDistance;
            _trail.numCapVertices = 4;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.emitting = false;

            _normal = BuildGradient(normalColor);
            _critical = BuildGradient(criticalColor);
            _heavy = BuildGradient(heavyColor);
        }

        /// <summary>İzi verilen süre (oyun saniyesi) boyunca açar.</summary>
        public void Play(float duration, TrailStyle style)
        {
            switch (style)
            {
                case TrailStyle.Critical: _trail.colorGradient = _critical; break;
                case TrailStyle.Heavy: _trail.colorGradient = _heavy; break;
                default: _trail.colorGradient = _normal; break;
            }

            if (!_trail.emitting) _trail.Clear();
            _trail.emitting = true;
            _stopAt = Time.time + Mathf.Max(0.05f, duration);
        }

        public void Stop()
        {
            _trail.emitting = false;
        }

        private void Update()
        {
            if (_trail.emitting && Time.time >= _stopAt) _trail.emitting = false;
        }

        private static Gradient BuildGradient(Color color)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }
    }
}
