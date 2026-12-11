using UnityEngine;

namespace Kitchen
{
    /// <summary>Fire hen (wiki entities/fire-hen): preens on a shelf, then hangs in the air over Tim and comes down beak first. The column
    /// follows him until the point of no return. Afterwards the beak is stuck in the floor.</summary>
    public class Hen : Beast
    {
        const float Over = 3f;
        float _x, _top, _bob; Solid _surf; bool _hit, _down; int _volley;
        protected override bool Falls => stateName is not ("chase" or "windup" or "eggs" or "attack");
        protected override string RunAnim => data.id + "_fly";
        protected override float AfterPunish => 1f;

        protected override void Live(float dt) { body.vel.x = 0f; if (stateT > 2.6f) { stateT = 0f; facing = -facing; fx.Squash(1.08f, 0.92f); } }
        protected override void GoOn() { base.GoOn(); _down = false; if (body.grounded) { body.vel.y = 5f; Sfx.I?.Play("hen_flap", 0.5f, x: body.pos.x); } }

        protected override void Chase(float dt)
        {
            FaceTim(); _bob += dt;
            // hangs above Tim, a little to the side it came from
            float tx = Mathf.Clamp(Tim.body.pos.x + (TimDx > 0f ? -0.8f : 0.8f), zone.xMin + 1f, zone.xMax - 1f);
            float ty = Mathf.Min(Tim.body.pos.y + Over, zone.yMax - 1.6f) + 0.2f * Mathf.Sin(_bob * 5f);
            var to = new Vector2(tx - body.pos.x, ty - body.pos.y);
            body.vel = Vector2.MoveTowards(body.vel, Vector2.ClampMagnitude(to * 3f, data.moveSpeed), 22f * dt);
            if ((int)(_bob / 0.28f) != (int)((_bob - dt) / 0.28f)) Sfx.I?.Play("hen_flap", 0.22f, x: body.pos.x);
            if (_cooldown > 0f || stateT < 0.7f || Mathf.Abs(to.x) > 1.6f || body.pos.y < Tim.body.pos.y + 1.6f || !Combat.CanStartWindup(this, WindupTime)) return;
            _hit = false;
            if (elite && _volley++ % 2 == 0) { Wind("eggs", data.id + "_windup", WindupTime); Aim(2.6f); }
            else { Wind("windup", data.id + "_windup", WindupTime); Aim(0.75f); }
        }

        readonly DangerShape[] _eggs = new DangerShape[3], _falls = new DangerShape[3];
        protected override void ClearMarks() { base.ClearMarks(); for (int i = 0; i < 3; i++) { if (_eggs[i] != null) Telegraphs.I?.Release(_eggs[i]); if (_falls[i] != null) Telegraphs.I?.Release(_falls[i]); _eggs[i] = _falls[i] = null; } }

        /// <summary>Where it will come down: follows Tim for the first part of the windup, then stays.</summary>
        void Aim(float half)
        {
            if (stripe != null && Committed) return;
            _x = Mathf.Clamp(Tim.body.pos.x, zone.xMin + 0.7f, zone.xMax - 0.7f);
            _surf = Tim.body.grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(_x, Tim.body.pos.y + 0.1f);
            _top = _surf != null ? _surf.Top : body.pos.y - Over;
            if (half > 1f)
            {
                // three eggs, three marks, one under each
                for (int i = 0; i < 3; i++)
                {
                    float x = _x + (i - 1) * 2.1f; var r = new Rect(x - 0.6f, _top - 0.03f, 1.2f, Telegraphs.I ? Telegraphs.I.stripeHeight : 0.2f);
                    if (_eggs[i] == null) _eggs[i] = Telegraphs.I?.Stripe(x - 0.6f, x + 0.6f, _top, null); else Telegraphs.I.Place(_eggs[i], r, 26);
                    if (_falls[i] == null) _falls[i] = Telegraphs.I?.Column(x, 0.7f, _top, body.pos.y); else Telegraphs.I.Place(_falls[i], new Rect(x - 0.35f, _top, 0.7f, Mathf.Max(0.5f, body.pos.y - _top)), 6);
                }
                return;
            }
            Mark(_x - half, _x + half, _top, _surf);
            if (column == null) column = Telegraphs.I?.Column(_x, 1.1f, _top, body.pos.y);
            else Telegraphs.I.Place(column, new Rect(_x - 0.55f, _top, 1.1f, Mathf.Max(0.5f, body.pos.y - _top)), 6);
        }

        protected override void Act(float dt)
        {
            float k = stateT / WindupTime;
            switch (stateName)
            {
                case "windup":
                    Aim(0.75f); Pulse(k);
                    body.vel = new Vector2(Mathf.Clamp((_x - body.pos.x) * 8f, -9f, 9f), 0.5f);      // slides over the mark while the wings go up
                    fx.hold = new Vector2(0.94f, 1f + 0.12f * k);
                    if (stateT < WindupTime - 0.0005f) break;
                    EndWindup(); SetState("attack"); Play(data.id + "_dive"); fx.hold = new Vector2(0.85f, 1.2f);
                    Sfx.I?.Play("hen_dive", 0.9f, x: body.pos.x);
                    break;
                case "eggs":
                    Aim(2.6f); Pulse(k); for (int i = 0; i < 3; i++) { if (_eggs[i] != null) Telegraphs.I.Pulse(_eggs[i], k); if (_falls[i] != null) Telegraphs.I.Pulse(_falls[i], k); } body.vel = Vector2.zero;
                    if (stateT < WindupTime - 0.0005f) break;
                    EndWindup(); ClearMarks(); fx.outline = 0f;
                    for (int i = -1; i <= 1; i++)
                    {
                        var from = body.pos + new Vector2(i * 0.3f, 0.1f); float fly = Mathf.Sqrt(2f * Mathf.Max(0.5f, from.y - _top) / 14f);
                        Projectile.Lob(from, new Vector2((_x + i * 2.1f - from.x) / fly, 0f), 14f, data.attack2, this)
                            .Dress(Content.Spr("fire_egg"), 1f, at => { Fx.I?.Spawn("vfx_impact", at, 0f, 0.6f, 1, 24); Sfx.I?.Play("egg_crack", 0.7f, x: at.x); });
                    }
                    Sfx.I?.Play("hen_eggs", 0.8f, x: body.pos.x);
                    base.GoOn(); _cooldown = 1.2f;
                    break;
                case "attack":
                    Pulse(1f);
                    body.vel = new Vector2(Mathf.Clamp((_x - body.pos.x) * 10f, -6f, 6f), -19f);
                    if (!_hit && HitTim(new Rect(body.pos.x - 0.5f, body.pos.y - 0.1f, 1f, 1f), data.attack) != HitResult.Ignored) _hit = true;
                    if (!body.grounded && stateT < 1.2f) break;
                    Blaze.Put(body.pos.x - 1f, body.pos.x + 1f, body.pos.y, 1f, 6f, body.ground);
                    Fx.I?.Shake(0.22f, Vector2.down); Sfx.I?.Play("hen_land", 0.9f, x: body.pos.x);
                    for (int s = -1; s <= 1; s += 2) Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(s * 0.5f, 0f), 0f, 1f, s, 18);
                    body.vel = Vector2.zero; Punish(data.id + "_stuck"); fx.Squash(1.4f, 0.6f);
                    break;
                case "down":
                    if (!body.grounded) { if (stateT > 2f) GoOn(); break; }
                    body.vel.x = 0f;
                    if (!_down) { _down = true; stateT = 0f; fx.Squash(1.3f, 0.7f); } else if (stateT > 0.8f) GoOn();
                    break;
            }
        }

        // knocked out of the air it has to reach the floor and gather itself before it flies again
        protected override void OnRecoverFromHit()
        {
            bool wasUp = !body.grounded;
            base.OnRecoverFromHit();
            if (dead || stateName != "chase" || !wasUp) return;
            SetState("down"); Play(data.id + "_fall"); body.vel = new Vector2(0f, -2f); _down = false;
        }
    }
}
