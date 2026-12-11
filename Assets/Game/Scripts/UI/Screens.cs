using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>The choice of a dish (wiki art/hud, design/campfires): three cards over the darkened level, under them the round
    /// buttons - a jar of spice (other cards), a pot (a second helping of a dish already cooked), a hand over the fire (rest).</summary>
    public class CampfireScreen : Modal
    {
        public Func<List<RunDish>> roll;         // a fresh offer
        public List<RunDish> offer;
        public bool free, gift;                  // the first fire of a run is free; a gift has no buttons and no price
        public Action<RunDish> take;
        public Action rest, left;
        public Func<bool> spice;                 // pays for a reroll
        public bool full;                        // nothing to heal: the hand over the fire refuses
        RunSave Run => Game.Run;

        class Card { public RectTransform rt; public RunDish dish; }
        readonly List<Card> _cards = new();
        readonly List<(Image img, string id)> _buttons = new();
        RectTransform _cardRoot, _buttonRoot, _top;
        int _sel, _row; Text _line; bool _second;        // picking a dish for the second helping

        protected override void Build()
        {
            Dim(0.62f);
            _top = Ui.Box(root, "top", Vector2.zero, Vector2.zero);
            _cardRoot = Ui.Box(root, "cards", new Vector2(0f, 95f), Vector2.zero);
            _buttonRoot = Ui.Box(root, "buttons", new Vector2(0f, -385f), Vector2.zero);
            _line = Ui.Text(root, "", new Vector2(0f, -485f), new Vector2(1300f, 60f), 32, Ui.Cream, TextAnchor.MiddleCenter, true);
            _sel = 1;
            Draw();
            Sfx.I?.Play("fire_open", 0.8f, 1f, 0f);
        }

        int Price(bool second) => free || gift ? 0 : second ? Cookbook.SecondPrice : Cookbook.DishPrice;
        bool CanSecond => !gift && !Stars.On("no_seconds") && Run.dishes.Any(d => d.level < Cookbook.MaxLevel);

        void Draw()
        {
            Ui.Clear(_cardRoot); Ui.Clear(_buttonRoot); Ui.Clear(_top); _cards.Clear(); _buttons.Clear();
            if (!gift) { Ui.Tally(_top, "provision", Run.provision.ToString(), new Vector2(-90f, 490f), 60f); Ui.Tally(_top, "spice", Run.spice.ToString(), new Vector2(90f, 490f), 60f); }
            var list = _second ? Run.dishes.Where(d => d.level < Cookbook.MaxLevel).Take(5).ToList() : offer;
            float w = list.Count > 3 ? 320f : 380f, gap = list.Count > 3 ? 16f : 40f;
            for (int i = 0; i < list.Count; i++)
            {
                var shown = _second ? new RunDish { id = list[i].id, rarity = list[i].rarity, level = list[i].level + 1 } : list[i];
                var c = DrawCard(_cardRoot, shown, new Vector2((i - (list.Count - 1) * 0.5f) * (w + gap), 0f), w, Price(_second), _second ? list[i].level : 0, Run);
                _cards.Add(new Card { rt = c, dish = list[i] });
            }
            if (!gift)
            {
                var ids = new List<string>();
                if (!_second && spice != null) ids.Add("spice");
                if (CanSecond || _second) ids.Add("second");
                if (!_second) ids.Add("rest");
                for (int i = 0; i < ids.Count; i++)
                {
                    var b = Ui.Img(_buttonRoot, Content.Spr("ui_round"), new Vector2((i - (ids.Count - 1) * 0.5f) * 170f, 0f), new Vector2(130f, 130f));
                    string icon = ids[i] == "spice" ? "spice" : ids[i] == "rest" ? "icon_rest" : _second ? "icon_cards" : "icon_second";
                    Ui.Img(b.transform, Content.Spr(icon), Vector2.zero, new Vector2(84f, 84f), ids[i] == "spice" && Run.spice <= 0 ? new Color(1f, 1f, 1f, 0.4f) : null);
                    // what it costs, under the button like under a card
                    int cost = ids[i] == "spice" ? 1 : ids[i] == "second" && !_second ? Price(true) : 0;
                    if (cost > 0) { bool ok = (ids[i] == "spice" ? Run.spice : Run.provision) >= cost; Ui.Img(b.transform, Content.Spr(ids[i] == "spice" ? "spice" : "provision"), new Vector2(38f, -54f), new Vector2(34f, 34f)); Ui.Text(b.transform, cost.ToString(), new Vector2(72f, -54f), new Vector2(50f, 40f), 26, ok ? Ui.Cream : new Color(0.95f, 0.5f, 0.42f), TextAnchor.MiddleLeft, true); }
                    _buttons.Add((b, ids[i]));
                }
            }
            _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, (_row == 0 ? _cards.Count : _buttons.Count) - 1));
            Paint();
        }

        /// <summary>One card: the cuisine's frame and sign, the picture, the name, one line of effect, the price.</summary>
        public static RectTransform DrawCard(Transform parent, RunDish dish, Vector2 pos, float w, int price, int from, RunSave run)
        {
            var d = Content.Dish(dish.id);
            float h = w * 1.5f;
            var frame = Ui.Panel(parent, "ui_card", pos, new Vector2(w, h), Ui.CuisineColor[(int)d.cuisine]);
            if (d.fusion) { var half = Ui.Panel(frame.transform, "ui_card_half", Vector2.zero, new Vector2(w, h), Ui.CuisineColor[(int)d.second]); half.rectTransform.localScale = Vector3.one; }
            Ui.Panel(frame.transform, "ui_paper", new Vector2(0f, -6f), new Vector2(w - 44f, h - 56f));
            // rarity: a fresh dish has one sprig on the frame, a masterpiece two and a golden plate
            if (dish.rarity == 2) Ui.Img(frame.transform, Content.Spr("ui_shine"), new Vector2(0f, h * 0.17f), new Vector2(w * 0.86f, w * 0.86f));
            Ui.Img(frame.transform, d.icon, new Vector2(0f, h * 0.17f), new Vector2(w * 0.66f, w * 0.66f));
            var sign = Ui.Img(frame.transform, Content.Spr("ui_badge"), new Vector2(0f, h * 0.5f - 10f), new Vector2(w * 0.36f, w * 0.28f), Ui.CuisineColor[(int)d.cuisine]);
            Ui.Img(sign.transform, Content.Spr("ui_badge"), Vector2.zero, new Vector2(w * 0.29f, w * 0.215f));      // a cream middle: the pepper must not sink into its own red
            if (d.fusion)
            {
                Ui.Img(sign.transform, Content.Spr(Ui.CuisineIcon[(int)d.cuisine]), new Vector2(-w * 0.065f, 0f), new Vector2(w * 0.13f, w * 0.13f));
                Ui.Img(sign.transform, Content.Spr(Ui.CuisineIcon[(int)d.second]), new Vector2(w * 0.065f, 0f), new Vector2(w * 0.13f, w * 0.13f));
            }
            else Ui.Img(sign.transform, Content.Spr(Ui.CuisineIcon[(int)d.cuisine]), Vector2.zero, new Vector2(w * 0.17f, w * 0.17f));
            for (int i = 0; i < dish.rarity; i++) Ui.Img(frame.transform, Content.Spr("sprig"), new Vector2(w * 0.5f - 46f - i * 34f, h * 0.5f - 60f), new Vector2(44f, 44f));
            Ui.Fit(Ui.Text(frame.transform, d.Name, new Vector2(0f, -h * 0.075f), new Vector2(w - 80f, h * 0.09f), w > 360f ? 30 : w > 300f ? 25 : 20, Ui.Ink));
            Ui.Fit(Ui.Text(frame.transform, Cookbook.Describe(d, dish.rarity, dish.level), new Vector2(0f, -h * 0.225f), new Vector2(w - 92f, h * 0.205f), w > 360f ? 24 : w > 300f ? 22 : 19, Ui.Ink));
            string slot = d.slot == DishSlot.Special ? Loc.T("slot.Special." + (Combat.Player && Combat.Player.weapon ? Combat.Player.weapon.id : "pan")) : Loc.T("slot." + d.slot);
            var old = from == 0 ? Cookbook.InSlot(run, d.slot, Content.I.dishes) : null;
            if (old != null) slot += " · " + Loc.T("card.replaces", old.Name);
            else if (from > 0) slot += " · " + Loc.T("card.level", from, from + 1);
            Ui.Fit(Ui.Text(frame.transform, slot, new Vector2(0f, -h * 0.5f + h * 0.125f), new Vector2(w - 96f, h * 0.08f), 21, new Color(0.55f, 0.33f, 0.24f)));
            if (price > 0)
            {
                bool ok = run.provision >= price;
                Ui.Img(frame.transform, Content.Spr("provision"), new Vector2(-26f, -h * 0.5f - 34f), new Vector2(52f, 52f));
                Ui.Text(frame.transform, price.ToString(), new Vector2(44f, -h * 0.5f - 34f), new Vector2(90f, 60f), 38, ok ? Ui.Cream : new Color(0.95f, 0.5f, 0.42f), TextAnchor.MiddleLeft, true);
            }
            return frame.rectTransform;
        }

        void Paint()
        {
            for (int i = 0; i < _cards.Count; i++) { bool on = _row == 0 && i == _sel; _cards[i].rt.localScale = Vector3.one * (on ? 1.06f : 0.94f); _cards[i].rt.anchoredPosition = new Vector2(_cards[i].rt.anchoredPosition.x, on ? 12f : 0f); }
            for (int i = 0; i < _buttons.Count; i++) { bool on = _row == 1 && i == _sel; _buttons[i].img.rectTransform.localScale = Vector3.one * (on ? 1.2f : 0.92f); _buttons[i].img.color = on ? Color.white : new Color(0.8f, 0.76f, 0.74f); }
            _line.text = _row == 0 ? "" : Loc.T(_buttons[_sel].id switch { "spice" => Run.spice > 0 ? "fire.spice" : "fire.nospice", "rest" => full ? "fire.rest.full" : "fire.rest", _ => _second ? "fire.back" : "fire.second" });
        }

        protected override void OnInput()
        {
            var s = Step();
            if (s.x != 0)
            {
                int n = _row == 0 ? _cards.Count : _buttons.Count, to = Mathf.Clamp(_sel + s.x, 0, Mathf.Max(0, n - 1));
                if (to != _sel) { _sel = to; Tick(); Paint(); }
            }
            else if (s.y < 0 && _row == 0 && _buttons.Count > 0) { _row = 1; _sel = _buttons.Count / 2; Tick(); Paint(); }
            else if (s.y > 0 && _row == 1) { _row = 0; _sel = Mathf.Min(1, _cards.Count - 1); Tick(); Paint(); }
            if (No || Inp.pause.WasPressedThisFrame())
            {
                if (_second) { _second = false; _row = 0; Draw(); Tick(); return; }
                if (gift) { Open<AskScreen>(a => { a.icon = "icon_cards"; a.text = Loc.T("ask.gift"); a.answers.Add((Loc.T("ask.gift.stay"), null)); a.answers.Add((Loc.T("ask.gift.go"), () => Close())); a.safe = 0; }); return; }
                Close(); left?.Invoke(); return;
            }
            if (!Yes) return;
            if (_row == 1) { Button(_buttons[_sel].id); return; }
            if (_cards.Count == 0) return;
            int price = Price(_second);
            if (Run.provision < price) { Refuse(); Shake(_cards[_sel].rt); return; }
            Run.provision -= price;
            var dish = _cards[_sel].dish;
            if (_second) { dish.level++; Telemetry.Log("second", dish.id, dish.level.ToString()); }
            else Telemetry.Log("dish", dish.id, string.Join(",", offer.Select(o => o.id + o.rarity)));
            Close(false);
            take?.Invoke(_second ? null : dish);
        }

        void Button(string id)
        {
            switch (id)
            {
                case "spice":
                    if (spice == null || !spice()) { Refuse(); Shake(_buttons[_sel].img.rectTransform); return; }
                    offer = roll(); _row = 0; _sel = 1; Sfx.I?.Play("spice_shake", 0.8f, 1f, 0f); Draw(); break;
                case "second": _second = !_second; _row = 0; _sel = 0; Click(); Draw(); break;
                case "rest": if (full) { Refuse(); break; } Close(false); rest?.Invoke(); break;
            }
        }

        RectTransform _shaking; float _shakeT; Vector2 _shakeAt;
        void Shake(RectTransform rt) { if (_shaking) _shaking.anchoredPosition = _shakeAt; _shaking = rt; _shakeAt = rt.anchoredPosition; _shakeT = 0.25f; }
        protected override void OnFrame()
        {
            if (!_shaking) return;
            _shakeT -= GameTime.RealDelta;
            _shaking.anchoredPosition = _shakeAt + new Vector2(_shakeT > 0f ? Mathf.Sin(_shakeT * 80f) * 14f * _shakeT * 4f : 0f, 0f);
            if (_shakeT <= 0f) _shaking = null;
        }
    }

    /// <summary>The map of the biome: rooms Tim has seen, what is in them, where he is. Opened with View, closed with View or B.</summary>
    public class MapScreen : Modal
    {
        Image _me; float _t;
        protected override void Build()
        {
            Dim(0.82f);
            var l = Level.I; if (!l) return;
            var seen = l.rooms.Where(r => l.Run.seen.Contains(r.node.id)).ToList();
            var hint = l.rooms.Where(r => !seen.Contains(r) && !r.node.hidden && seen.Any(s => s.node == r.node.parent || s.node.parent == r.node)).ToList();
            float x0 = seen.Concat(hint).Min(r => r.rect.xMin), x1 = seen.Concat(hint).Max(r => r.rect.xMax), y0 = seen.Concat(hint).Min(r => r.rect.yMin), y1 = seen.Concat(hint).Max(r => r.rect.yMax);
            float k = Mathf.Min(1560f / (x1 - x0), 760f / (y1 - y0), 14f);
            Vector2 At(Vector2 w) => new((w.x - (x0 + x1) * 0.5f) * k, (w.y - (y0 + y1) * 0.5f) * k);
            void Room(Level.Room r, bool known)
            {
                var p = Ui.Panel(root, "ui_map_room", At(r.rect.center), new Vector2(r.rect.width * k - 4f, r.rect.height * k - 4f), known ? (r == l.Current ? new Color(0.86f, 0.62f, 0.4f) : new Color(0.62f, 0.45f, 0.4f)) : new Color(0.3f, 0.22f, 0.32f, 0.9f));
                string icon = !known ? "" : r.node.type switch
                {
                    RoomType.Campfire => "icon_fire", RoomType.Shop => "coin", RoomType.Exit => "icon_exit", RoomType.Treasure => "chest", RoomType.Secret => "chest", RoomType.Timed => "pie_hot",
                    RoomType.Cursed => "chest_spoiled", RoomType.Arena => r.cleared ? "" : "icon_swords", _ => ""
                };
                if (icon != "") Ui.Img(p.transform, Content.Spr(icon), Vector2.zero, Vector2.one * Mathf.Min(64f, r.rect.height * k * 0.6f));
            }
            foreach (var r in hint) Room(r, false);
            foreach (var r in seen) Room(r, true);
            foreach (var r in seen)
                foreach (var (d, to) in r.node.doors)
                {
                    if (to.hidden && to.parent == r.node && !l.Run.seen.Contains(to.id)) continue;
                    var h = Level.DoorWorld(r.node, d);
                    Ui.Img(root, null, At(h.center), new Vector2(Mathf.Max(8f, h.width * k), Mathf.Max(8f, h.height * k)), new Color(0.86f, 0.62f, 0.4f), false);
                }
            _me = Ui.Img(root, Content.Spr("icon_tim"), At(Combat.Player.Center), new Vector2(64f, 64f));
            Sfx.I?.Play("map_open", 0.7f, 1f, 0f);
        }
        protected override void OnFrame() { _t += GameTime.RealDelta; if (_me) _me.rectTransform.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(_t * 6f)); }
        protected override void OnInput() { if (No || Yes || Inp.mapView.WasPressedThisFrame() || Inp.pause.WasPressedThisFrame()) Close(); }
    }

    /// <summary>What this run is made of: the dishes in their slots, the gadgets, the backpack.</summary>
    public class RunScreen : Modal
    {
        protected override void Build()
        {
            Dim(0.86f);
            var run = Game.Run;
            Ui.Text(root, Loc.T("run.title"), new Vector2(0f, 480f), new Vector2(1600f, 70f), 40, Ui.Gold, TextAnchor.MiddleLeft, true);
            var list = run.dishes;
            float w = list.Count <= 4 ? 330f : list.Count <= 6 ? 260f : 215f;
            for (int i = 0; i < list.Count; i++) CampfireScreen.DrawCard(root, list[i], new Vector2((i - (list.Count - 1) * 0.5f) * (w + 18f), 120f), w, 0, 0, new RunSave { dishes = new List<RunDish>() });
            if (list.Count == 0) Ui.Text(root, Loc.T("run.nodishes"), new Vector2(0f, 120f), new Vector2(1200f, 80f), 34, Ui.Cream, TextAnchor.MiddleCenter, true);
            float x = -700f;
            for (int i = 0; i < 2; i++)
            {
                var u = Utensils.In(i);
                Ui.Img(root, Content.Spr("ui_round"), new Vector2(x, -270f), new Vector2(120f, 120f));
                if (u) { Ui.Img(root, u.icon, new Vector2(x, -270f), new Vector2(84f, 84f)); Ui.Text(root, u.Name + "\n" + u.Desc, new Vector2(x + 340f, -270f), new Vector2(520f, 120f), 26, Ui.Cream, TextAnchor.MiddleLeft, true); }
                else Ui.Text(root, Loc.T("run.noslot"), new Vector2(x + 340f, -270f), new Vector2(520f, 120f), 26, Ui.Grey, TextAnchor.MiddleLeft, true);
                x += 760f;
            }
            float gx = -700f;
            // what is carried, each with its name: the first run has nobody to explain it
            void Stock(string icon, int n, string name) { Ui.Tally(root, icon, n.ToString(), new Vector2(gx, -400f), 56f); Ui.Fit(Ui.Text(root, name, new Vector2(gx + 45f, -450f), new Vector2(225f, 34f), 21, Ui.Cream, TextAnchor.MiddleCenter, true)); gx += 240f; }
            Stock("provision", run.provision, Loc.T("run.provision")); Stock("spice", run.spice, Loc.T("run.spice")); Stock("coin", run.coins, Loc.T("run.coin"));
            foreach (var g in run.goods) Stock("goods_" + g.id, g.n, Loc.T("goods." + g.id));
            if (run.vip != "") Ui.Text(root, Loc.T("vip." + run.vip + ".left", run.vipLeft), new Vector2(0f, -490f), new Vector2(1600f, 50f), 28, Ui.Gold, TextAnchor.MiddleCenter, true);
            else if (run.curse > 0) Ui.Text(root, Loc.T("run.curse", run.curse), new Vector2(0f, -490f), new Vector2(1600f, 50f), 28, Ui.Gold, TextAnchor.MiddleCenter, true);
            Sfx.I?.Play("ui_open", 0.6f, 1f, 0f);
        }
        protected override void OnInput() { if (No || Yes || Inp.pause.WasPressedThisFrame()) Close(); }
    }

    /// <summary>The gamepad layout: the only place where the controls are shown. Follows the rebinds.</summary>
    public class ControlsScreen : Modal
    {
        readonly List<(InputRow row, Image bg, Text text)> _rows = new();
        class InputRow { public string key, icons; public UnityEngine.InputSystem.InputAction action; }
        public bool keys;                     // keyboard and mouse instead of the pad
        int _sel; bool _waiting; Text _note; UnityEngine.InputSystem.InputActionRebindingExtensions.RebindingOperation _op;

        protected override void Build()
        {
            var bg = Ui.Fill(root, "bg").gameObject.AddComponent<Image>(); bg.color = new Color(0.12f, 0.07f, 0.13f, 1f);
            Ui.Text(root, Loc.T(keys ? "controls.title.keys" : "controls.title"), new Vector2(0f, 470f), new Vector2(1160f, 60f), 40, Ui.Gold, TextAnchor.MiddleLeft, true);
            var i = Inp;
            void Row(string key, UnityEngine.InputSystem.InputAction a = null, string icons = "") => _rows.Add((new InputRow { key = key, action = a, icons = icons }, null, null));
            Row("run", null, keys ? "A+D" : "L"); Row("jump", i.jump); Row("drop", null, "down+jump"); Row("attack", i.attack); Row("toss", null, "up+attack"); Row("plop", null, "down+attack"); Row("answer", null, "attack");
            Row("special", i.special); Row("roll", i.roll, keys ? "" : "B"); Row("gadget1", i.utensil1); Row("gadget2", i.utensil2); Row("snack", i.snack, keys ? "" : "UP"); Row("use", i.interact); Row("map", i.mapView); Row("pause", null, "pause");
            _note = Ui.Text(root, "", new Vector2(0f, -500f), new Vector2(1300f, 50f), 26, Ui.Cream, TextAnchor.MiddleCenter, true);
            Draw();
        }

        RectTransform _list;
        void Draw()
        {
            if (_list) Destroy(_list.gameObject);
            _list = Ui.Box(root, "rows", Vector2.zero, Vector2.zero);
            for (int k = 0; k < _rows.Count; k++)
            {
                var r = _rows[k].row; float y = 405f - k * 59f;
                var bg = Ui.Panel(_list, "ui_row", new Vector2(0f, y), new Vector2(1240f, 54f), k == _sel ? new Color(0.72f, 0.45f, 0.3f) : new Color(0.3f, 0.19f, 0.27f, k % 2 == 0 ? 0.7f : 0.4f));
                float x = -570f;
                foreach (var part in (r.action != null ? PadIcons.KeyOf(r.action, keys) : r.icons).Split('+'))
                {
                    string p = part switch { "jump" => PadIcons.KeyOf(Inp.jump, keys), "attack" => PadIcons.KeyOf(Inp.attack, keys), "pause" => keys ? "Esc" : "MENU", "down" when keys => "S", "up" when keys => "W", _ => part };
                    x += PadIcons.Draw(bg.transform, p, new Vector2(x, 0f), 46f, keys) + 16f;
                }
                if (r.action != null && r.icons != "" && PadIcons.KeyOf(r.action) != r.icons)      // a second button that does the same
                {
                    Ui.Text(bg.transform, Loc.T("controls.or"), new Vector2(x + 4f, 0f), new Vector2(60f, 54f), 24, Ui.Cream, TextAnchor.MiddleCenter, true);
                    PadIcons.Draw(bg.transform, r.icons, new Vector2(x + 62f, 0f), 46f);
                }
                string key = "controls." + r.key + (r.key == "special" ? "." + (Game.Run != null ? Game.Run.weapon : Game.Meta != null ? Game.Meta.weapon : "pan") + (GameSettings.BongToggle && (Game.Run == null || Game.Run.weapon == "pan") ? ".toggle" : "") : "");
                Ui.Text(bg.transform, Loc.T(key), new Vector2(90f, 0f), new Vector2(1000f, 54f), 27, Ui.Cream, TextAnchor.MiddleLeft, true);
                _rows[k] = (r, bg, null);
            }
            _note.text = _waiting ? Loc.T("controls.press") : _rows[_sel].row.action != null ? Loc.T(keys ? "controls.rebind.keys" : "controls.rebind") : "";
        }

        protected override void OnInput()
        {
            if (_waiting) return;
            if (No || Inp.pause.WasPressedThisFrame()) { Close(); return; }
            var s = Step();
            if (s.y != 0) { int to = Mathf.Clamp(_sel - s.y, 0, _rows.Count - 1); if (to != _sel) { _sel = to; Tick(); Draw(); } }
            if (!keys && UnityEngine.InputSystem.Gamepad.current is { } pad && pad.leftTrigger.wasPressedThisFrame || keys && Inp.snack.WasPressedThisFrame()) { Inp.ResetBindings(); Click(); Draw(); return; }
            if (!Yes || _rows[_sel].row.action == null) return;
            var a = _rows[_sel].row.action;
            _waiting = true; Draw(); Click();
            Inp.map.Disable();
            _op = UnityEngine.InputSystem.InputActionRebindingExtensions.PerformInteractiveRebinding(a, keys ? GameInput.KeyBinding(a) : GameInput.PadBinding(a)).WithExpectedControlType("Button")
                .WithControlsExcluding(keys ? "<Gamepad>" : "<Keyboard>").WithControlsExcluding(keys ? "<Keyboard>/escape" : "<Mouse>").WithControlsExcluding("<Gamepad>/leftStick").WithControlsExcluding("<Gamepad>/rightStick").WithControlsExcluding("<Gamepad>/start")
                .WithCancelingThrough(keys ? "<Gamepad>/buttonEast" : "<Keyboard>/escape").WithTimeout(5f).OnMatchWaitForAnother(0.05f).OnComplete(_ => Done(a)).OnCancel(_ => Done(null)).Start();
        }

        void Done(UnityEngine.InputSystem.InputAction a)
        {
            _op?.Dispose(); _op = null;
            if (a != null) Inp.Swap(a, keys);         // the button moves here; whoever had it gets the old one
            Inp.map.Enable(); Inp.SaveBindings();
            _waiting = false; Draw();
        }
        protected override void OnClosed() { _op?.Dispose(); }
    }
}
