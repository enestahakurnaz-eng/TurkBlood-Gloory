using System.Collections.Generic;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.VFX
{
    /// <summary>
    /// Darbe partikülleri için havuz. Blok/parry kıvılcımları her zaman oynar;
    /// gövde isabetlerindeki stilize darbe efekti (kan yok, toz/parlama; PEGI 12)
    /// ayarlardan açılıp kapatılabilir ve tercih PlayerPrefs'te saklanır.
    /// </summary>
    public class ImpactVFXManager : MonoBehaviour
    {
        private const string StylizedPrefKey = "vfx_stylized_impacts";

        [Header("Prefab'lar (ParticleSystem)")]
        [SerializeField] private ParticleSystem parrySparks;
        [SerializeField] private ParticleSystem blockSparks;
        [SerializeField] private ParticleSystem shieldBreakBurst;
        [SerializeField] private ParticleSystem stylizedHit;
        [SerializeField] private ParticleSystem stylizedCriticalHit;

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

        private void HandleHit(HitInfo info)
        {
            ParticleSystem prefab = null;

            switch (info.outcome)
            {
                case HitOutcome.Parried:
                    prefab = parrySparks;
                    break;
                case HitOutcome.Blocked:
                    prefab = blockSparks;
                    break;
                case HitOutcome.ShieldBroken:
                    prefab = shieldBreakBurst != null ? shieldBreakBurst : blockSparks;
                    break;
                case HitOutcome.Critical:
                    if (_stylizedEnabled) prefab = stylizedCriticalHit != null ? stylizedCriticalHit : stylizedHit;
                    break;
                case HitOutcome.Hit:
                    if (_stylizedEnabled) prefab = stylizedHit;
                    break;
            }

            if (prefab == null) return;
            Spawn(prefab, info.point, RotationFor(info.attack.direction));
        }

        /// <summary>Efektin +Z ekseni darbe yönüne bakar; kıvılcımlar savurma yönünde saçılır.</summary>
        private Quaternion RotationFor(SwipeDirection direction)
        {
            if (viewCamera == null) return Quaternion.identity;

            Vector2 dir = direction.ToVector();
            Transform cam = viewCamera.transform;
            Vector3 world = cam.right * dir.x + cam.up * dir.y;
            return Quaternion.LookRotation(world, -cam.forward);
        }

        private void Spawn(ParticleSystem prefab, Vector3 position, Quaternion rotation)
        {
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
    }
}
