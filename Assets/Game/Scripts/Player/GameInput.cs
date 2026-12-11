using UnityEngine;
using UnityEngine.InputSystem;

namespace Kitchen
{
    /// <summary>All gameplay actions per the wiki controls table (Xbox gamepad + keyboard/mouse).
    /// Players, PlayMode tests and bots all go through these same actions.</summary>
    public class GameInput
    {
        public readonly InputActionMap map;
        public readonly InputAction move, menuDpad, jump, attack, special, roll, utensil1, utensil2, snack, interact, mapView, pause, yes, no;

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
            snack.AddBinding("<Gamepad>/dpad/up");   // where players who have not opened the controls look for food (LB and RB too, while their slots are empty: Player.ReadInput)
            interact = Button("Interact", "<Gamepad>/buttonEast", "<Keyboard>/e");
            mapView = Button("Map", "<Gamepad>/select", "<Keyboard>/tab");
            pause = Button("Pause", "<Gamepad>/start", "<Keyboard>/escape");
            // menus answer to the same buttons whatever the fight's buttons were changed to
            yes = Button("Yes", "<Gamepad>/buttonSouth", "<Keyboard>/space"); yes.AddBinding("<Keyboard>/enter");
            no = Button("No", "<Gamepad>/buttonEast", "<Keyboard>/e"); no.AddBinding("<Keyboard>/backspace");
            LoadBindings();
            map.Enable();
        }

        // ------------------------------------------------------------------ rebinding
        const string Key = "k.bindings";
        static string _session;      // the stand and the tests keep rebinds only while the game runs

        /// <summary>Index of the action's main gamepad binding.</summary>
        public static int PadBinding(InputAction a) { for (int i = 0; i < a.bindings.Count; i++) if (a.bindings[i].path.StartsWith("<Gamepad>")) return i; return 0; }
        public static int KeyBinding(InputAction a) { for (int i = 0; i < a.bindings.Count; i++) if (!a.bindings[i].path.StartsWith("<Gamepad>")) return i; return 0; }

        InputAction[] Rebindable => new[] { jump, attack, special, roll, utensil1, utensil2, snack, interact, mapView };

        /// <summary>After a rebind: the action that sat on this button gets the button that was given up. Rolling and using things may share one.</summary>
        public void Swap(InputAction a, bool keys = false)
        {
            int Of(InputAction x) => keys ? KeyBinding(x) : PadBinding(x);
            string Tag(InputAction x) => x.name + (keys ? "/k" : "");
            int i = Of(a); string now = a.bindings[i].effectivePath;
            if (!Last.TryGetValue(Tag(a), out string was)) was = a.bindings[i].path;
            foreach (var o in Rebindable)
            {
                if (o == a || a == interact && o == roll || a == roll && o == interact) continue;
                int k = Of(o);
                if (o.bindings[k].effectivePath == now) { o.ApplyBindingOverride(k, was); Last[Tag(o)] = was; }
                for (int n = 0; n < o.bindings.Count; n++) if (n != k && o.bindings[n].effectivePath == now) o.ApplyBindingOverride(n, "");      // a spare button of another action gives way
            }
            Last[Tag(a)] = now;
        }
        readonly System.Collections.Generic.Dictionary<string, string> Last = new();

        public void SaveBindings() { _session = map.SaveBindingOverridesAsJson(); if (!BotHooks.Active) PlayerPrefs.SetString(Key, _session); }
        public void ResetBindings() { map.RemoveAllBindingOverrides(); Last.Clear(); SaveBindings(); }
        void LoadBindings()
        {
            string j = BotHooks.Active ? _session : PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(j)) return;
            map.LoadBindingOverridesFromJson(j);
            foreach (var a in Rebindable) { Last[a.name] = a.bindings[PadBinding(a)].effectivePath; Last[a.name + "/k"] = a.bindings[KeyBinding(a)].effectivePath; }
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
