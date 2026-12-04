using System;
using SwordDuel.Core;
using UnityEngine;

namespace SwordDuel.VFX
{
    /// <summary>
    /// Vuruş hissinin tek ayar masası. Her vuruş sonucunu hit-stop, kamera sarsıntısı,
    /// FOV darbesi ve post-process parlamasına çevirir. Tüm "juice" değerleri buradan ayarlanır.
    /// </summary>
    public class ImpactFeedbackDirector : MonoBehaviour
    {
        [Serializable]
        public struct FeedbackPreset
        {
            [Tooltip("Mikro duraksama (gerçek sn).")]
            public float hitStop;
            [Range(0f, 1f)] public float shake;
            [Tooltip("Negatif = yakınlaşma.")]
            public float fovPunch;
            public float bloomPulse;
            public float vignettePulse;

            public FeedbackPreset(float hitStop, float shake, float fovPunch, float bloomPulse, float vignettePulse)
            {
                this.hitStop = hitStop;
                this.shake = shake;
                this.fovPunch = fovPunch;
                this.bloomPulse = bloomPulse;
                this.vignettePulse = vignettePulse;
            }
        }

        [Header("Oyuncunun Vuruşları")]
        [SerializeField] private FeedbackPreset hit = new FeedbackPreset(0.03f, 0.3f, -1.5f, 0.4f, 0f);
        [SerializeField] private FeedbackPreset critical = new FeedbackPreset(0.07f, 0.65f, -5f, 1.6f, 0.08f);
        [SerializeField] private FeedbackPreset blockedByEnemy = new FeedbackPreset(0.02f, 0.2f, 0f, 0.3f, 0f);
        [SerializeField] private FeedbackPreset special = new FeedbackPreset(0.14f, 1f, -8f, 3f, 0.15f);

        [Header("Düşmanın Vuruşları")]
        [SerializeField] private FeedbackPreset parry = new FeedbackPreset(0.05f, 0.55f, -4f, 1.8f, 0.05f);
        [SerializeField] private FeedbackPreset playerBlock = new FeedbackPreset(0.025f, 0.3f, 0f, 0.5f, 0f);
        [SerializeField] private FeedbackPreset shieldBroken = new FeedbackPreset(0.1f, 0.9f, 4f, 1.2f, 0.2f);
        [SerializeField] private FeedbackPreset playerHurt = new FeedbackPreset(0.05f, 0.6f, 3f, 0.2f, 0.25f);
        [SerializeField] private FeedbackPreset dodge = new FeedbackPreset(0f, 0.08f, -1f, 0f, 0f);

        [Header("Kalıcı Zoom (FOV ofseti)")]
        [SerializeField] private float specialZoom = -12f;
        [SerializeField] private float punishZoom = -3.5f;

        [Header("Faz Geçişi")]
        [SerializeField] private FeedbackPreset phaseChange = new FeedbackPreset(0.12f, 0.8f, 5f, 2f, 0.2f);

        private bool _specialActive;
        private bool _punishActive;

        private void OnEnable()
        {
            GameEvents.HitResolved += HandleHit;
            GameEvents.SpecialStarted += HandleSpecialStarted;
            GameEvents.SpecialEnded += HandleSpecialEnded;
            GameEvents.PunishWindowOpened += HandlePunishOpened;
            GameEvents.PunishWindowClosed += HandlePunishClosed;
            GameEvents.BossPhaseChanged += HandlePhaseChanged;
        }

        private void OnDisable()
        {
            GameEvents.HitResolved -= HandleHit;
            GameEvents.SpecialStarted -= HandleSpecialStarted;
            GameEvents.SpecialEnded -= HandleSpecialEnded;
            GameEvents.PunishWindowOpened -= HandlePunishOpened;
            GameEvents.PunishWindowClosed -= HandlePunishClosed;
            GameEvents.BossPhaseChanged -= HandlePhaseChanged;
        }

        private void HandleHit(HitInfo info)
        {
            FeedbackPreset preset;

            if (info.attackerIsPlayer)
            {
                if (info.attack.isSpecial) preset = special;
                else if (info.outcome == HitOutcome.Critical) preset = critical;
                else if (info.outcome == HitOutcome.Blocked) preset = blockedByEnemy;
                else if (info.outcome == HitOutcome.Hit) preset = hit;
                else return;
            }
            else
            {
                switch (info.outcome)
                {
                    case HitOutcome.Parried: preset = parry; break;
                    case HitOutcome.Blocked: preset = playerBlock; break;
                    case HitOutcome.ShieldBroken: preset = shieldBroken; break;
                    case HitOutcome.Hit: preset = playerHurt; break;
                    case HitOutcome.Dodged: preset = dodge; break;
                    default: return;
                }

                // Ağır darbeler her sonuçta daha sert hissedilsin.
                if (info.attack.isHeavy && info.outcome != HitOutcome.Dodged)
                {
                    preset.shake = Mathf.Clamp01(preset.shake * 1.4f);
                    preset.hitStop *= 1.3f;
                }
            }

            Play(preset, info.attack.direction.ToVector());
        }

        private void Play(FeedbackPreset preset, Vector2 screenDirection)
        {
            if (preset.hitStop > 0f && TimeController.Instance != null)
                TimeController.Instance.HitStop(preset.hitStop);

            CameraFeelController cam = CameraFeelController.Instance;
            if (cam != null)
            {
                cam.Shake(screenDirection, preset.shake);
                if (!Mathf.Approximately(preset.fovPunch, 0f)) cam.PunchFov(preset.fovPunch);
            }

            PostProcessController post = PostProcessController.Instance;
            if (post != null && (preset.bloomPulse > 0f || preset.vignettePulse > 0f))
                post.Pulse(preset.bloomPulse, preset.vignettePulse);
        }

        private void HandleSpecialStarted()
        {
            _specialActive = true;
            if (PostProcessController.Instance != null) PostProcessController.Instance.SetSlowMoLook(true);
            RefreshZoom();
        }

        private void HandleSpecialEnded()
        {
            _specialActive = false;
            if (PostProcessController.Instance != null) PostProcessController.Instance.SetSlowMoLook(false);
            RefreshZoom();
        }

        private void HandlePunishOpened(float duration)
        {
            _punishActive = true;
            RefreshZoom();
        }

        private void HandlePunishClosed()
        {
            _punishActive = false;
            RefreshZoom();
        }

        private void HandlePhaseChanged(int phase)
        {
            if (PostProcessController.Instance != null) PostProcessController.Instance.SetRageMode(phase >= 2);
            if (phase >= 2) Play(phaseChange, Vector2.zero);
        }

        private void RefreshZoom()
        {
            CameraFeelController cam = CameraFeelController.Instance;
            if (cam == null) return;

            float zoom = 0f;
            if (_specialActive) zoom = specialZoom;
            else if (_punishActive) zoom = punishZoom;
            cam.SetZoom(zoom);
        }
    }
}
