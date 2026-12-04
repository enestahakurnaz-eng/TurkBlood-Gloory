using System.Collections.Generic;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.VFX
{
    /// <summary>
    /// Darbe partikülleri için havuz. Blok/parry kıvılcımları her zaman oynar;
    /// gövde isabetlerindeki stilize darbe efektleri (kan yok; PEGI 12) ayarlardan
    /// açılıp kapatılabilir ve tercih PlayerPrefs'te saklanır.
    /// Prefab atanmamış alanlar için efektler kodla üretilir: altın kıvılcımlar ve
    /// kritik vuruşta genişleyen darbe dalgası. Hiç prefab olmadan da çalışır.
    /// </summary>
    public class ImpactVFXManager : MonoBehaviour
    {
        private const string StylizedPrefKey = "vfx_stylized_impacts";

        [Header("Prefab'lar (isteğe bağlı; boş olanlar kodla üretilir)")]
        [SerializeField] private ParticleSystem parrySparks;
        [SerializeField] private ParticleSystem blockSparks;
        [SerializeField] private ParticleSystem shieldBreakBurst;
        [SerializeField] private ParticleSystem stylizedHit;
        [SerializeField] private ParticleSystem stylizedCriticalHit;

        [Header("Kodla Üretilen Efektler")]
        [Tooltip("Kritik vuruşta (prefab olsa da) genişleyen darbe dalgası oynat.")]
        [SerializeField] private bool criticalShockwave = true;
        [SerializeField] private Color sparkColor = new Color(1f, 0.82f, 0.3f);
        [SerializeField] private Color sparkHotColor = new Color(1f, 0.97f, 0.8f);
        [SerializeField] private Color shockwaveColor = new Color(1f, 0.9f, 0.55f);
        [SerializeField] private float shockwaveSize = 3.2f;

        [SerializeField] private Camera viewCamera;

        private struct ActiveEffect
        {
            public ParticleSystem instance;
            public ParticleSystem prefab;
            public float releaseAt;
        }

        private readonly Dictionary<ParticleSystem, Queue<ParticleSystem>> _pools =
            new Dictionary<ParticleSystem, Queue<ParticleSystem>>();
        private readonly List<ActiveEffect> _active = new List<ActiveEffect>();

        // Kodla üretilen şablonlar (ilk ihtiyaçta oluşturulur)
        private ParticleSystem _proceduralSparks;
        private ParticleSystem _proceduralBigSparks;
        private ParticleSystem _proceduralShockwave;
        private Material _sparkMaterial;
        private Material _ringMaterial;
        private Texture2D _dotTexture;
        private Texture2D _ringTexture;

        private bool _stylizedEnabled;

        /// <summary>İsteğe bağlı stilize darbe efektleri. Ayarlar menüsündeki Toggle'a bağlanır.</summary>
        public bool StylizedImpactsEnabled
        {
            get { return _stylizedEnabled; }
            set
            {
                _stylizedEnabled = value;
                PlayerPrefs.SetInt(StylizedPrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private void Awake()
        {
            _stylizedEnabled = PlayerPrefs.GetInt(StylizedPrefKey, 1) == 1;
            if (viewCamera == null) viewCamera = Camera.main;
        }

        private void OnEnable()
        {
            GameEvents.HitResolved += HandleHit;
        }

        private void OnDisable()
        {
            GameEvents.HitResolved -= HandleHit;
        }

        private void OnDestroy()
        {
            if (_sparkMaterial != null) Destroy(_sparkMaterial);
            if (_ringMaterial != null) Destroy(_ringMaterial);
            if (_dotTexture != null) Destroy(_dotTexture);
            if (_ringTexture != null) Destroy(_ringTexture);
        }

        private void HandleHit(HitInfo info)
        {
            Quaternion rotation = RotationFor(info.attack.direction);

            switch (info.outcome)
            {
                case HitOutcome.Parried:
                    Spawn(parrySparks != null ? parrySparks : BigSparks(), info.point, rotation);
                    break;

                case HitOutcome.Blocked:
                    Spawn(blockSparks != null ? blockSparks : Sparks(), info.point, rotation);
                    break;

                case HitOutcome.ShieldBroken:
                    Spawn(shieldBreakBurst != null ? shieldBreakBurst : BigSparks(), info.point, rotation);
                    break;

                case HitOutcome.Critical:
                    if (!_stylizedEnabled) break;
                    if (stylizedCriticalHit != null) Spawn(stylizedCriticalHit, info.point, rotation);
                    else if (stylizedHit != null) Spawn(stylizedHit, info.point, rotation);
                    if (criticalShockwave || stylizedCriticalHit == null) Spawn(Shockwave(), info.point, Quaternion.identity);
                    break;

                case HitOutcome.Hit:
                    if (_stylizedEnabled && stylizedHit != null) Spawn(stylizedHit, info.point, rotation);
                    break;
            }
        }

        /// <summary>Efektin +Z ekseni darbe yönüne bakar; kıvılcımlar savurma yönünde saçılır.</summary>
        private Quaternion RotationFor(SwipeDirection direction)
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera == null) return Quaternion.identity;

            Vector2 dir = direction.ToVector();
            Transform cam = viewCamera.transform;
            Vector3 world = cam.right * dir.x + cam.up * dir.y;
            return Quaternion.LookRotation(world, -cam.forward);
        }

        // ------------------------------------------------------------------ Havuz

        private void Spawn(ParticleSystem prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return;

            Queue<ParticleSystem> pool;
            if (!_pools.TryGetValue(prefab, out pool))
            {
                pool = new Queue<ParticleSystem>();
                _pools.Add(prefab, pool);
            }

            ParticleSystem instance = pool.Count > 0 ? pool.Dequeue() : Instantiate(prefab, transform);
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.gameObject.SetActive(true);
            instance.Play(true);

            ParticleSystem.MainModule main = prefab.main;
            float life = main.duration + main.startLifetime.constantMax;

            _active.Add(new ActiveEffect
            {
                instance = instance,
                prefab = prefab,
                releaseAt = Time.time + life
            });
        }

        private void Update()
        {
            // Oyun zamanıyla sayılır: hit-stop sırasında kıvılcımlar da donar.
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveEffect effect = _active[i];
                if (Time.time < effect.releaseAt) continue;

                effect.instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                effect.instance.gameObject.SetActive(false);
                _pools[effect.prefab].Enqueue(effect.instance);
                _active.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ Kodla üretilen şablonlar

        private ParticleSystem Sparks()
        {
            if (_proceduralSparks == null) _proceduralSparks = CreateSparks("Procedural_Sparks", 22, 7f, 0.07f);
            return _proceduralSparks;
        }

        private ParticleSystem BigSparks()
        {
            if (_proceduralBigSparks == null) _proceduralBigSparks = CreateSparks("Procedural_BigSparks", 46, 10.5f, 0.1f);
            return _proceduralBigSparks;
        }

        private ParticleSystem Shockwave()
        {
            if (_proceduralShockwave == null) _proceduralShockwave = CreateShockwave();
            return _proceduralShockwave;
        }

        /// <summary>Kapalı duran şablon nesnesi; havuz bunu prefab gibi çoğaltır.</summary>
        private ParticleSystem CreateTemplate(string templateName)
        {
            GameObject go = new GameObject(templateName);
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            return go.AddComponent<ParticleSystem>();
        }

        private ParticleSystem CreateSparks(string templateName, int count, float speed, float size)
        {
            ParticleSystem ps = CreateTemplate(templateName);

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.25f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(sparkColor, sparkHotColor);
            main.gravityModifier = 1.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 42f;
            shape.radius = 0.04f;

            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(FadeGradient(1f));

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch; // hız yönünde uzayan çizgiler
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 1.6f;
            renderer.sharedMaterial = SparkMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private ParticleSystem CreateShockwave()
        {
            ParticleSystem ps = CreateTemplate("Procedural_Shockwave");

            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.32f;
            main.startSpeed = 0f;
            main.startSize = shockwaveSize;
            main.startColor = shockwaveColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            // Halka küçük başlar, hızla genişler ve sönerek kaybolur.
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve grow = new AnimationCurve(new Keyframe(0f, 0.08f, 0f, 3.2f), new Keyframe(1f, 1f, 0.2f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, grow);

            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(FadeGradient(0.95f));

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = RingMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private static Gradient FadeGradient(float startAlpha)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha * 0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        // ------------------------------------------------------------------ Kodla üretilen malzeme ve dokular

        private static Material CreateEffectMaterial(Texture2D texture)
        {
            // Sprites/Default köşe rengini ve saydamlığı destekler ve varsayılan olarak build'e dahildir.
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;

            Material material = new Material(shader);
            material.mainTexture = texture;
            return material;
        }

        private Material SparkMaterial()
        {
            if (_sparkMaterial == null)
            {
                _dotTexture = CreateRadialTexture(32, 0f, 0f);
                _sparkMaterial = CreateEffectMaterial(_dotTexture);
            }
            return _sparkMaterial;
        }

        private Material RingMaterial()
        {
            if (_ringMaterial == null)
            {
                _ringTexture = CreateRadialTexture(128, 0.82f, 0.16f);
                _ringMaterial = CreateEffectMaterial(_ringTexture);
            }
            return _ringMaterial;
        }

        /// <summary>
        /// ringRadius 0 ise yumuşak nokta, değilse o yarıçapta (0-1) ringWidth kalınlığında halka.
        /// </summary>
        private static Texture2D CreateRadialTexture(int size, float ringRadius, float ringWidth)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);

                    float alpha;
                    if (ringRadius <= 0f) alpha = Mathf.Clamp01(1f - distance);
                    else alpha = Mathf.Clamp01(1f - Mathf.Abs(distance - ringRadius) / ringWidth);

                    alpha *= alpha; // yumuşak kenar
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
