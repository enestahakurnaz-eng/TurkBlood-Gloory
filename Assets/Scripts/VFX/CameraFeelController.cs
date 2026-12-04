using UnityEngine;

namespace SwordDuel.VFX
{
    /// <summary>
    /// Darbe yönüne göre kamera sarsıntısı ve dinamik FOV (punch + kalıcı zoom).
    /// Kameranın kendisine eklenir; kamera bir "rig" nesnesinin çocuğu olmalıdır,
    /// çünkü localPosition/localRotation bu script tarafından yazılır.
    /// Gerçek zamanla çalışır: hit-stop sırasında da sarsıntı devam eder.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFeelController : MonoBehaviour
    {
        public static CameraFeelController Instance { get; private set; }

        [Header("Sarsıntı")]
        [SerializeField] private float maxNoiseOffset = 0.18f;
        [SerializeField] private float maxRoll = 2.5f;
        [SerializeField] private float noiseFrequency = 24f;
        [Tooltip("Travmanın saniyede azalma miktarı.")]
        [SerializeField] private float traumaDecay = 2.2f;
        [Tooltip("Darbe yönünde ani itme mesafesi (güç 1 iken, metre).")]
        [SerializeField] private float kickDistance = 0.3f;
        [SerializeField] private float kickReturnTime = 0.12f;

        [Header("FOV")]
        [SerializeField] private float fovPunchReturnTime = 0.18f;
        [SerializeField] private float zoomSmoothTime = 0.25f;

        private Camera _camera;
        private Vector3 _baseLocalPosition;
        private Quaternion _baseLocalRotation;
        private float _baseFov;

        private float _trauma;
        private Vector3 _kick;
        private Vector3 _kickVelocity;
        private float _seed;

        private float _fovPunch;
        private float _fovPunchVelocity;
        private float _zoomTarget;
        private float _zoom;
        private float _zoomVelocity;

        private void Awake()
        {
            Instance = this;
            _camera = GetComponent<Camera>();
            _baseLocalPosition = transform.localPosition;
            _baseLocalRotation = transform.localRotation;
            _baseFov = _camera.fieldOfView;
            _seed = Random.value * 100f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <param name="screenDirection">Darbenin ekrandaki yönü (x sağ, y yukarı).</param>
        /// <param name="strength">0-1 arası güç.</param>
        public void Shake(Vector2 screenDirection, float strength)
        {
            if (strength <= 0f) return;

            _trauma = Mathf.Clamp01(_trauma + strength);

            if (screenDirection.sqrMagnitude > 0.0001f)
            {
                Vector2 dir = screenDirection.normalized;
                _kick += new Vector3(dir.x, dir.y, 0f) * (kickDistance * strength);
                _kick = Vector3.ClampMagnitude(_kick, kickDistance * 1.5f);
            }
        }

        /// <summary>Anlık FOV darbesi. Negatif değer yakınlaştırır.</summary>
        public void PunchFov(float deltaDegrees)
        {
            _fovPunch = Mathf.Clamp(_fovPunch + deltaDegrees, -20f, 20f);
        }

        /// <summary>Kalıcı FOV ofseti (ör. özel yetenekte yakın plan). 0 = normal.</summary>
        public void SetZoom(float fovOffset)
        {
            _zoomTarget = fovOffset;
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) return;

            _trauma = Mathf.Max(0f, _trauma - traumaDecay * dt);
            _kick = Vector3.SmoothDamp(_kick, Vector3.zero, ref _kickVelocity, kickReturnTime, Mathf.Infinity, dt);

            // Karesi alınmış travma: küçük darbeler hafif, büyükler sert hissedilir.
            float shake = _trauma * _trauma;
            float t = Time.unscaledTime * noiseFrequency;
            float nx = Mathf.PerlinNoise(_seed, t) * 2f - 1f;
            float ny = Mathf.PerlinNoise(_seed + 17.3f, t) * 2f - 1f;
            float nr = Mathf.PerlinNoise(_seed + 41.7f, t) * 2f - 1f;

            Vector3 noise = new Vector3(nx, ny, 0f) * (maxNoiseOffset * shake);
            transform.localPosition = _baseLocalPosition + _kick + noise;
            transform.localRotation = _baseLocalRotation * Quaternion.Euler(0f, 0f, nr * maxRoll * shake);

            _fovPunch = Mathf.SmoothDamp(_fovPunch, 0f, ref _fovPunchVelocity, fovPunchReturnTime, Mathf.Infinity, dt);
            _zoom = Mathf.SmoothDamp(_zoom, _zoomTarget, ref _zoomVelocity, zoomSmoothTime, Mathf.Infinity, dt);
            _camera.fieldOfView = Mathf.Clamp(_baseFov + _fovPunch + _zoom, 10f, 120f);
        }
    }
}
