using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SwordDuel.Core
{
    /// <summary>
    /// WebGL (fare sürükleme + klavye) ve Android (dokunmatik swipe + ekran butonları)
    /// için tek giriş katmanı. Oyun kodu yalnızca buradaki olayları dinler.
    /// Not: Klasik Input API kullanır. Player Settings > Active Input Handling
    /// "Input Manager (Old)" veya "Both" olmalıdır.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class InputManager : MonoBehaviour
    {
        public static InputManager Instance { get; private set; }

        public event Action<SwipeDirection> Swipe;
        public event Action<bool> BlockChanged;
        public event Action<DodgeDirection> Dodge;
        public event Action Special;

        [Header("Swipe")]
        [Tooltip("Swipe sayılması için gereken en kısa mesafe (inç). Mobilde DPI'a göre ölçeklenir.")]
        [SerializeField] private float minSwipeInches = 0.3f;
        [Tooltip("DPI bilinmiyorsa veya düşükse: ekranın kısa kenarına oranla en kısa mesafe.")]
        [SerializeField] private float minSwipeScreenFraction = 0.06f;
        [Tooltip("Bu süreden uzun süren sürüklemede başlangıç noktası yenilenir.")]
        [SerializeField] private float maxSwipeTime = 0.5f;

        [Header("Klavye")]
        [SerializeField] private KeyCode blockKey = KeyCode.Space;
        [SerializeField] private KeyCode dodgeLeftKey = KeyCode.A;
        [SerializeField] private KeyCode dodgeRightKey = KeyCode.D;
        [SerializeField] private KeyCode dodgeLeftAltKey = KeyCode.LeftArrow;
        [SerializeField] private KeyCode dodgeRightAltKey = KeyCode.RightArrow;
        [SerializeField] private KeyCode specialKey = KeyCode.F;

        private const int MouseId = -1;

        private bool _inputEnabled = true;
        private bool _keyBlock;
        private bool _uiBlock;
        private bool _blockHeld;

        private bool _tracking;
        private bool _fired;
        private int _pointerId;
        private Vector2 _startPos;
        private float _startTime;

        private PointerEventData _pointerData;
        private readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();

        public bool IsBlockHeld { get { return _blockHeld; } }

        public bool InputEnabled
        {
            get { return _inputEnabled; }
            set
            {
                _inputEnabled = value;
                if (!value)
                {
                    _tracking = false;
                    _keyBlock = false;
                    _uiBlock = false;
                    RefreshBlock();
                }
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            // Dokunuşlar ayrıca fare olayı üretmesin; ikisini ayrı ayrı işliyoruz.
            Input.simulateMouseWithTouches = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_inputEnabled) return;

            HandleKeyboard();

            if (Input.touchCount > 0) HandleTouches();
            else HandleMouse();
        }

        // ------------------------------------------------------------------ Klavye

        private void HandleKeyboard()
        {
            _keyBlock = Input.GetKey(blockKey);
            RefreshBlock();

            if (Input.GetKeyDown(dodgeLeftKey) || Input.GetKeyDown(dodgeLeftAltKey)) RaiseDodge(DodgeDirection.Left);
            if (Input.GetKeyDown(dodgeRightKey) || Input.GetKeyDown(dodgeRightAltKey)) RaiseDodge(DodgeDirection.Right);
            if (Input.GetKeyDown(specialKey)) RaiseSpecial();
        }

        // ------------------------------------------------------------------ İşaretçi

        private void HandleMouse()
        {
            Vector2 pos = Input.mousePosition;

            if (Input.GetMouseButtonDown(0))
            {
                if (!IsOverUI(pos)) BeginSwipe(MouseId, pos);
                return;
            }

            if (!_tracking || _pointerId != MouseId) return;

            if (Input.GetMouseButton(0))
            {
                Evaluate(pos, false);
            }
            else
            {
                Evaluate(pos, true);
                _tracking = false;
            }
        }

        private void HandleTouches()
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);

                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        // Aynı anda tek swipe parmağı izlenir; butonlara basan parmaklar UI'a aittir.
                        if (!_tracking && !IsOverUI(touch.position)) BeginSwipe(touch.fingerId, touch.position);
                        break;

                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (_tracking && _pointerId == touch.fingerId) Evaluate(touch.position, false);
                        break;

                    case TouchPhase.Ended:
                        if (_tracking && _pointerId == touch.fingerId)
                        {
                            Evaluate(touch.position, true);
                            _tracking = false;
                        }
                        break;

                    case TouchPhase.Canceled:
                        if (_tracking && _pointerId == touch.fingerId) _tracking = false;
                        break;
                }
            }
        }

        private void BeginSwipe(int pointerId, Vector2 pos)
        {
            _tracking = true;
            _fired = false;
            _pointerId = pointerId;
            _startPos = pos;
            _startTime = Time.unscaledTime;
        }

        /// <summary>Eşik aşıldığı anda (parmak kalkmadan) swipe üretir: daha düşük gecikme.</summary>
        private void Evaluate(Vector2 pos, bool released)
        {
            if (_fired) return;

            if (Time.unscaledTime - _startTime > maxSwipeTime)
            {
                // Yavaş sürükleme: başlangıcı yenile ki sonraki hızlı hareket temiz okunsun.
                if (!released)
                {
                    _startPos = pos;
                    _startTime = Time.unscaledTime;
                }
                return;
            }

            Vector2 delta = pos - _startPos;
            if (delta.magnitude < MinSwipePixels()) return;

            _fired = true;
            Swipe?.Invoke(DirectionUtil.FromVector(delta));
        }

        private float MinSwipePixels()
        {
            float byFraction = Mathf.Min(Screen.width, Screen.height) * minSwipeScreenFraction;
            float byDpi = Screen.dpi > 0f ? Screen.dpi * minSwipeInches : 0f;
            return Mathf.Max(byFraction, byDpi);
        }

        private bool IsOverUI(Vector2 screenPos)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;

            if (_pointerData == null) _pointerData = new PointerEventData(es);
            _pointerData.position = screenPos;
            _raycastResults.Clear();
            es.RaycastAll(_pointerData, _raycastResults);
            return _raycastResults.Count > 0;
        }

        // ------------------------------------------------------------------ Ekran butonları

        public void SetUIBlock(bool held)
        {
            if (!_inputEnabled) return;
            _uiBlock = held;
            RefreshBlock();
        }

        public void UIDodgeLeft() { RaiseDodge(DodgeDirection.Left); }
        public void UIDodgeRight() { RaiseDodge(DodgeDirection.Right); }
        public void UISpecial() { RaiseSpecial(); }

        // ------------------------------------------------------------------ Yardımcılar

        private void RefreshBlock()
        {
            bool held = _keyBlock || _uiBlock;
            if (held == _blockHeld) return;
            _blockHeld = held;
            BlockChanged?.Invoke(held);
        }

        private void RaiseDodge(DodgeDirection dir)
        {
            if (_inputEnabled) Dodge?.Invoke(dir);
        }

        private void RaiseSpecial()
        {
            if (_inputEnabled) Special?.Invoke();
        }
    }
}
