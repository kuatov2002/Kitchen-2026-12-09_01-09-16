using UnityEngine;

namespace Kitchen
{
    /// <summary>What all bosses share (wiki entities/bosses): light blows never move them, each new phase opens with a pause without
    /// attacks, a spent boss can be dazed by the answer and the plop. Statuses work on them, but never hold them.</summary>
    public abstract class Boss : Beast
    {
        public int Phase { get; private set; } = 1;
        protected abstract float[] PhaseAt { get; }       // shares of health where the next phase begins
        protected abstract void Choose(float dt);         // nothing is going on: pick what to do next
        protected abstract void PhaseBegan(int phase);
        protected virtual float ReactTime => 1.1f;
        protected virtual bool Guarded => false;          // behind a door or a shield: blows only clank
        public override bool IsBoss => true;
        public bool Awake0 { get; private set; }          // the fight has begun: the health bar shows
        public float MaxHp { get; private set; }
        protected override bool PopsItself => true;
        protected float openFor = 1.2f;                   // how long it stays open after this attack
        protected Rect Field => zone;
        /// <summary>How long this attack winds up; the warning that sounds is this attack's.</summary>
        protected float Windup(AttackData a) { voiced = a; return Mathf.Max(EliteWindup, a.windup) * GameSettings.TelegraphMult; }

        protected override void OnInit() { base.OnInit(); Phase = 1; Awake0 = false; MaxHp = hp; if (Hud.I) Hud.I.boss = this; }
        protected override float NoticeTime => ReactTime;
        protected override string NoticeAnim => data.id + "_react";
        protected override void Notice() { base.Notice(); Awake0 = true; Sfx.I?.Play("boss_roar", 1f, x: body.pos.x); Fx.I?.Shake(0.4f, Vector2.up); }
        protected override void GoOn() { SetState("chase"); Play(IdleAnim); }
        protected override void Chase(float dt) => Choose(dt);

        protected override void Think(float dt)
        {
            // the punish window is the boss's own: every attack leaves it open for a different time
            if (stateName == "punish" && stateT >= openFor) { EndPunish(); _cooldown = 0.35f; fx.hold = Vector2.one; GoOn(); }
            if (stateName == "react" && stateT >= ReactTime) { PhaseBegan(Phase); if (stateName == "react") GoOn(); }
            if (stateName is "punish" or "react") { body.vel.x = 0f; Gravity(dt); Arena.I.Move(body, body.vel * dt); return; }
            if (Phase >= 3 && stateName == "chase") _cooldown -= dt * 0.45f;      // the last phase breathes less between attacks: no empty stretches
            base.Think(dt);
        }

        protected void Open(string pose, float time) { openFor = time; Punish(pose); }

        public override HitResult TakeHit(in HitInfo h)
        {
            if (dead || !Targetable) return HitResult.Ignored;
            if (Guarded)
            {
                fx.Squash(0.98f, 1.02f); Sfx.I?.Play("armor_clank", 0.8f, 0.8f, x: body.pos.x); Fx.I?.Spawn("vfx_dust", h.point, 0f, 0.7f, -(int)Mathf.Sign(h.dir == 0f ? 1f : h.dir), 45);
                Bounced = true;
                return HitResult.Hit;
            }
            Bounced = false;
            float dealt = h.damage;
            if (h.attack && h.attack.cuts > 0) { dealt *= 1f + 0.08f * status.Cuts; status.Cut(h.attack.cuts); }
            if (h.team == Team.Player) dealt = DishEffects.DamageTo(this, dealt * status.Shatter());
            Direct = true; Wound(dealt); Direct = false;
            if (h.hitstopFrames > 1) { if (InWindup) fx.Glint(0.06f); else fx.Flash(F.impactFlashFrames); fx.Squash(1.03f, 0.97f); }      // a stream of small blows must not bleach what he is about to do
            if (hp <= 0f) { Die(h); return HitResult.Killed; }
            if (InPunish && h.power >= 2) { openFor = Mathf.Max(openFor, stateT + Mathf.Max(0.6f, h.source is "utensil" ? h.stun : 0f)); fx.Squash(1.1f, 0.88f); }
            NextPhase();
            return HitResult.Hit;
        }

        float _glintT = -99f;
        public override void Scald(float dmg)
        {
            if (dead || Guarded) return;
            Wound(DishEffects.DamageTo(this, DishEffects.Spice(dmg))); if (GameTime.Now - _glintT > 0.5f) { _glintT = GameTime.Now; fx.Glint(0.06f); }
            if (hp <= 0f) Die(new HitInfo { team = Team.Player, dir = -facing, knockDistance = 0.1f, knockTime = 0.1f }); else NextPhase();
        }

        void NextPhase()
        {
            if (Phase > PhaseAt.Length || hp > MaxHp * PhaseAt[Phase - 1]) return;
            Phase++;
            Interrupt(); OnInterrupted(); EndPunish();
            SetState("react"); Play(data.id + "_react"); fx.Squash(1.15f, 0.85f);
            Sfx.I?.Play("boss_roar", 1f, 1f + 0.1f * Phase, x: body.pos.x); Fx.I?.Shake(0.5f, Vector2.up); TimeManager.I?.HitStop(8);
            if (CombatLog.Enabled) CombatLog.Add(data.id, "phase " + Phase);
        }

        public override void StunFor(float t) { }
        public override void Freeze() { }
        public override void Lose() { }
        protected override void OnRecoverFromHit() { }
    }
}
