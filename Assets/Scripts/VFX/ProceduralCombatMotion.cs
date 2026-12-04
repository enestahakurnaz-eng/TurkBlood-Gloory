using System.Collections.Generic;
using SwordDuel.Combat;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.VFX
{
    /// <summary>
    /// Animator'sız yer tutucu karakterler için prosedürel dövüş hareketi.
    /// Combatant'ın animator sarmalayıcıları (AnimTrigger / AnimBool / AnimInt / AnimFloat)
    /// aynı parametreleri buraya da iletir; böylece dövüş kodu değişmeden karakter
    /// savurur, kaçınır, blok alır, sarsılır ve düşer.
    /// Beklenen hiyerarşi: kök > Visual (body) > WeaponPivot (weaponArm), ShieldPivot (shieldArm).
    /// Silahın namlusu weaponArm'ın yerel +Y ekseni boyunca uzanmalıdır.
    /// Oyun zamanıyla çalışır: hit-stop sırasında poz donar.
    /// </summary>
    public class ProceduralCombatMotion : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private enum WeaponMode
        {
            Rest,
            Telegraph,
            Swing,
            Parry,
            Roar
        }

        [Header("Parçalar")]
        [Tooltip("Tüm görseli taşıyan çocuk. Kök nesne yerinde kalır, bu oynatılır.")]
        [SerializeField] private Transform body;
        [SerializeField] private Transform weaponArm;
        [SerializeField] private Transform shieldArm;
        [Tooltip("Hasar alınca kırmızı parlayacak renderer'lar. Boşsa gövdedekiler otomatik toplanır.")]
        [SerializeField] private Renderer[] flashRenderers;
        [Tooltip("Karakter kameraya dönükse (rakipler) açık: ekran yönleri yatayda aynalanır.")]
        [SerializeField] private bool facesCamera;

        [Header("Savurma (sn)")]
        [SerializeField] private float anticipationTime = 0.05f;
        [SerializeField] private float strikeTime = 0.15f;
        [SerializeField] private float recoverTime = 0.18f;
        [SerializeField] private float swingBodyYaw = 28f;
        [SerializeField] private float lungeDistance = 0.18f;

        [Header("Kaçınma")]
        [SerializeField] private float dodgeTime = 0.4f;
        [SerializeField] private float dashDistance = 0.75f;
        [SerializeField] private float dashTilt = 20f;

        [Header("Blok")]
        [Tooltip("Kalkanın blokta gideceği ofset: x gövde merkezine doğru, y yukarı, z öne.")]
        [SerializeField] private Vector3 blockShieldOffset = new Vector3(0.24f, 0.2f, 0.3f);

        [Header("Hasar")]
        [SerializeField] private float flinchDistance = 0.22f;
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.12f, 0.1f);
        [Tooltip("Kırmızı parlamanın süresi (gerçek sn).")]
        [SerializeField] private float hitFlashTime = 0.1f;

        [Header("Yumuşatma")]
        [SerializeField] private float poseSharpness = 18f;

        // Dinlenme pozu
        private Vector3 _restBodyPos;
        private Quaternion _restBodyRot;
        private Vector3 _restWeaponPos;
        private Quaternion _restWeaponRot;
        private Vector3 _restShieldPos;
        private Quaternion _restShieldRot;

        // Yumuşatılmış güncel poz
        private Vector3 _bodyPos;
        private Vector3 _bodyEuler;
        private Vector3 _weaponPos;
        private Quaternion _weaponRot;
        private Vector3 _shieldPos;
        private Vector3 _shieldEuler;

        // Durum
        private WeaponMode _mode;
        private float _modeTime;
        private Vector3 _dir = Vector3.right;
        private float _swingA, _swingS, _swingR;
        private float _swingAmplitude = 1f;

        private int _direction;
        private int _dodgeDirection = 1;
        private float _speed = 1f;

        private bool _blockHeld;
        private float _blockPulse;
        private float _blockWeight;
        private float _shieldKick;

        private float _dodgeElapsed = -1f;
        private float _dodgeSign;

        private float _recoil;
        private float _flinch;
        private bool _stunned;
        private bool _dead;
        private float _deadTime;

        private MaterialPropertyBlock _block;
        private bool _flashing;
        private float _flashUntil;
        private float _phase;
        private bool _ready;

        private void Awake()
        {
            if (body == null) body = transform.Find("Visual");
            if (body != null)
            {
                if (weaponArm == null) weaponArm = body.Find("WeaponPivot");
                if (shieldArm == null) shieldArm = body.Find("ShieldPivot");
            }

            if (body == null)
            {
                Debug.LogWarning("ProceduralCombatMotion: 'body' atanmamış ve 'Visual' çocuğu yok.", this);
                enabled = false;
                return;
            }

            _restBodyPos = body.localPosition;
            _restBodyRot = body.localRotation;

            if (weaponArm != null)
            {
                _restWeaponPos = weaponArm.localPosition;
                _restWeaponRot = weaponArm.localRotation;
            }
            _weaponRot = _restWeaponRot;

            if (shieldArm != null)
            {
                _restShieldPos = shieldArm.localPosition;
                _restShieldRot = shieldArm.localRotation;
            }

            if (flashRenderers == null || flashRenderers.Length == 0) flashRenderers = CollectFlashRenderers();

            _block = new MaterialPropertyBlock();
            _phase = Random.value * 6.28f;
            _ready = true;
        }

        /// <summary>Gövdedeki mesh'ler; silah hariç (silahın emisyonunu WeaponTelegraphFlash yönetir).</summary>
        private Renderer[] CollectFlashRenderers()
        {
            List<Renderer> list = new List<Renderer>();
            foreach (MeshRenderer renderer in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (weaponArm != null && renderer.transform.IsChildOf(weaponArm)) continue;
                list.Add(renderer);
            }
            return list.ToArray();
        }

        // ================================================================== Combatant'tan gelen parametreler

        public void OnAnimInt(int hash, int value)
        {
            if (hash == AnimParams.Direction) _direction = value;
            else if (hash == AnimParams.DodgeDir) _dodgeDirection = value;
        }

        public void OnAnimFloat(int hash, float value)
        {
            if (hash == AnimParams.Speed) _speed = Mathf.Clamp(value, 0.4f, 3f);
        }

        public void OnAnimBool(int hash, bool value)
        {
            if (hash == AnimParams.Block) _blockHeld = value;
            else if (hash == AnimParams.Stunned) _stunned = value;
        }

        public void OnAnimTrigger(int hash)
        {
            if (!_ready || _dead) return;

            if (hash == AnimParams.Attack)
            {
                // Telegraph pozundaysa silah zaten gerilmiştir; ön hazırlığı atla.
                float anticipation = _mode == WeaponMode.Telegraph ? 0f : anticipationTime;
                StartSwing(DirectionVector(), anticipation, strikeTime, recoverTime, 1f);
            }
            else if (hash == AnimParams.Telegraph)
            {
                _dir = DirectionVector();
                if (_mode != WeaponMode.Telegraph) _modeTime = 0f;
                _mode = WeaponMode.Telegraph;
            }
            else if (hash == AnimParams.Parry)
            {
                _dir = DirectionVector();
                SetMode(WeaponMode.Parry);
            }
            else if (hash == AnimParams.ParryImpact)
            {
                _recoil = Mathf.Max(_recoil, 0.65f); // kılıçlar çarpıştı: geri tepme
            }
            else if (hash == AnimParams.BlockImpact)
            {
                _shieldKick = 1f;
                _blockPulse = 0.35f; // blok tuşu olmayan rakipler de kalkanı kaldırsın
            }
            else if (hash == AnimParams.Hit)
            {
                _flinch = 1f;
                FlashRed();
            }
            else if (hash == AnimParams.Stagger)
            {
                _recoil = 1f;
                SetMode(WeaponMode.Rest);
            }
            else if (hash == AnimParams.Dodge)
            {
                _dodgeElapsed = 0f;
                _dodgeSign = facesCamera ? -_dodgeDirection : _dodgeDirection;
            }
            else if (hash == AnimParams.Special)
            {
                // Osmanlı Tokadı: sağdan sola geniş, ağır savurma (ağır çekimde oynar).
                Vector3 left = new Vector3(facesCamera ? 1f : -1f, 0f, 0f);
                StartSwing(left, 0.06f, 0.07f, 0.35f, 1.5f);
            }
            else if (hash == AnimParams.Roar)
            {
                SetMode(WeaponMode.Roar);
            }
            else if (hash == AnimParams.Die)
            {
                _dead = true;
                _deadTime = 0f;
                _dodgeElapsed = -1f;
            }
        }

        private Vector3 DirectionVector()
        {
            Vector2 v = ((SwipeDirection)Mathf.Clamp(_direction, 0, DirectionUtil.Count - 1)).ToVector();
            return new Vector3(facesCamera ? -v.x : v.x, v.y, 0f);
        }

        private void SetMode(WeaponMode mode)
        {
            _mode = mode;
            _modeTime = 0f;
        }

        private void StartSwing(Vector3 direction, float anticipation, float strike, float recover, float amplitude)
        {
            _dir = direction;
            _swingA = anticipation / _speed;
            _swingS = Mathf.Max(0.02f, strike / _speed);
            _swingR = recover / _speed;
            _swingAmplitude = amplitude;
            SetMode(WeaponMode.Swing);
        }

        // ================================================================== Poz hesabı

        /// <summary>Namlu (yerel +Y) verilen gövde-yerel yöne baksın.</summary>
        private static Quaternion AimBlade(Vector3 localDirection)
        {
            return Quaternion.FromToRotation(Vector3.up, localDirection.normalized);
        }

        private Vector3 WindupDirection()
        {
            return -_dir + Vector3.forward * 0.3f + Vector3.up * 0.35f;
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private void LateUpdate()
        {
            UpdateFlash();

            float dt = Time.deltaTime;
            if (dt <= 0f) return; // hit-stop: poz donsun

            // ---- Hedef poz (dinlenme pozuna göre ofsetler)
            Vector3 bodyPos = Vector3.zero;
            Vector3 bodyEuler = Vector3.zero;
            Vector3 weaponPos = Vector3.zero;
            Quaternion weaponRot = _restWeaponRot;
            Vector3 shieldPos = Vector3.zero;
            Vector3 shieldEuler = Vector3.zero;
            float sharpness = poseSharpness;

            if (_dead)
            {
                // Geriye doğru yere yığıl ve orada kal.
                _deadTime += dt;
                float k = Ease(_deadTime / 0.7f);
                bodyEuler = new Vector3(-84f * k, 0f, 8f * k);
                bodyPos = new Vector3(0f, 0.12f * k, -0.25f * k);
                weaponRot = Quaternion.Slerp(_restWeaponRot, AimBlade(Vector3.forward + Vector3.down * 0.4f), k);
                Apply(bodyPos, bodyEuler, weaponPos, weaponRot, shieldPos, shieldEuler, 14f, dt);
                return;
            }

            // Nefes alma
            bodyPos.y += Mathf.Sin(Time.time * 2f + _phase) * 0.012f;

            _modeTime += dt;

            switch (_mode)
            {
                case WeaponMode.Telegraph:
                    // Silah, vuracağı yönün tersine gerilir: oyuncu yönü buradan okur.
                    weaponRot = AimBlade(WindupDirection());
                    weaponPos = -_dir * 0.12f + Vector3.up * 0.1f;
                    bodyEuler.y = -_dir.x * 14f;
                    bodyEuler.x = -5f;
                    break;

                case WeaponMode.Swing:
                    EvaluateSwing(ref bodyPos, ref bodyEuler, ref weaponPos, ref weaponRot, ref sharpness);
                    break;

                case WeaponMode.Parry:
                    if (_modeTime < 0.22f)
                    {
                        // Kılıç gelen darbeye çapraz, gövdenin önünde.
                        Vector3 across = new Vector3(-_dir.y, _dir.x, 0f);
                        if (across.y < 0f) across = -across;
                        weaponRot = AimBlade(across * 0.9f + Vector3.forward * 0.45f + Vector3.up * 0.3f);
                        weaponPos = new Vector3(-_restWeaponPos.x * 0.6f, 0.15f, 0.3f) + _dir * 0.12f;
                        sharpness = 50f;
                    }
                    else
                    {
                        _mode = WeaponMode.Rest;
                    }
                    break;

                case WeaponMode.Roar:
                    if (_modeTime < 1.5f)
                    {
                        weaponRot = AimBlade(Vector3.up + Vector3.forward * 0.2f);
                        weaponPos = Vector3.up * 0.35f;
                        bodyEuler.x = -12f;
                        bodyPos.y += Mathf.Sin(Time.time * 34f) * 0.02f;
                    }
                    else
                    {
                        _mode = WeaponMode.Rest;
                    }
                    break;
            }

            // ---- Kaçınma: yana atıl, eğil, geri dön
            if (_dodgeElapsed >= 0f)
            {
                _dodgeElapsed += dt;
                float u = _dodgeElapsed / dodgeTime;
                if (u >= 1f)
                {
                    _dodgeElapsed = -1f;
                }
                else
                {
                    float c = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.55f)); // hızlı çıkış, yumuşak dönüş
                    bodyPos.x += _dodgeSign * dashDistance * c;
                    bodyPos.y -= 0.08f * c;
                    bodyEuler.z += -_dodgeSign * dashTilt * c;
                    sharpness = Mathf.Max(sharpness, 40f);
                }
            }

            // ---- Blok: kalkan kolu öne ve yukarı
            if (_blockPulse > 0f) _blockPulse -= dt;
            float blockTarget = _blockHeld || _blockPulse > 0f ? 1f : 0f;
            _blockWeight = Mathf.MoveTowards(_blockWeight, blockTarget, dt * 9f);
            _shieldKick = Mathf.MoveTowards(_shieldKick, 0f, dt * 6f);

            float towardCenter = _restShieldPos.x < 0f ? 1f : -1f;
            shieldPos = new Vector3(blockShieldOffset.x * towardCenter, blockShieldOffset.y, blockShieldOffset.z) * _blockWeight;
            shieldPos.z -= 0.16f * _shieldKick;
            shieldEuler = new Vector3(-14f * _blockWeight + 10f * _shieldKick, 0f, 0f);
            bodyPos.y -= 0.06f * _blockWeight;
            bodyPos.z -= 0.07f * _shieldKick;
            bodyEuler.x += 6f * _blockWeight;

            // ---- Geri tepme (parry / denge kaybı) ve sarsılma (hasar)
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 3.2f);
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 5f);

            if (_recoil > 0f)
            {
                bodyPos.z -= 0.18f * _recoil;
                bodyEuler.x -= 10f * _recoil;
                weaponRot = Quaternion.Euler(-50f * _recoil, 0f, 0f) * weaponRot;
                weaponPos += new Vector3(0f, 0.1f, -0.15f) * _recoil;
            }

            if (_flinch > 0f)
            {
                bodyPos.z -= flinchDistance * _flinch;
                bodyEuler.x -= 14f * _flinch;
                if (_flinch > 0.5f) sharpness = Mathf.Max(sharpness, 45f);
            }

            // ---- Sersemleme: öne eğik, sallanan, silahı düşük
            if (_stunned)
            {
                bodyEuler.x += 16f;
                bodyEuler.z += Mathf.Sin(Time.time * 3f + _phase) * 5f;
                if (_mode == WeaponMode.Rest)
                    weaponRot = AimBlade(Vector3.down * 0.8f + Vector3.forward * 0.45f);
            }

            Apply(bodyPos, bodyEuler, weaponPos, weaponRot, shieldPos, shieldEuler, sharpness, dt);
        }

        private void EvaluateSwing(
            ref Vector3 bodyPos, ref Vector3 bodyEuler, ref Vector3 weaponPos, ref Quaternion weaponRot, ref float sharpness)
        {
            Vector3 start = WindupDirection().normalized;
            Vector3 middle = (Vector3.forward + Vector3.up * 0.2f).normalized;
            Vector3 end = (_dir + Vector3.forward * 0.45f - Vector3.up * 0.05f).normalized;
            float t = _modeTime;

            if (t < _swingA)
            {
                // Ön hazırlık: silahı ters tarafa ger.
                weaponRot = AimBlade(start);
                weaponPos = -_dir * 0.12f + Vector3.up * 0.1f;
                bodyEuler.y = -_dir.x * 14f;
                sharpness = 32f;
            }
            else if (t < _swingA + _swingS)
            {
                // Vuruş: ters taraftan önden geçerek saldırı yönüne.
                float s = Ease((t - _swingA) / _swingS);
                Vector3 blade = s < 0.5f
                    ? Vector3.Slerp(start, middle, s * 2f)
                    : Vector3.Slerp(middle, end, (s - 0.5f) * 2f);
                float arc = Mathf.Sin(Mathf.PI * s);

                weaponRot = AimBlade(blade);
                weaponPos = Vector3.forward * (0.28f * arc) + _dir * (0.18f * (2f * s - 1f));
                bodyEuler.y = _dir.x * swingBodyYaw * (2f * s - 1f) * _swingAmplitude;
                bodyEuler.x = (10f * arc - _dir.y * 6f * (2f * s - 1f)) * _swingAmplitude;
                bodyPos.z = lungeDistance * arc * _swingAmplitude;
                sharpness = 60f;
            }
            else if (t < _swingA + _swingS + _swingR)
            {
                // Toparlanma: hedef dinlenme pozu, yumuşatma geri getirir.
                sharpness = 12f;
            }
            else
            {
                _mode = WeaponMode.Rest;
            }
        }

        private void Apply(
            Vector3 bodyPos, Vector3 bodyEuler, Vector3 weaponPos, Quaternion weaponRot,
            Vector3 shieldPos, Vector3 shieldEuler, float sharpness, float dt)
        {
            float k = 1f - Mathf.Exp(-sharpness * dt);

            _bodyPos = Vector3.Lerp(_bodyPos, bodyPos, k);
            _bodyEuler = Vector3.Lerp(_bodyEuler, bodyEuler, k);
            _weaponPos = Vector3.Lerp(_weaponPos, weaponPos, k);
            _weaponRot = Quaternion.Slerp(_weaponRot, weaponRot, k);
            _shieldPos = Vector3.Lerp(_shieldPos, shieldPos, k);
            _shieldEuler = Vector3.Lerp(_shieldEuler, shieldEuler, k);

            body.localPosition = _restBodyPos + _bodyPos;
            body.localRotation = _restBodyRot * Quaternion.Euler(_bodyEuler);

            if (weaponArm != null)
            {
                weaponArm.localPosition = _restWeaponPos + _weaponPos;
                weaponArm.localRotation = _weaponRot;
            }

            if (shieldArm != null)
            {
                shieldArm.localPosition = _restShieldPos + _shieldPos;
                shieldArm.localRotation = _restShieldRot * Quaternion.Euler(_shieldEuler);
            }
        }

        // ================================================================== Kırmızı parlama

        private void FlashRed()
        {
            if (flashRenderers == null) return;

            _flashing = true;
            _flashUntil = Time.unscaledTime + hitFlashTime;

            for (int i = 0; i < flashRenderers.Length; i++)
            {
                Renderer renderer = flashRenderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, hitFlashColor); // URP/Lit
                _block.SetColor(ColorId, hitFlashColor);     // Standard
                renderer.SetPropertyBlock(_block);
            }
        }

        private void UpdateFlash()
        {
            if (!_flashing || Time.unscaledTime < _flashUntil) return;
            _flashing = false;

            // Blok temizlenince malzemenin kendi rengi geri gelir.
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                if (flashRenderers[i] != null) flashRenderers[i].SetPropertyBlock(null);
            }
        }

        private void OnDisable()
        {
            if (!_flashing || flashRenderers == null) return;
            _flashing = false;
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                if (flashRenderers[i] != null) flashRenderers[i].SetPropertyBlock(null);
            }
        }
    }
}
