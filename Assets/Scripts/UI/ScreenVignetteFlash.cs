using SwordDuel.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SwordDuel.UI
{
    /// <summary>
    /// Tam ekran kenar parlaması. Oyuncu hasar alınca kenarlar kırmızı, başarılı blokta mavi,
    /// parry'de altın rengi parlar. Canvas'ı kaplayan bir Image üzerinde durur;
    /// kenar dokusunu kendisi üretir (ortası saydam, kenarları opak).
    /// Gerçek zamanla söner: hit-stop ve ağır çekimde takılmaz.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class ScreenVignetteFlash : MonoBehaviour
    {
        [Header("Renkler")]
        [SerializeField] private Color hurtColor = new Color(1f, 0.08f, 0.06f);
        [SerializeField] private Color blockColor = new Color(0.3f, 0.62f, 1f);
        [SerializeField] private Color parryColor = new Color(1f, 0.82f, 0.3f);
        [SerializeField] private Color shieldBrokenColor = new Color(1f, 0.35f, 0.05f);

        [Header("Şiddet (0-1)")]
        [Range(0f, 1f)] [SerializeField] private float hurtStrength = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float blockStrength = 0.45f;
        [Range(0f, 1f)] [SerializeField] private float parryStrength = 0.7f;
        [Range(0f, 1f)] [SerializeField] private float shieldBrokenStrength = 1f;

        [Header("Şekil")]
        [Tooltip("Parlamanın başladığı yarıçap (0 = merkez, 1 = kenar ortası).")]
        [Range(0.2f, 0.95f)] [SerializeField] private float innerRadius = 0.55f;
        [Tooltip("Sönme hızı; büyük değer daha kısa parlama.")]
        [SerializeField] private float fadeSpeed = 3.5f;

        private Image _image;
        private Texture2D _texture;
        private Sprite _sprite;
        private Color _color = Color.white;
        private float _alpha;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _image.raycastTarget = false; // dokunuşları ve swipe'ı engellemesin

            _texture = CreateVignetteTexture(128, innerRadius);
            _sprite = Sprite.Create(_texture, new Rect(0f, 0f, _texture.width, _texture.height), new Vector2(0.5f, 0.5f), 100f);
            _image.sprite = _sprite;
            _image.type = Image.Type.Simple;
            _image.preserveAspect = false;
            _image.color = Color.clear;
        }

        private void OnEnable()
        {
            GameEvents.HitResolved += HandleHit;
            GameEvents.DuelStarted += Clear;
        }

        private void OnDisable()
        {
            GameEvents.HitResolved -= HandleHit;
            GameEvents.DuelStarted -= Clear;
        }

        private void OnDestroy()
        {
            if (_sprite != null) Destroy(_sprite);
            if (_texture != null) Destroy(_texture);
        }

        private void HandleHit(HitInfo info)
        {
            if (info.attackerIsPlayer) return; // yalnızca oyuncuya gelen darbeler

            switch (info.outcome)
            {
                case HitOutcome.Hit: Flash(hurtColor, hurtStrength); break;
                case HitOutcome.Blocked: Flash(blockColor, blockStrength); break;
                case HitOutcome.Parried: Flash(parryColor, parryStrength); break;
                case HitOutcome.ShieldBroken: Flash(shieldBrokenColor, shieldBrokenStrength); break;
            }
        }

        /// <summary>Kenarları verilen renkte parlatır. Daha güçlü bir parlama sürüyorsa onu bastırmaz.</summary>
        public void Flash(Color color, float strength)
        {
            strength = Mathf.Clamp01(strength);
            if (strength < _alpha) return;

            _color = color;
            _alpha = strength;
            Apply();
        }

        private void Clear()
        {
            _alpha = 0f;
            Apply();
        }

        private void Update()
        {
            if (_alpha <= 0f) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _alpha *= Mathf.Exp(-fadeSpeed * dt);
            if (_alpha < 0.01f) _alpha = 0f;
            Apply();
        }

        private void Apply()
        {
            _image.color = new Color(_color.r, _color.g, _color.b, _alpha);
        }

        private static Texture2D CreateVignetteTexture(int size, float inner)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;

            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            const float outer = 1.25f; // köşeler (yarıçap ~1.41) tam opak olsun

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, distance));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false); // okunabilir kalsın: Sprite.Create dış hattı dokudan çıkarır
            return texture;
        }
    }
}
