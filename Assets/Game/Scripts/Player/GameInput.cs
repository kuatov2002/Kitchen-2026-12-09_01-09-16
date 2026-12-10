using UnityEngine;
using UnityEngine.InputSystem;

namespace Kitchen
{
    /// <summary>All gameplay actions per the wiki controls table (Xbox gamepad + keyboard/mouse).
    /// Players, PlayMode tests and bots all go through these same actions.</summary>
    public class GameInput
    {
        public readonly InputActionMap map;
        public readonly InputAction move, menuDpad, jump, attack, special, roll, utensil1, utensil2, snack, interact, mapView, pause;

        public GameInput()
        {
            map = new InputActionMap("Gameplay");
            move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddBinding("<Gamepad>/leftStick");
            move.AddBinding("<Gamepad>/dpad");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            // the menu reads the d-pad on its own: inside "Move" a held stick outweighs it
            menuDpad = map.AddAction("MenuDpad", InputActionType.Value, "<Gamepad>/dpad", expectedControlLayout: "Vector2");
            jump = Button("Jump", "<Gamepad>/buttonSouth", "<Keyboard>/space");
            attack = Button("Attack", "<Gamepad>/buttonWest", "<Mouse>/leftButton");
            special = Button("Special", "<Gamepad>/buttonNorth", "<Mouse>/rightButton");
            roll = Button("Roll", "<Gamepad>/rightTrigger", "<Keyboard>/leftShift");
            roll.AddBinding("<Gamepad>/buttonEast");   // B dodges too while there is nothing to interact with: that is where players look for it
            utensil1 = Button("Utensil1", "<Gamepad>/leftShoulder", "<Keyboard>/q");
            utensil2 = Button("Utensil2", "<Gamepad>/rightShoulder", "<Keyboard>/r");
            snack = Button("Snack", "<Gamepad>/leftTrigger", "<Keyboard>/f");
            // where players who have not opened the controls look for food; LB and RB go to the utensils once there are any
            snack.AddBinding("<Gamepad>/dpad/up"); snack.AddBinding("<Gamepad>/leftShoulder"); snack.AddBinding("<Gamepad>/rightShoulder");
            interact = Button("Interact", "<Gamepad>/buttonEast", "<Keyboard>/e");
            mapView = Button("Map", "<Gamepad>/select", "<Keyboard>/tab");
            pause = Button("Pause", "<Gamepad>/start", "<Keyboard>/escape");
            map.Enable();
        }

        InputAction Button(string name, string pad, string kbm)
        {
            var a = map.AddAction(name, InputActionType.Button);
            a.AddBinding(pad);
            a.AddBinding(kbm);
            return a;
        }

        public Vector2 Move => move.ReadValue<Vector2>();

        public void Dispose() { map.Disable(); map.Dispose(); }
    }
}
