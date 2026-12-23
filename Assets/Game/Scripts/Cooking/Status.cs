using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>What the five cuisines do to an enemy (wiki design/cuisines): burning, wet, caramel, fermenting, frost.
    /// One per enemy; everything here is visible on the body: a tint, a small looping effect, a swelling.</summary>
    public class Status
    {
        readonly Enemy _e;
        float _heatT, _burnTick, _touchT = -99f, _flareCool = -99f, _wetT, _caramelT, _caramelK, _fermT, _frost, _frostT, _frozenT, _slowT, _slowK, _blindT;
        int _ferm; float _fermPower, _burstT = -99f;
        Effect _loop; string _loopId = "";

        public Status(Enemy e) { _e = e; }

        public const int HeatMax = 5;
        int _heat;
        /// <summary>Heat (spicy cuisine): piles up one step at a time, burns a little while it lasts, flares up on the fifth step.</summary>
        public int Heat => _heat;
        public bool Burning => _heat > 0;
        public bool Wet => _wetT > 0f;
        public bool Sticky => _caramelT > 0f;
        public bool Frozen => _frozenT > 0f;
        public int Ferment => _ferm;
        public bool Blind => _blindT > 0f && !_e.IsBoss;       // flour in the eyes: it has lost Tim
        public bool Any => Burning || Wet || Sticky || Frozen || _ferm > 0 || _frost > 0f || Tied || Dough;

        // ------------------------------------------------------------------ the cheese cuisine: a string of up to four
        public const int TieMax = 4;
        /// <summary>Everyone in one string shares this list; null when the beast is free. A share of the damage to one goes to the rest (DishEffects.Hurt).</summary>
        public List<Enemy> Tie;
        public bool Tied => Tie != null;
        float _tieT; LineRenderer _thread; static Material _threadMat;

        /// <summary>Ties two beasts into one string: the second joins the first one's, a full string takes nobody. Renewed for 6 s.</summary>
        public static void Bind(Enemy a, Enemy b)
        {
            if (!a || !b || a == b || a.dead || b.dead) return;
            var t = a.status.Tie ?? b.status.Tie ?? new List<Enemy>();
            foreach (var e in new[] { a, b })
            {
                if (e.status.Tie == t) continue;
                if (t.Count >= TieMax) break;
                e.status.Untie(); t.Add(e); e.status.Tie = t;
            }
            if (t.Count < 2) { foreach (var e in t) e.status.Tie = null; t.Clear(); return; }
            foreach (var e in t) e.status._tieT = 6f;
        }

        public void Untie()
        {
            if (Tie == null) return;
            var t = Tie; Tie = null; t.Remove(_e);
            if (t.Count == 1) { t[0].status.Tie = null; t.Clear(); }
            if (_thread) _thread.enabled = false;
        }

        /// <summary>A string of melted cheese to the next one in the string, behind both and see-through: what warns stays in sight.</summary>
        void Thread()
        {
            int i = Tie != null ? Tie.IndexOf(_e) : -1;
            if (i < 0 || i >= Tie.Count - 1) { if (_thread) _thread.enabled = false; return; }
            if (!_thread)
            {
                if (!_threadMat) _threadMat = new Material(Shader.Find("Sprites/Default"));
                var go = new GameObject("cheese"); go.transform.SetParent(_e.transform, false);
                _thread = go.AddComponent<LineRenderer>(); _thread.sharedMaterial = _threadMat; _thread.positionCount = 2; _thread.useWorldSpace = true;
                _thread.startWidth = _thread.endWidth = 0.09f; _thread.startColor = _thread.endColor = new Color(1f, 0.86f, 0.45f, 0.8f); _thread.numCapVertices = 2;
            }
            _thread.enabled = true; _thread.sortingOrder = _e.spriteRenderer.sortingOrder - 1;
            var to = Tie[i + 1].Center; var from = _e.Center; var mid = (from + to) * 0.5f + Vector2.down * 0.25f;
            _thread.positionCount = 3; _thread.SetPosition(0, from); _thread.SetPosition(1, mid); _thread.SetPosition(2, to);
        }

        // ------------------------------------------------------------------ the bakery: dough that bakes
        float _doughT, _doughDmg; int _layers;
        /// <summary>In dough: after a moment it bakes and takes back a share of all the damage it took meanwhile.</summary>
        public bool Dough => _doughT > 0f;
        public int Layers => _layers;
        public void Knead()
        {
            if (_e.dead) return;
            if (Dough) { if (DishEffects.Has("puff_pastry")) _layers = Mathf.Min(DishEffects.LayerMax, _layers + 1); return; }      // the timer never restarts: dough always bakes
            _layers = 1; _doughDmg = 0f; _doughT = DishEffects.DoughTime;
            _e.fx.Squash(1.1f, 0.92f);
        }
        public void Rise(float dmg) { if (Dough) _doughDmg += dmg; }
        public void Bake(float mult = 1f)
        {
            if (!Dough || _e.dead) return;
            float d = _doughDmg * mult; int l = _layers;
            _doughT = 0f; _doughDmg = 0f; _layers = 0;
            DishEffects.Baked(_e, d, l);
        }

        public const int CutsMax = 5;
        public int Cuts { get; private set; }
        float _cutT; readonly SpriteRenderer[] _notches = new SpriteRenderer[CutsMax];
        /// <summary>A notch of the cleaver, drawn on the body as a cream stroke; three seconds without a new one and they close.</summary>
        public void Cut(int n)
        {
            if (_e.dead) return;
            Cuts = Mathf.Min(CutsMax, Cuts + n); _cutT = Combat.Player && Combat.Player.Rule == "notches" ? 6f : 3f;
            Notches();
        }
        void Notches()
        {
            for (int i = 0; i < CutsMax; i++)
            {
                if (i >= Cuts) { if (_notches[i]) _notches[i].enabled = false; continue; }
                if (!_notches[i])
                {
                    var go = new GameObject("notch"); go.transform.SetParent(_e.transform, false);
                    _notches[i] = go.AddComponent<SpriteRenderer>(); _notches[i].sprite = CombatWorld.I.projectileSprite; _notches[i].sharedMaterial = _e.spriteRenderer.sharedMaterial;
                    _notches[i].color = new Color(1f, 0.957f, 0.878f);
                }
                var s = _notches[i]; var b = s.sprite.bounds.size;
                s.enabled = true; s.sortingOrder = _e.spriteRenderer.sortingOrder + 1;
                s.transform.localPosition = new Vector3((i - 2f) * 0.14f * _e.body.size.x, _e.body.size.y * (0.45f + (i % 2 == 0 ? 0.07f : -0.05f)), 0f);
                s.transform.localRotation = Quaternion.Euler(0f, 0f, 62f);
                s.transform.localScale = new Vector3(0.34f / b.x, 0.055f / b.y, 1f);
            }
        }

        float _cloudT = -99f;
        /// <summary>A cloud ferments a body in steps of half a second.</summary>
        public bool CloudReady { get { if (GameTime.Now - _cloudT < 0.45f) return false; _cloudT = GameTime.Now; return true; } }

        public const int FermentMax = 3;
        public const float FrostMax = 100f;

        /// <summary>How fast the enemy lives: caramel, frost and slowing gadgets stretch its moves and its attacks alike.</summary>
        public float Pace
        {
            get
            {
                if (Frozen && !_e.IsBoss) return 0f;
                float p = 1f;
                if (Sticky) p = Mathf.Min(p, _caramelK);
                if (_slowT > 0f) p = Mathf.Min(p, _slowK);
                if (_frost > 0f) p = Mathf.Min(p, (1f - 0.35f * _frost / FrostMax) * DishEffects.ChillPace);
                if (Tied) p *= DishEffects.TiedPace;
                return _e.IsBoss ? Mathf.Max(p, 0.8f) : p;       // nothing holds a boss, it only drags its feet a little
            }
        }

        public void Reset()
        {
            _heatT = _wetT = _caramelT = _fermT = _frost = _frozenT = _slowT = _blindT = 0f; _ferm = 0; _heat = 0; Pips(); _flareCool = _touchT = -99f;
            Cuts = 0; Notches(); _burstT = -99f;
            Untie(); _doughT = _doughDmg = 0f; _layers = 0;
            DropLoop();
        }

        /// <summary>A touch of any fire (a floor of flames, an oven, a burning gadget): one step of heat, no oftener than twice a second.</summary>
        public void Burn(float dps, float time)
        {
            if (_e.dead || GameTime.Now - _touchT is >= 0f and < 0.5f) return;
            _touchT = GameTime.Now; AddHeat(Mathf.Clamp(Mathf.RoundToInt(dps / 8f), 1, 3));      // a fiercer fire lays more at a touch
        }

        public void AddHeat(int steps)
        {
            if (_e.dead || steps <= 0) return;
            if (Wet) { _wetT = 0f; DishEffects.Steam(_e); }      // water meets the fire: steam (the fish soup makes it burst)
            // one that has just flared only warms up again: a crowd does not set itself off for ever
            if (GameTime.Now - _flareCool is >= 0f and < 1.5f) steps = Mathf.Min(steps, HeatMax - 1 - _heat);
            if (steps <= 0) return;
            if (_heat == 0) Sfx.I?.Play("burn", 0.45f, x: _e.body.pos.x);
            _heat = Mathf.Min(HeatMax, _heat + steps); _heatT = 3f;
            _e.fx.Squash(1.08f, 0.94f);
            Pips();
            if (_heat >= HeatMax) Flare();
        }

        /// <summary>All the heat at once: a burst of flame on the body that warms the neighbours.</summary>
        public void Flare(float extra = 0f)
        {
            if (_heat <= 0 || _e.dead || GameTime.Now - _flareCool is >= 0f and < 1.5f) return;      // set off again too soon: it only keeps its heat
            _heat = 0; _heatT = 0f; _flareCool = GameTime.Now; Pips();
            DishEffects.Flared(_e, extra);
        }

        bool _skewer;
        /// <summary>Shashlik: a hot body knocked flying goes off as it strikes another (Enemy.Flying).</summary>
        public void Skewer() => _skewer = true;
        public bool Unskewer() { bool s = _skewer; _skewer = false; return s; }

        /// <summary>The heat taken away at once (the mustard pot): how many steps there were.</summary>
        public int TakeHeat() { int h = _heat; _heat = 0; _heatT = 0f; Pips(); return h; }

        readonly SpriteRenderer[] _pips = new SpriteRenderer[HeatMax];
        /// <summary>Little round flames over the head, one per step of heat: the spicy cuisine's own shape.</summary>
        void Pips()
        {
            var spr = Content.Spr("fire_gob");
            for (int i = 0; i < HeatMax; i++)
            {
                if (i >= _heat) { if (_pips[i]) _pips[i].enabled = false; continue; }
                if (!_pips[i])
                {
                    var go = new GameObject("heat"); go.transform.SetParent(_e.transform, false);
                    _pips[i] = go.AddComponent<SpriteRenderer>(); _pips[i].sprite = spr ? spr : CombatWorld.I.projectileSprite; _pips[i].sharedMaterial = _e.spriteRenderer.sharedMaterial;
                    if (!spr) _pips[i].color = new Color(1f, 0.5f, 0.15f);
                }
                // the pips grow as the heat does: from three steps on a body is ready to be set off
                var p = _pips[i]; var b = p.sprite.bounds.size; float size = _heat >= 3 ? 0.58f : 0.38f;
                p.enabled = true; p.sortingOrder = _e.spriteRenderer.sortingOrder + 2;
                p.color = _heat >= 3 ? new Color(1f, 0.32f, 0.2f) : Color.white;
                p.transform.localPosition = new Vector3((i - (_heat - 1) * 0.5f) * size * 0.95f, _e.body.size.y + 0.4f, 0f);
                p.transform.localScale = new Vector3(size / b.x, size / b.y, 1f);
            }
        }

        public void Wetten(float time) { if (_e.dead) return; _wetT = Mathf.Max(_wetT, time); if (Burning && DishEffects.Has("fire_ukha")) { _wetT = 0f; DishEffects.Steam(_e); } }
        public bool Chilled => _frost > 0f;
        public float Frost => _frost;

        /// <summary>The caramel broken off at once (gingerbread).</summary>
        public void Unstick() => _caramelT = 0f;
        static bool _gluing;
        public void Caramelize(float time, float pace = 0.55f)
        {
            if (_e.dead) return; _caramelK = Sticky ? Mathf.Min(_caramelK, pace) : pace; _caramelT = Mathf.Max(_caramelT, time);
            // cheese plate with honey: the caramel runs down the string
            if (Tied && !_gluing && DishEffects.Has("honey_cheese_plate")) { _gluing = true; foreach (var o in Tie.ToArray()) if (o != _e) o.status.Caramelize(time, pace); _gluing = false; }
        }

        public void Slow(float time, float pace) { _slowK = pace; _slowT = Mathf.Max(_slowT, time); }
        public void Blinded(float time) { _blindT = Mathf.Max(_blindT, time); }

        /// <summary>The enemy swells a step; on the third step it bursts and infects its neighbours.</summary>
        public void AddFerment(int steps, float power)
        {
            if (_e.dead || steps <= 0) return;
            // one that has just gone off only swells: a crowd does not set itself off for ever
            if (GameTime.Now - _burstT is >= 0f and < 0.4f) steps = Mathf.Min(steps, FermentMax - 1 - _ferm);
            if (steps <= 0) return;
            _ferm = Mathf.Min(FermentMax, _ferm + steps); _fermT = 6f; _fermPower = Mathf.Max(_fermPower, power);
            _e.fx.Squash(1.18f, 1.18f);
            Sfx.I?.Play("bubble", 0.5f, 0.85f + 0.15f * _ferm, x: _e.body.pos.x);
            if (_ferm >= FermentMax) Burst();
        }

        public void Burst()
        {
            if (_ferm <= 0) return;
            float p = _fermPower; int steps = _ferm;
            _ferm = 0; _fermT = 0f; _fermPower = 0f; _burstT = GameTime.Now;
            Patch.Burst(_e, _e.Center, p * steps / FermentMax);
        }

        public void Chill(float amount)
        {
            if (_e.dead || Frozen) return;
            if (Wet && DishEffects.Has("stroganina")) amount = FrostMax;
            amount *= DishEffects.ChillMult;
            _frost = Mathf.Min(FrostMax, _frost + amount * (_e.Armoured ? 0.6f : 1f)); _frostT = 3f;
            if (_frost < FrostMax) return;
            _frost = 0f; _frozenT = _e.Armoured ? 1.3f : 2.2f;
            _e.Freeze(); DishEffects.Frozen(_e);
            Sfx.I?.Play("freeze", 0.8f, x: _e.body.pos.x);
        }

        float _shatterT = -99f;
        /// <summary>The ice was cracked by this very blow (the puck sends it flying).</summary>
        public bool JustShattered => GameTime.Now - _shatterT is >= 0f and < 0.1f;
        /// <summary>A blow on a frozen body cracks the ice: it pays out at once and the ice is gone.</summary>
        public float Shatter()
        {
            if (!Frozen) return 1f;
            _frozenT = 0f; _frost = 0f; _shatterT = GameTime.Now;
            Fx.I?.Spawn("vfx_ice", _e.Center, 0, 1.2f, 1, 45);
            Sfx.I?.Play("shatter", 0.9f, x: _e.body.pos.x); DishEffects.Shattered(_e);
            return DishEffects.ShatterMult;
        }

        public void Tick(float dt)
        {
            if (_e.dead) { if (Cuts > 0) { Cuts = 0; Notches(); } if (_heat > 0) { _heat = 0; Pips(); } if (Tied) { DishEffects.Untied(_e); Untie(); } _doughT = 0f; DropLoop(); return; }
            if (Tied && (_tieT -= dt) <= 0f) Untie();
            Thread();
            if (Dough && (_doughT -= dt) <= 0f) { _doughT = 0.001f; Bake(); if (_e.dead) return; }
            if (Cuts > 0 && (_cutT -= dt) <= 0f) { Cuts = 0; Notches(); }
            _wetT -= dt; _caramelT -= dt; _slowT -= dt; _blindT -= dt;
            if (_frozenT > 0f) _frozenT -= dt;
            if (_frostT > 0f) _frostT -= dt; else _frost = Mathf.Max(0f, _frost - 30f * dt);
            if (_ferm > 0 && (_fermT -= dt) <= 0f) { _ferm--; _fermT = 2f; }
            if (Burning)
            {
                // it smoulders: 2 a second for each step; with no new fire for 3 s a step goes out every 2 s
                _burnTick += dt;
                if (_burnTick >= 0.5f) { _burnTick -= 0.5f; DishEffects.Dot = true; _e.Scald(_heat * 1f * DishEffects.FireTime); DishEffects.Dot = false; if (_e.dead) return; }
                if ((_heatT -= dt) <= 0f && !DishEffects.Has("chili_oil")) { _heat--; _heatT = 2f; Pips(); }      // chili oil: heat never goes out
            }
            Look();
        }

        void Look()
        {
            _e.fx.tint = Frozen ? new Color(0.62f, 0.86f, 1f) : Burning ? new Color(1f, 0.82f, 0.66f) : Dough ? new Color(1f, 0.9f, 0.7f) : Sticky ? new Color(1f, 0.88f, 0.55f) : _ferm > 0 ? new Color(0.86f, 1f, 0.66f) : Wet ? new Color(0.72f, 0.9f, 0.95f) : _frost > 0f ? Color.Lerp(Color.white, new Color(0.7f, 0.88f, 1f), _frost / FrostMax) : Color.white;
            _e.Swell = 1f + 0.09f * _ferm;
            string want = Frozen ? "" : Burning ? "vfx_flame" : _ferm > 0 ? "vfx_bubbles" : Sticky ? "vfx_caramel" : Wet ? "vfx_drops" : "";
            if (want == _loopId && (_loop == null || _loop.active)) return;
            DropLoop();
            _loopId = want;
            if (want == "") return;
            _loop = Fx.I?.Spawn(want, _e.Center, 0, 0.55f + 0.35f * _e.body.size.x, 1, 23);
            if (_loop != null) { _loop.life = 60f; _loop.follow = _e.transform; _loop.followOffset = new Vector2(0f, _e.body.size.y * 0.45f); }
        }

        void DropLoop() { if (_loop != null && _loop.active) Fx.I?.Release(_loop); _loop = null; _loopId = ""; }
    }
}
