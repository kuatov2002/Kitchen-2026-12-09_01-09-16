using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>The quiet teaching of the first run: the first time an action is needed, its button and one word appear beside
    /// what it is about (the snack basket, the gadget slot, Tim, the thing in reach). No windows, no pauses. A hint leaves
    /// after the first use, never comes back, and none appear after the first run; the settings switch them off.</summary>
    public class Hints : MonoBehaviour
    {
        class Hint { public string id; public RectTransform rt; public Func<Vector2?> at; public float born, gone = -1f; public CanvasGroup g; }

        readonly List<Hint> _on = new();
        int _counters, _snacks; bool _hooked;
        static Hints I;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn() { if (Game.I && !I) I = new GameObject("Hints").AddComponent<Hints>(); }

        static bool Active => GameSettings.Hints && Game.Run != null && Game.Meta != null && Game.Meta.runs <= 1 && Game.I.Where == "biome";
        static bool Seen(string id) => Game.Meta.Flag("hint:" + id);
        static bool Keys => Keyboard.current != null && (Gamepad.current == null || Keyboard.current.lastUpdateTime > Gamepad.current.lastUpdateTime);

        void Update()
        {
            var tim = Combat.Player;
            if (!tim || Game.Meta == null) { Clear(); return; }
            if (!_hooked) { _hooked = true; tim.OnEvent += OnTim; }
            if (!Active || Modal.Any) { Hide(); }
            else Watch(tim);
            Tick();
        }

        void OnTim(string e)
        {
            switch (e)
            {
                case "roll": Done("roll"); break;
                case "snack_start": Done("snack"); break;
                case "gadget": Done("gadget"); break;
                case "plop": Done("plop"); break;
            }
        }

        // ------------------------------------------------------------------ when each one is first needed
        void Watch(Player tim)
        {
            var inp = tim.input;
            if (tim.CounterCount > _counters) { _counters = tim.CounterCount; Done("answer"); }
            // the first wind-up that a roll would answer: Tim is in its way
            if (!Seen("roll") && Combat.Enemies.Any(e => !e.dead && e.InWindup && Mathf.Abs(e.body.pos.x - tim.body.pos.x) < 4f && Mathf.Abs(e.body.pos.y - tim.body.pos.y) < 2f))
                Show("roll", inp.roll, "hint.roll", OverTim);
            // the attack went through the roll: a blow now is the answer
            if (!Seen("answer") && tim.CounterReady) Show("answer", inp.attack, "hint.answer", OverTim);
            // the first lost soup while a basket is full
            if (!Seen("snack") && tim.hp < tim.MaxHp - 12f && tim.snacks > 0) Show("snack", inp.snack, "hint.snack", () => AtHud(h => h.baskets.Length > 0 ? h.baskets[0].rectTransform : null, new Vector2(150f, 0f)));
            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                if (!Seen("gadget") && Game.Run.utensils[slot] != "") { Show("gadget", slot == 0 ? inp.utensil1 : inp.utensil2, "hint.gadget", () => AtHud(h => h.gadgets.Length > slot ? (RectTransform)h.gadgets[slot].transform : null, new Vector2(0f, 110f))); break; }
            }
            // a thing in reach and no fight: B takes it
            var focus = Kitchen.Place.I?.Focus;
            if (!Seen("take") && focus != null && !Combat.Threat) Show("take", inp.interact, "hint.take", () => World(focus.pos + new Vector2(0f, 2.4f)));
            if (focus != null && inp.interact.WasPressedThisFrame()) Done("take");
            // the layout lives in the pause: shown a little while at the start of the first run
            if (!Seen("pause") && Game.Run.time > 2f) { Show("pause", inp.pause, "hint.pause", () => new Vector2(640f, 470f)); if (Game.Run.time > 14f) Done("pause"); }
            if (inp.pause.WasPressedThisFrame()) Done("pause");
            // in the air over a beast: down and a blow
            if (!Seen("plop") && !tim.Grounded && Combat.Enemies.Any(e => !e.dead && Mathf.Abs(e.body.pos.x - tim.body.pos.x) < 1.6f && tim.body.pos.y - e.body.pos.y > 1.6f))
                Show("plop", inp.attack, "hint.plop", OverTim, down: true);
        }

        Vector2? OverTim() { var t = Combat.Player; return t ? World(t.body.pos + new Vector2(0f, 2.5f)) : null; }

        static Vector2? World(Vector2 p)
        {
            var cam = Camera.main; var root = Ui.Root as RectTransform; if (!cam || !root) return null;
            var canvas = root.GetComponent<Canvas>();
            var sp = cam.WorldToScreenPoint(p);
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null, out var local) ? local : null;
        }

        static Vector2? AtHud(Func<Hud, RectTransform> pick, Vector2 off)
        {
            var h = Kitchen.Hud.I; var root = Ui.Root as RectTransform; if (!h || !root) return null;
            var rt = pick(h); if (!rt || !rt.gameObject.activeInHierarchy) return null;
            return (Vector2)root.InverseTransformPoint(rt.position) + off;
        }

        // ------------------------------------------------------------------ drawing
        void Show(string id, InputAction act, string word, Func<Vector2?> at, bool down = false)
        {
            if (_on.Any(h => h.id == id && h.gone < 0f)) return;
            var root = Ui.Root; if (!root) return;
            bool keys = Keys;
            var box = Ui.Box(root, "hint_" + id, Vector2.zero, new Vector2(10f, 10f));
            var g = box.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f; g.blocksRaycasts = false;
            float size = 54f, x = 0f;
            var parts = new List<(string key, bool pad)>();
            if (down) parts.Add((keys ? KeyOfDown() : "down", true));
            parts.Add((PadIcons.KeyOf(act, keys), true));
            float total = parts.Count * (size + 6f) + Mathf.Max(120f, Loc.T(word).Length * 19f);
            var back = Ui.Img(box, Content.Spr("ui_map_room"), Vector2.zero, new Vector2(total + 24f, size + 18f), new Color(0.12f, 0.07f, 0.13f, 0.82f), keep: false);
            back.raycastTarget = false;
            x = -total * 0.5f + size * 0.5f;
            foreach (var (key, _) in parts) x += PadIcons.Draw(box, key, new Vector2(x, 0f), size, keys) + 6f;
            string text = Loc.T(word); float tw = Mathf.Max(120f, text.Length * 19f);
            var t = Ui.Text(box, text, new Vector2(x - size * 0.5f + tw * 0.5f, 0f), new Vector2(tw, size), 30, Ui.Cream, TextAnchor.MiddleLeft, true);
            t.raycastTarget = false;
            var h = new Hint { id = id, rt = box, at = at, born = GameTime.RealNow, g = g };
            _on.Add(h);
            Put(h);
        }

        static string KeyOfDown() => "S";

        static void Put(Hint h) { var p = h.at(); if (p.HasValue) h.rt.anchoredPosition = p.Value; h.rt.gameObject.SetActive(p.HasValue); }

        void Tick()
        {
            for (int i = _on.Count - 1; i >= 0; i--)
            {
                var h = _on[i];
                if (!h.rt) { _on.RemoveAt(i); continue; }
                Put(h);
                float a = h.gone >= 0f ? 1f - (GameTime.RealNow - h.gone) / 0.25f : Mathf.Clamp01((GameTime.RealNow - h.born) / 0.2f);
                h.g.alpha = a;
                if (h.gone >= 0f && a <= 0f) { Destroy(h.rt.gameObject); _on.RemoveAt(i); }
            }
        }

        static void Done(string id)
        {
            if (Game.Meta == null) return;
            if (Game.Run != null && Game.Meta.runs <= 1) Game.Meta.SetFlag("hint:" + id);
            if (!I) return;
            foreach (var h in I._on) if (h.id == id && h.gone < 0f) h.gone = GameTime.RealNow;
        }

        void Hide() { foreach (var h in _on) if (h.gone < 0f && !Seen(h.id)) { if (h.rt) Destroy(h.rt.gameObject); h.rt = null; } }
        void Clear() { foreach (var h in _on) if (h.rt) Destroy(h.rt.gameObject); _on.Clear(); _hooked = false; }
    }
}
