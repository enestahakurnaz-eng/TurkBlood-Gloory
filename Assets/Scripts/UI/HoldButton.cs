using SwordDuel.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SwordDuel.UI
{
    /// <summary>
    /// Dokunmatik ekran butonu. Basma anında tetiklenir (Button.onClick gibi
    /// bırakmayı beklemez), blok için basılı tutmayı destekler.
    /// Raycast Target açık bir Graphic üzerinde olmalıdır.
    /// </summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public enum Action
        {
            Block,
            DodgeLeft,
            DodgeRight,
            Special
        }

        [SerializeField] private Action action = Action.Block;
        [SerializeField] private float pressedScale = 0.9f;

        private Vector3 _baseScale;
        private bool _pressed;

        private void Awake()
        {
            _baseScale = transform.localScale;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            InputManager input = InputManager.Instance;
            if (input == null) return;

            _pressed = true;
            transform.localScale = _baseScale * pressedScale;

            switch (action)
            {
                case Action.Block: input.SetUIBlock(true); break;
                case Action.DodgeLeft: input.UIDodgeLeft(); break;
                case Action.DodgeRight: input.UIDodgeRight(); break;
                case Action.Special: input.UISpecial(); break;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void Release()
        {
            if (!_pressed) return;
            _pressed = false;
            transform.localScale = _baseScale;

            if (action == Action.Block && InputManager.Instance != null)
                InputManager.Instance.SetUIBlock(false);
        }
    }
}
