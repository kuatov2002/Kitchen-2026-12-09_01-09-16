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
        class Hint { public string id; public RectTransform rt; public Func<Vector2?> at; public Func<bool> still; public float born, gone = -1f; public CanvasGroup g; }

        readonly List<Hint> _on = new();
        int _counters, _snacks, _hurts; float _hurtT = -99f; bool _hooked;
        static Hints I;

        /// <summary>The game makes one (Game.Start): a reloaded scene gets its own.</summary>
        public static void Ensure() { if (!I) I = new GameObject("Hints").AddComponent<Hints>(); }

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
            if (tim.HurtCount > _hurts) { _hurts = tim.HurtCount; _hurtT = GameTime.RealNow; }
            if (tim.CounterCount > _counters) { _counters = tim.CounterCount; Done("answer"); }
            // the first wind-up that a roll would answer: Tim is in its way (shown while the wind-up lasts)
            bool InWay() => Combat.Enemies.Any(e => !e.dead && e.InWindup && e.fx.outline > 0.5f && Mathf.Abs(e.body.pos.x - tim.body.pos.x) < 4f && Mathf.Abs(e.body.pos.y - tim.body.pos.y) < 2f);      // a wind-up drawn in magenta, close
            if (!Seen("roll") && InWay()) Show("roll", inp.roll, "hint.roll", OverTim, still: InWay, key: inp.roll.bindings.Any(b => b.effectivePath.Contains("buttonEast")) ? "B" : null);
            // the attack went through the roll and its maker is within the answer's reach: a blow now is the answer
            bool Answerable() => tim.CounterReady && Combat.Enemies.Any(e => !e.dead && Mathf.Abs(e.Center.x - tim.body.pos.x) < 4.2f && Mathf.Abs(e.body.pos.y - tim.body.pos.y) < 2f);
            if (!Seen("answer") && Answerable()) Show("answer", inp.attack, "hint.answer", OverTim, still: Answerable);
            // the first lost soup while a basket is full: over Tim, where the eyes are
            // the snack: for three seconds after a real loss, while a basket is full
            bool Hungry() => tim.hp < tim.MaxHp * 0.9f && tim.snacks > 0 && GameTime.RealNow - _hurtT < 3f;
            if (!Seen("snack") && Hungry() && tim.state != Player.State.Hurt) Show("snack", inp.snack, "hint.snack", OverTim, still: Hungry);
            for (int i = 0; i < 2; i++)
            {
                int slot = i;
                if (!Seen("gadget") && Game.Run.utensils[slot] != "") { Show("gadget", slot == 0 ? inp.utensil1 : inp.utensil2, "hint.gadget", OverTim); break; }
            }
            // a thing in reach and no fight: B takes it
            var focus = Kitchen.Place.I?.Focus;
            bool Item(Thing t) => t is Chest or GadgetStand or Morsel or Jar;      // "take" is said of a thing to take, not of a fire or a guest
            if (!Seen("take") && focus != null && Item(focus) && !Combat.Threat) Show("take", inp.interact, "hint.take", () => World(focus.pos + new Vector2(0f, 2.4f)));
            if (focus != null && inp.interact.WasPressedThisFrame()) Done("take");
            // the layout lives in the pause: shown a little while at the start of the first run
            if (!Seen("pause") && Game.Run.time > 2f && !Combat.Threat) { Show("pause", inp.pause, "hint.pause", () => new Vector2(640f, 470f), still: () => !Combat.Threat); if (Game.Run.time > 14f) Done("pause"); }
            if (inp.pause.WasPressedThisFrame()) Done("pause");
            // in the air over a beast: down and a blow
            bool Over() => !tim.Grounded && tim.body.vel.y < 1f && Combat.Enemies.Any(e => !e.dead && !e.asleep && Mathf.Abs(e.body.pos.x - tim.body.pos.x) < 1.4f && tim.body.pos.y - e.body.pos.y is > 1.6f and < 5f);      // a beast plainly under him, close
            if (!Seen("plop") && Over()) Show("plop", inp.attack, "hint.plop", OverTim, down: true, still: Over);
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
        void Show(string id, InputAction act, string word, Func<Vector2?> at, bool down = false, Func<bool> still = null, string key = null)
        {
            if (_on.Any(h => h.id == id && h.gone < 0f)) return;
            if (_shown.TryGetValue(id, out var was) && GameTime.RealNow < was.until) return;      // resting after its last showing: it neither shows nor pushes others away
            // one hint at a time, by what matters most: danger first, then the answer, the gadget, the plop, the snack, taking, the layout last
            if (_on.Any(h => h.gone < 0f && Rank(h.id) < Rank(id))) return;
            foreach (var o in _on) if (o.gone < 0f) o.gone = GameTime.RealNow;
            var root = Ui.Root; if (!root) return;
            bool keys = Keys;
            var box = Ui.Box(root, "hint_" + id, Vector2.zero, new Vector2(10f, 10f));
            var g = box.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f; g.blocksRaycasts = false;
            float size = 54f, x = 0f;
            var parts = new List<(string key, bool pad)>();
            if (down) parts.Add((keys ? KeyOfDown() : "down", true));
            parts.Add((key != null && !keys ? key : PadIcons.KeyOf(act, keys), true));      // the roll is shown on B, the button that also takes: one button to learn
            float total = parts.Count * (size + 6f) + Mathf.Max(120f, Loc.T(word).Length * 19f);
            var back = Ui.Img(box, Content.Spr("ui_map_room"), Vector2.zero, new Vector2(total + 24f, size + 18f), new Color(0.12f, 0.07f, 0.13f, 0.82f), keep: false);
            back.raycastTarget = false;
            x = -total * 0.5f + size * 0.5f;
            foreach (var (k, _) in parts) x += PadIcons.Draw(box, k, new Vector2(x, 0f), size, keys) + 6f;
            string text = Loc.T(word); float tw = Mathf.Max(120f, text.Length * 19f);
            var t = Ui.Text(box, text, new Vector2(x - size * 0.5f + tw * 0.5f, 0f), new Vector2(tw, size), 30, Ui.Cream, TextAnchor.MiddleLeft, true);
            t.raycastTarget = false;
            var h = new Hint { id = id, rt = box, at = at, still = still, born = GameTime.RealNow, g = g };
            _on.Add(h);
            Put(h);
        }

        static string KeyOfDown() => "S";
        static int Rank(string id) => id switch { "roll" => 0, "answer" => 1, "gadget" => 2, "plop" => 3, "snack" => 4, "take" => 5, _ => 9 };

        static void Put(Hint h)
        {
            var p = h.at();
            if (p.HasValue && Ui.Root is RectTransform root) { var half = root.rect.size * 0.5f - new Vector2(200f, 60f); p = new Vector2(Mathf.Clamp(p.Value.x, -half.x, half.x), Mathf.Clamp(p.Value.y, -half.y, half.y)); }      // never off the edge of the screen
            if (p.HasValue) h.rt.anchoredPosition = p.Value; h.rt.gameObject.SetActive(p.HasValue);
        }

        void Tick()
        {
            for (int i = _on.Count - 1; i >= 0; i--)
            {
                var h = _on[i];
                if (!h.rt) { _on.RemoveAt(i); continue; }
                Put(h);
                if (h.gone < 0f && GameTime.RealNow - h.born > 6f) Expire(h);      // shown long enough without the action
                else if (h.gone < 0f && h.still != null && GameTime.RealNow - h.born > (h.id == "plop" ? 0.15f : 0.7f) && !h.still()) Pass(h);      // the plop goes with the landing      // its moment is over: it may come back the next time      // shown long enough without the action: it goes, and may come back when needed again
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

        readonly Dictionary<string, (int times, float until)> _shown = new();
        void Expire(Hint h)
        {
            h.gone = GameTime.RealNow;
            _shown.TryGetValue(h.id, out var s); s.times++; s.until = GameTime.RealNow + 10f; _shown[h.id] = s;
            if (s.times >= 3 && Game.Run != null && Game.Meta.runs <= 1) Game.Meta.SetFlag("hint:" + h.id);      // three times unused: enough
        }

        void Pass(Hint h)
        {
            h.gone = GameTime.RealNow; _shown.TryGetValue(h.id, out var s); s.times++; s.until = GameTime.RealNow + 1.5f; _shown[h.id] = s;
            if (s.times >= 3 && Game.Run != null && Game.Meta.runs <= 1) Game.Meta.SetFlag("hint:" + h.id);      // three showings unused: enough
        }

        void Hide() { foreach (var h in _on) if (h.gone < 0f && !Seen(h.id)) { if (h.rt) Destroy(h.rt.gameObject); h.rt = null; } }
        void Clear() { foreach (var h in _on) if (h.rt) Destroy(h.rt.gameObject); _on.Clear(); _hooked = false; }
    }
}
