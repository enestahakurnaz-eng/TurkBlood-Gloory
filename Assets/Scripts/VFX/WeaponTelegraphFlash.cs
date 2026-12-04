using UnityEngine;

namespace SwordDuel.VFX
{
    /// <summary>
    /// Saldırı öncesi silah parlaması (telegraph). Silahın emisyon rengini
    /// MaterialPropertyBlock ile titreştirir; isteğe bağlı bir nokta ışığı da yakar.
    /// Malzemede Emission açık olmalıdır (URP/Lit).
    /// </summary>
    public class WeaponTelegraphFlash : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Renderer[] weaponRenderers;
        [SerializeField] private Light glintLight;

        [ColorUsage(false, true)]
        [SerializeField] private Color normalColor = new Color(1f, 0.85f, 0.4f);
        [ColorUsage(false, true)]
        [SerializeField] private Color heavyColor = new Color(1f, 0.15f, 0.1f);
        [SerializeField] private float peakIntensity = 6f;
        [SerializeField] private float pulseSpeed = 28f;
        [SerializeField] private float glintLightIntensity = 4f;

        private MaterialPropertyBlock _block;
        private bool _active;
        private float _elapsed;
        private float _duration;
        private Color _color;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            Apply(Color.black, 0f);
        }

        public void Flash(float duration, bool heavy)
        {
            _active = true;
            _elapsed = 0f;
            _duration = Mathf.Max(0.05f, duration);
            _color = heavy ? heavyColor : normalColor;
        }

        public void Stop()
        {
            if (!_active) return;
            _active = false;
            Apply(Color.black, 0f);
        }

        private void Update()
        {
            if (!_active) return;

            _elapsed += Time.deltaTime;
            if (_elapsed >= _duration)
            {
                Stop();
                return;
            }

            // Darbeye yaklaştıkça güçlenen zarf + hızlı titreşim.
            float t = _elapsed / _duration;
            float envelope = Mathf.Lerp(0.35f, 1f, t);
            float pulse = 0.65f + 0.35f * Mathf.Sin(_elapsed * pulseSpeed);
            float intensity = envelope * pulse;

            Apply(_color * (peakIntensity * intensity), intensity);
        }

        private void Apply(Color emission, float lightFactor)
        {
            if (weaponRenderers != null)
            {
                for (int i = 0; i < weaponRenderers.Length; i++)
                {
                    Renderer r = weaponRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_block);
                    _block.SetColor(EmissionColorId, emission);
                    r.SetPropertyBlock(_block);
                }
            }

            if (glintLight != null)
            {
                glintLight.enabled = lightFactor > 0.01f;
                glintLight.color = _color;
                glintLight.intensity = glintLightIntensity * lightFactor;
            }
        }
    }
}
