using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kitchen
{
    /// <summary>A virtual Xbox-style gamepad. State goes through InputSystem.QueueStateEvent, i.e. the same path as
    /// a real pad: the game reads it next frame through its normal actions.</summary>
    public class VirtualPad
    {
        public readonly Gamepad pad;
        GamepadState _state;

        public VirtualPad()
        {
            pad = InputSystem.AddDevice<Gamepad>("BotPad");
        }

        public void Remove() { if (pad != null && pad.added) InputSystem.RemoveDevice(pad); }

        public Vector2 Stick { get => _state.leftStick; set => _state.leftStick = value; }

        public void Set(GamepadButton b, bool down)
        {
            if (b == GamepadButton.RightTrigger) { _state.rightTrigger = down ? 1f : 0f; return; }
            if (b == GamepadButton.LeftTrigger) { _state.leftTrigger = down ? 1f : 0f; return; }
            _state = _state.WithButton(b, down);
        }

        public bool Get(GamepadButton b)
        {
            if (b == GamepadButton.RightTrigger) return _state.rightTrigger > 0.5f;
            if (b == GamepadButton.LeftTrigger) return _state.leftTrigger > 0.5f;
            return (_state.buttons & (1u << (int)b)) != 0;
        }

        public void Clear() { _state = new GamepadState(); }

        public void Push() { if (pad != null && pad.added) InputSystem.QueueStateEvent(pad, _state); }
    }
}
