using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace PrismPulse.Board
{
    /// <summary>Turns touches and the mouse into one pointer. Only the first finger counts until it is lifted.</summary>
    internal sealed class BoardInput
    {
        public const int NoPointer = -1;
        private const int MousePointer = 1000;

        private readonly BoardView _view;
        private readonly InputAction _press;
        private readonly InputAction _position;
        private int _pointer = NoPointer;
        private bool _enabled;

        public BoardInput(BoardView view)
        {
            _view = view;
            _press = new InputAction("Board press", InputActionType.Button, "<Mouse>/leftButton");
            _position = new InputAction("Board pointer", InputActionType.Value, "<Mouse>/position");
            _press.started += OnMouseDown;
            _press.canceled += OnMouseUp;
            _position.performed += OnMouseMove;
        }

        public void Enable()
        {
            if (_enabled) return;
            _enabled = true;
            EnhancedTouchSupport.Enable();
            Touch.onFingerDown += OnFingerDown;
            Touch.onFingerMove += OnFingerMove;
            Touch.onFingerUp += OnFingerUp;
            _press.Enable();
            _position.Enable();
        }

        public void Disable()
        {
            if (!_enabled) return;
            _enabled = false;
            Cancel();
            Touch.onFingerDown -= OnFingerDown;
            Touch.onFingerMove -= OnFingerMove;
            Touch.onFingerUp -= OnFingerUp;
            EnhancedTouchSupport.Disable();
            _press.Disable();
            _position.Disable();
        }

        /// <summary>Drop whatever is going on, as if the touch never happened.</summary>
        public void Cancel()
        {
            if (_pointer == NoPointer) return;
            _pointer = NoPointer;
            _view.PointerCancel();
        }

        private void Down(int id, Vector2 at, bool touch)
        {
            if (_pointer != NoPointer) return;
            if (_view.PointerDown(at, touch)) _pointer = id;
        }

        private void OnFingerDown(Finger finger) => Down(finger.index, finger.screenPosition, true);

        private void OnFingerMove(Finger finger)
        {
            if (finger.index == _pointer) _view.PointerMove(finger.screenPosition);
        }

        private void OnFingerUp(Finger finger)
        {
            if (finger.index != _pointer) return;
            if (finger.lastTouch.phase == UnityEngine.InputSystem.TouchPhase.Canceled) { Cancel(); return; }
            _pointer = NoPointer;
            _view.PointerUp(finger.lastTouch.screenPosition);
        }

        private void OnMouseDown(InputAction.CallbackContext _) => Down(MousePointer, Mouse.current.position.ReadValue(), false);

        private void OnMouseMove(InputAction.CallbackContext context)
        {
            if (_pointer == MousePointer) _view.PointerMove(context.ReadValue<Vector2>());
        }

        private void OnMouseUp(InputAction.CallbackContext _)
        {
            if (_pointer != MousePointer) return;
            _pointer = NoPointer;
            _view.PointerUp(Mouse.current.position.ReadValue());
        }

        public void Dispose()
        {
            Disable();
            _press.Dispose();
            _position.Dispose();
        }
    }
}
