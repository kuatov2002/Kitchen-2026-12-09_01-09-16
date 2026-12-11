using UnityEngine;

namespace Kitchen
{
    /// <summary>What the five cuisines do to an enemy (wiki design/cuisines): burning, wet, caramel, fermenting, frost.
    /// One per enemy; everything here is visible on the body: a tint, a small looping effect, a swelling.</summary>
    public class Status
    {
        readonly Enemy _e;
        float _burnDps, _burnT, _burnTick, _wetT, _caramelT, _caramelK, _fermT, _frost, _frostT, _frozenT, _slowT, _slowK, _blindT;
        int _ferm; float _fermPower, _burstT = -99f;
        Effect _loop; string _loopId = "";

        public Status(Enemy e) { _e = e; }

        public bool Burning => _burnT > 0f;
        public bool Wet => _wetT > 0f;
        public bool Sticky => _caramelT > 0f;
        public bool Frozen => _frozenT > 0f;
        public int Ferment => _ferm;
        public bool Blind => _blindT > 0f && !_e.IsBoss;       // flour in the eyes: it has lost Tim
        public bool Any => Burning || Wet || Sticky || Frozen || _ferm > 0 || _frost > 0f;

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
                if (_frost > 0f) p = Mathf.Min(p, 1f - 0.35f * _frost / FrostMax);
                return _e.IsBoss ? Mathf.Max(p, 0.8f) : p;       // nothing holds a boss, it only drags its feet a little
            }
        }

        public void Reset()
        {
            _burnT = _wetT = _caramelT = _fermT = _frost = _frozenT = _slowT = _blindT = 0f; _ferm = 0;
            Cuts = 0; Notches(); _burstT = -99f;
            DropLoop();
        }

        public void Burn(float dps, float time)
        {
            if (_e.dead) return;
            if (!Burning) Sfx.I?.Play("burn", 0.45f, x: _e.body.pos.x);
            _burnDps = Mathf.Max(dps, Burning ? _burnDps : 0f); _burnT = Mathf.Max(_burnT, time);
            if (Wet) { _wetT = 0f; DishEffects.Steam(_e); }
        }

        public void Wetten(float time) { if (_e.dead) return; _wetT = Mathf.Max(_wetT, time); if (Burning && DishEffects.Has("fire_ukha")) { _burnT = 0f; _wetT = 0f; DishEffects.Steam(_e); } }
        public bool Chilled => _frost > 0f;

        public void Caramelize(float time, float pace = 0.55f) { if (_e.dead) return; _caramelK = Sticky ? Mathf.Min(_caramelK, pace) : pace; _caramelT = Mathf.Max(_caramelT, time); }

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
            _frost = Mathf.Min(FrostMax, _frost + amount * (_e.Armoured ? 0.6f : 1f)); _frostT = 3f;
            if (_frost < FrostMax) return;
            _frost = 0f; _frozenT = (_e.Armoured ? 1.3f : 2.2f) * DishEffects.FrozenTime;
            _e.Freeze(); DishEffects.Frozen(_e);
            Sfx.I?.Play("freeze", 0.8f, x: _e.body.pos.x);
        }

        /// <summary>A blow on a frozen body cracks the ice: it pays out at once and the ice is gone.</summary>
        public float Shatter()
        {
            if (!Frozen) return 1f;
            _frozenT = 0f; _frost = 0f;
            Fx.I?.Spawn("vfx_ice", _e.Center, 0, 1.2f, 1, 45);
            Sfx.I?.Play("shatter", 0.9f, x: _e.body.pos.x); DishEffects.Shattered(_e);
            return Burning && DishEffects.Has("pepper_ice_cream") ? 3f : 2f;
        }

        public void Tick(float dt)
        {
            if (_e.dead) { if (Cuts > 0) { Cuts = 0; Notches(); } DropLoop(); return; }
            if (Cuts > 0 && (_cutT -= dt) <= 0f) { Cuts = 0; Notches(); }
            _wetT -= dt; _caramelT -= dt; _slowT -= dt; _blindT -= dt;
            if (_frozenT > 0f) _frozenT -= dt;
            if (_frostT > 0f) _frostT -= dt; else _frost = Mathf.Max(0f, _frost - 30f * dt);
            if (_ferm > 0 && (_fermT -= dt) <= 0f) { _ferm--; _fermT = 2f; }
            if (Burning)
            {
                _burnT -= dt; _burnTick += dt;
                if (_burnTick >= 0.5f) { _burnTick -= 0.5f; _e.Scald(_burnDps * 0.5f); if (_e.dead) return; }
            }
            Look();
        }

        void Look()
        {
            _e.fx.tint = Frozen ? new Color(0.62f, 0.86f, 1f) : Burning ? new Color(1f, 0.82f, 0.66f) : Sticky ? new Color(1f, 0.88f, 0.55f) : _ferm > 0 ? new Color(0.86f, 1f, 0.66f) : Wet ? new Color(0.72f, 0.9f, 0.95f) : _frost > 0f ? Color.Lerp(Color.white, new Color(0.7f, 0.88f, 1f), _frost / FrostMax) : Color.white;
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
