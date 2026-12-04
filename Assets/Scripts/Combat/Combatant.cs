using System;
using System.Collections.Generic;
using UnityEngine;

namespace SwordDuel.Combat
{
    /// <summary>Animator parametre adları. Controller'da olmayanlar sessizce atlanır.</summary>
    public static class AnimParams
    {
        public static readonly int Attack = Animator.StringToHash("Attack");
        public static readonly int Direction = Animator.StringToHash("Direction");   // int 0-7
        public static readonly int Block = Animator.StringToHash("Block");           // bool
        public static readonly int BlockImpact = Animator.StringToHash("BlockImpact");
        public static readonly int Dodge = Animator.StringToHash("Dodge");
        public static readonly int DodgeDir = Animator.StringToHash("DodgeDir");     // int -1 / +1
        public static readonly int Parry = Animator.StringToHash("Parry");
        public static readonly int ParryImpact = Animator.StringToHash("ParryImpact"); // parry tuttu: kılıç çarpışması
        public static readonly int Hit = Animator.StringToHash("Hit");
        public static readonly int Stagger = Animator.StringToHash("Stagger");
        public static readonly int Stunned = Animator.StringToHash("Stunned");       // bool
        public static readonly int Telegraph = Animator.StringToHash("Telegraph");
        public static readonly int Feint = Animator.StringToHash("Feint");
        public static readonly int Heavy = Animator.StringToHash("Heavy");           // bool
        public static readonly int Roar = Animator.StringToHash("Roar");
        public static readonly int Special = Animator.StringToHash("Special");
        public static readonly int Die = Animator.StringToHash("Die");
        public static readonly int Speed = Animator.StringToHash("Speed");           // float
    }

    /// <summary>Oyuncu ve düşmanın ortak tabanı: can, ölüm, güvenli animator erişimi.</summary>
    public abstract class Combatant : MonoBehaviour
    {
        [Header("Combatant")]
        [SerializeField] protected float maxHealth = 100f;
        [SerializeField] protected Animator animator;
        [Tooltip("Darbe efektlerinin çıkacağı nokta (göğüs). Boşsa transform + 1.2m.")]
        [SerializeField] protected Transform hitPoint;
        [SerializeField] protected Transform weaponTip;
        [Tooltip("Animator'sız karakterler için prosedürel hareket. Boşsa çocuklarda aranır.")]
        [SerializeField] protected SwordDuel.VFX.ProceduralCombatMotion motion;

        public event Action<float, float> HealthChanged; // mevcut, azami
        public event Action<Combatant> Died;

        private readonly HashSet<int> _animParams = new HashSet<int>();

        public float Health { get; private set; }
        public float MaxHealth { get { return maxHealth; } }
        public float HealthNormalized { get { return maxHealth > 0f ? Health / maxHealth : 0f; } }
        public bool IsDead { get; private set; }
        public abstract bool IsPlayer { get; }

        public Vector3 HitPoint
        {
            get { return hitPoint != null ? hitPoint.position : transform.position + Vector3.up * 1.2f; }
        }

        public Vector3 WeaponTipPosition
        {
            get { return weaponTip != null ? weaponTip.position : HitPoint; }
        }

        protected virtual void Awake()
        {
            Health = maxHealth;
            if (motion == null) motion = GetComponentInChildren<SwordDuel.VFX.ProceduralCombatMotion>();

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                AnimatorControllerParameter[] parameters = animator.parameters;
                for (int i = 0; i < parameters.Length; i++) _animParams.Add(parameters[i].nameHash);
            }
        }

        /// <summary>Azami canı değiştirir (ekipman, seviye, rakip tanımı).</summary>
        public void SetMaxHealth(float value, bool refill)
        {
            if (IsDead) return;
            maxHealth = Mathf.Max(1f, value);
            Health = refill ? maxHealth : Mathf.Min(Health, maxHealth);
            HealthChanged?.Invoke(Health, maxHealth);
        }

        /// <summary>İyileştirir, gerçekte eklenen can miktarını döndürür.</summary>
        public float Heal(float amount)
        {
            if (IsDead || amount <= 0f) return 0f;
            float before = Health;
            Health = Mathf.Min(maxHealth, Health + amount);
            HealthChanged?.Invoke(Health, maxHealth);
            return Health - before;
        }

        /// <summary>Hasarı uygular, gerçekte düşen can miktarını döndürür.</summary>
        protected float ApplyDamage(float amount)
        {
            if (IsDead || amount <= 0f) return 0f;

            float dealt = Mathf.Min(Health, amount);
            Health -= dealt;
            HealthChanged?.Invoke(Health, maxHealth);

            if (Health <= 0f)
            {
                IsDead = true;
                OnDeath();
                Died?.Invoke(this);
            }

            return dealt;
        }

        protected virtual void OnDeath()
        {
            AnimBool(AnimParams.Stunned, false);
            AnimBool(AnimParams.Block, false);
            AnimTrigger(AnimParams.Die);
        }

        // ---- Parametre yoksa uyarı basmayan animator sarmalayıcıları ----

        // Aynı parametreler prosedürel harekete de iletilir; Animator varsa ikisi birlikte çalışır.

        protected void AnimTrigger(int hash)
        {
            if (motion != null) motion.OnAnimTrigger(hash);
            if (animator != null && _animParams.Contains(hash)) animator.SetTrigger(hash);
        }

        protected void AnimBool(int hash, bool value)
        {
            if (motion != null) motion.OnAnimBool(hash, value);
            if (animator != null && _animParams.Contains(hash)) animator.SetBool(hash, value);
        }

        protected void AnimInt(int hash, int value)
        {
            if (motion != null) motion.OnAnimInt(hash, value);
            if (animator != null && _animParams.Contains(hash)) animator.SetInteger(hash, value);
        }

        protected void AnimFloat(int hash, float value)
        {
            if (motion != null) motion.OnAnimFloat(hash, value);
            if (animator != null && _animParams.Contains(hash)) animator.SetFloat(hash, value);
        }
    }
}
