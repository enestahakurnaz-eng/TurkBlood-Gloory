using UnityEngine;

namespace SwordDuel.Core
{
    /// <summary>Saat yönünde 8 yön. Değer * 45° = yukarıdan itibaren açı.</summary>
    public enum SwipeDirection
    {
        Up = 0,
        UpRight = 1,
        Right = 2,
        DownRight = 3,
        Down = 4,
        DownLeft = 5,
        Left = 6,
        UpLeft = 7
    }

    public enum DodgeDirection
    {
        Left = -1,
        Right = 1
    }

    public enum HitOutcome
    {
        Ignored,       // hedef dokunulmaz (özel yetenek, ölü vb.) - geri bildirim yok
        Hit,
        Critical,
        Blocked,
        ShieldBroken,  // bloklandı ama kalkan kırıldı
        Parried,
        Dodged
    }

    /// <summary>Tek bir vuruşun verisi. Yön, kılıcın ekranda hareket ettiği yöndür.</summary>
    public struct AttackData
    {
        public SwipeDirection direction;
        public float damage;
        public float shieldDamage;
        public bool isCritical;
        public bool isHeavy;    // kalkan kıran ağır darbe
        public bool isSpecial;  // Osmanlı Tokadı
        public int comboIndex;
        public int comboLength;

        // Ekipman kaynaklı alanlar (oyuncu saldırılarında dolar)
        public float armorPenetration; // 0-1: hedef zırhının yok sayılan oranı (Teber)
        public float bleedDps;         // kritik isabette uygulanan kanama (Yatağan / Şemşir)
        public float bleedDuration;
    }

    /// <summary>Çözümlenmiş bir vuruşun sonucu. VFX ve UI bunu dinler.</summary>
    public struct HitInfo
    {
        public bool attackerIsPlayer;
        public AttackData attack;
        public HitOutcome outcome;
        public float damageDealt;
        public Vector3 point;
    }

    public static class DirectionUtil
    {
        public const int Count = 8;

        public static SwipeDirection Opposite(this SwipeDirection d)
        {
            return (SwipeDirection)(((int)d + 4) % Count);
        }

        /// <summary>Ekran uzayında birim vektör (x sağ, y yukarı).</summary>
        public static Vector2 ToVector(this SwipeDirection d)
        {
            float rad = (int)d * 45f * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
        }

        public static SwipeDirection FromVector(Vector2 v)
        {
            float angle = Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg; // 0 = yukarı, saat yönü pozitif
            if (angle < 0f) angle += 360f;
            int index = Mathf.RoundToInt(angle / 45f) % Count;
            return (SwipeDirection)index;
        }

        /// <summary>-1 sola, +1 sağa, 0 tam dikey.</summary>
        public static int HorizontalSign(this SwipeDirection d)
        {
            float x = d.ToVector().x;
            if (x > 0.1f) return 1;
            if (x < -0.1f) return -1;
            return 0;
        }

        /// <summary>İki yön arasındaki 45°'lik adım sayısı (0-4).</summary>
        public static int StepsBetween(SwipeDirection a, SwipeDirection b)
        {
            int diff = Mathf.Abs((int)a - (int)b);
            return Mathf.Min(diff, Count - diff);
        }

        /// <summary>Yukarıyı gösteren bir UI okunu bu yöne çevirmek için Z rotasyonu.</summary>
        public static float ZRotation(this SwipeDirection d)
        {
            return -(int)d * 45f;
        }

        public static SwipeDirection RandomDirection()
        {
            return (SwipeDirection)Random.Range(0, Count);
        }

        /// <summary>Verilen yönden en az minSteps adım uzak rastgele bir yön.</summary>
        public static SwipeDirection RandomOther(SwipeDirection except, int minSteps)
        {
            minSteps = Mathf.Clamp(minSteps, 1, 4);
            int offset = Random.Range(minSteps, Count - minSteps + 1);
            return (SwipeDirection)(((int)except + offset) % Count);
        }
    }
}
