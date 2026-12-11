using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Guests' lines (Assets/Game/Data/Strings/lines.csv): "id;who;priority;conditions;text". Like in Hades: a pool with
    /// conditions and priorities, each line sounds once. " | " splits bubbles, a bubble that starts with "guest:" belongs to someone else,
    /// "(…)" is a gesture without words.</summary>
    public static class Talk
    {
        public class Line { public string id, who; public int prio; public string[] cond; public string text; }
        public static readonly List<Line> Lines = new();

        public static void Load(TextAsset t)
        {
            Lines.Clear();
            if (!t) return;
            foreach (var raw in t.text.Split('\n'))
            {
                string s = raw.Trim('\r', ' ', '﻿');
                if (s.Length == 0 || s[0] == '#') continue;
                var p = s.Split(new[] { ';' }, 5);
                if (p.Length < 5) { Debug.LogError("[Talk] bad line: " + s); continue; }
                Lines.Add(new Line { id = p[0].Trim(), who = p[1].Trim(), prio = int.Parse(p[2]), cond = p[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray(), text = p[4].Trim() });
            }
        }

        /// <summary>The most important line this guest can say now, or null when everything has been said.</summary>
        public static Line Next(string who, MetaSave m, bool scenes = false)
        {
            Line best = null;
            foreach (var l in Lines)
                if (l.who == who && l.id.Contains(".scene.") == scenes && !m.said.Contains(l.id) && (best == null || l.prio > best.prio) && l.cond.All(c => Holds(c, who, m))) best = l;
            return best;
        }

        /// <summary>Conditions: runs&gt;=2, wins&gt;=1, fed&gt;=1, home&gt;=20, kills&gt;=10, end=win, end=death, end=death:spore-toad, flag:x, !flag:x, guest:skeleton,
        /// up:basket, goods:truffle, cooked:hot_roll, cuisine:Spicy, beast:moss-mole&gt;=5, said:mimic.hi, scene&gt;=2, star.</summary>
        public static bool Holds(string c, string who, MetaSave m)
        {
            if (c.StartsWith("!")) return !Holds(c.Substring(1), who, m);
            int le = c.IndexOf("<=", StringComparison.Ordinal);
            if (le > 0) return !Holds(c.Substring(0, le) + ">=" + (int.Parse(c.Substring(le + 2)) + 1), who, m);
            int ge = c.IndexOf(">=", StringComparison.Ordinal);
            if (ge > 0)
            {
                string k = c.Substring(0, ge); int n = int.Parse(c.Substring(ge + 2));
                var g = m.Guest(who);
                int v = k switch
                {
                    "runs" => m.runs, "wins" => m.wins, "deaths" => m.deaths, "home" => m.lastHome, "kills" => m.lastKills, "fed" => g?.fed ?? 0, "scene" => g?.scene ?? 0, "provision" => m.provision, "cooked" => m.cooked.Count,
                    "stars" => m.stars.Count, "guests" => m.guests.Count, _ => k.StartsWith("beast:") ? SaveSystem.Get(m.bestiary, k.Substring(6)) : k.StartsWith("goods:") ? SaveSystem.Get(m.goods, k.Substring(6)) : throw new FormatException("condition " + c)
                };
                return v >= n;
            }
            if (c.StartsWith("end=")) { string e = c.Substring(4); return m.lastEnd == e || e == "death" && m.lastEnd.StartsWith("death"); }
            int i = c.IndexOf(':');
            if (i < 0) throw new FormatException("condition " + c);
            string key = c.Substring(0, i), val = c.Substring(i + 1);
            return key switch
            {
                "flag" => m.Flag(val), "guest" => m.Guest(val) != null, "up" => m.Upgrade(val) > 0, "goods" => SaveSystem.Get(m.goods, val) > 0, "cooked" => m.cooked.Contains(val),
                "cuisine" => m.cooked.Any(d => Content.Dish(d) && Content.Dish(d).cuisine.ToString() == val), "said" => m.said.Contains(val), "biome" => m.lastBiome == val, "beast" => SaveSystem.Get(m.bestiary, val) > 0,
                "key" => m.keys.Contains(val), "boss" => m.Flag("boss:" + val), "weapon" => m.weapons.Contains(val), _ => throw new FormatException("condition " + c)
            };
        }
    }

    /// <summary>A conversation: a bust on the left, the bubble beside it, letters that chatter in the guest's own voice.</summary>
    public class TalkScreen : Modal
    {
        public string who; public Talk.Line line; public Action done;
        string[] _parts; int _i; Text _text, _name; Image _face; float _shown; string _full = ""; int _blips; string _speaker;
        protected override void Build()
        {
            Dim(0.25f);
            float big = (GameSettings.TextScale - 1f) * 2f;      // 0..1
            var p = Ui.Panel(root, "ui_bubble", new Vector2(150f, -350f + 50f * big), new Vector2(1180f, 260f + 130f * big));
            _face = Ui.Img(root, null, new Vector2(-620f, -300f), new Vector2(380f, 380f));
            _name = Ui.Text(p.transform, "", new Vector2(30f, 86f + 65f * big), new Vector2(1060f, 44f), 28, new Color(0.6f, 0.34f, 0.22f), TextAnchor.MiddleLeft);
            _text = Ui.Text(p.transform, "", new Vector2(30f, -22f), new Vector2(1020f, 160f + 125f * big), Mathf.RoundToInt(34 * GameSettings.TextScale), Ui.Ink, TextAnchor.UpperLeft);
            _parts = line.text.Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries);
            if (!Game.Meta.said.Contains(line.id)) Game.Meta.said.Add(line.id);
            Show();
        }

        void Show()
        {
            string s = _parts[_i].Trim(); _speaker = who;
            int c = s.IndexOf(": ", StringComparison.Ordinal);
            if (c > 0 && c < 14 && Loc.Has("guest." + s.Substring(0, c))) { _speaker = s.Substring(0, c); s = s.Substring(c + 2); }
            bool gesture = s.StartsWith("(");
            _full = s; _shown = 0f; _blips = 0;
            _text.fontStyle = gesture ? FontStyle.BoldAndItalic : FontStyle.Bold;
            _name.text = Loc.T("guest." + _speaker);
            _face.sprite = Content.Spr("portrait_" + _speaker) ?? (_speaker == "glutton" ? Content.Spr("trophy_king") : null); _face.enabled = _face.sprite;
            _text.text = "";
        }

        protected override void OnFrame()
        {
            if (_shown >= _full.Length) return;
            _shown += GameTime.RealDelta * 48f;
            int n = Mathf.Min(_full.Length, (int)_shown);
            _text.text = _full.Substring(0, n);
            if (n / 3 > _blips && _full[Mathf.Min(n, _full.Length - 1)] != ' ') { _blips = n / 3; Sfx.I?.Play("voice_" + Voice(_speaker), 0.4f, 1f, 0.16f); _face.rectTransform.localScale = Vector3.one * 1.03f; }
            else _face.rectTransform.localScale = Vector3.Lerp(_face.rectTransform.localScale, Vector3.one, 0.3f);
        }

        static string Voice(string who) => Sfx.I && Sfx.I.Has("voice_" + who) ? who : "mimic";

        protected override void OnInput()
        {
            if (!Yes && !No && !Inp.attack.WasPressedThisFrame() && !Inp.pause.WasPressedThisFrame()) return;
            if (_shown < _full.Length) { _shown = _full.Length; _text.text = _full; return; }
            if (++_i < _parts.Length) { Show(); Tick(); return; }
            Close(false); done?.Invoke();
        }
    }
}
