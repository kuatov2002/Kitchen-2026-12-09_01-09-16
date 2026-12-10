using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kitchen.EditorTools
{
    /// <summary>Creates the ScriptableObject content: feel settings, attacks, enemies, the room's waves.
    /// Existing assets keep their (possibly live-tuned) values unless resetData is true.</summary>
    public static class DataBuilder
    {
        const string Dir = "Assets/Game/Data";

        public class Set
        {
            public FeelSettings feel;
            public AttackData pan1, pan2, pan3, plop, slimePlop, toadExhale, moleUndermine, moleClod, testProjectile, counter, toss;
            public EnemyData slime, toad, mole;
            public RoomData room;
        }

        static T Get<T>(string name, bool reset, out bool fresh) where T : ScriptableObject
        {
            string p = $"{Dir}/{name}.asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(p);
            fresh = a == null || reset;
            if (a == null) { a = ScriptableObject.CreateInstance<T>(); a.name = Path.GetFileName(name); AssetDatabase.CreateAsset(a, p); }
            return a;
        }

        public static Set Build(bool reset)
        {
            Directory.CreateDirectory(Dir + "/Attacks");
            Directory.CreateDirectory(Dir + "/Enemies");
            var s = new Set();
            s.feel = Get<FeelSettings>("FeelSettings", reset, out bool f);
            if (f) { var fresh = ScriptableObject.CreateInstance<FeelSettings>(); EditorUtility.CopySerialized(fresh, s.feel); Object.DestroyImmediate(fresh); s.feel.name = "FeelSettings"; }

            // ---- Tim's pan: hit frames come from the animation data (attack 1: 134 ms of 469 ms)
            s.pan1 = Atk("Attacks/pan-1", reset, a =>
            {
                a.anim = "tim_pan-attack-1"; a.activeMs = 100; a.comboFromMs = 200;
                a.damage = 10; a.hitstopFrames = 4; a.knockDistance = 0.55f; a.knockTime = 0.16f; a.stun = 0.28f;
                a.hitboxOffset = new Vector2(1.0f, 0.95f); a.hitboxSize = new Vector2(1.9f, 1.6f);
                a.lungeDistance = 0.25f; a.lungeMs = 120; a.magnetRange = 1.9f;
                a.shake = 0.22f; a.rumbleLow = 0.15f; a.rumbleHigh = 0.35f; a.rumbleTime = 0.08f;
                a.swingSfx = "swing"; a.hitSfx = "pan_bong"; a.bodySfx = "body_thud"; a.missSfx = "miss";
            });
            s.pan2 = Atk("Attacks/pan-2", reset, a =>
            {
                a.anim = "tim_pan-attack-2"; a.activeMs = 100; a.comboFromMs = 200;
                a.damage = 12; a.hitstopFrames = 5; a.knockDistance = 0.65f; a.knockTime = 0.17f; a.stun = 0.3f;
                a.hitboxOffset = new Vector2(1.0f, 1.0f); a.hitboxSize = new Vector2(1.9f, 1.8f);
                a.lungeDistance = 0.3f; a.lungeMs = 120; a.magnetRange = 1.9f;
                a.shake = 0.26f; a.rumbleLow = 0.2f; a.rumbleHigh = 0.4f; a.rumbleTime = 0.09f;
                a.swingSfx = "swing"; a.hitSfx = "pan_bong"; a.bodySfx = "body_thud"; a.missSfx = "miss";
            });
            s.pan3 = Atk("Attacks/pan-3", reset, a =>
            {
                a.anim = "tim_pan-attack-3"; a.activeMs = 100; a.comboFromMs = 9999;
                a.damage = 20; a.hitstopFrames = 7; a.knockDistance = 1.5f; a.knockTime = 0.26f; a.stun = 0.9f; a.stunsHeavy = true; a.power = 1; a.bowls = true;
                a.hitboxOffset = new Vector2(1.05f, 0.8f); a.hitboxSize = new Vector2(2.1f, 1.9f);
                a.lungeDistance = 0.4f; a.lungeMs = 150; a.magnetRange = 2.0f;
                a.shake = 0.45f; a.rumbleLow = 0.5f; a.rumbleHigh = 0.8f; a.rumbleTime = 0.16f;
                a.swingSfx = "swing_heavy"; a.hitSfx = "pan_bong_heavy"; a.bodySfx = "body_thud_heavy"; a.missSfx = "miss";
            });
            s.plop = Atk("Attacks/plop", reset, a =>
            {
                a.anim = "tim_plop-land"; a.activeMs = 60;
                a.damage = 16; a.hitstopFrames = 8; a.knockDistance = 0.9f; a.knockTime = 0.22f; a.stun = 1.0f; a.stunsHeavy = true; a.power = 2;
                a.hitboxOffset = new Vector2(0f, 0.45f); a.hitboxSize = new Vector2(3.0f, 1.1f);
                a.shake = 0.6f; a.rumbleLow = 0.6f; a.rumbleHigh = 0.9f; a.rumbleTime = 0.2f;
                a.swingSfx = "swing_heavy"; a.hitSfx = "pan_bong_heavy"; a.bodySfx = "body_thud_heavy"; a.missSfx = "miss";
            });
            // the answer: after a defended attack. The quick overhand swing with a heavy's weight, flies to the attacker
            s.counter = Atk("Attacks/pan-counter", reset, a =>
            {
                a.anim = "tim_pan-attack-1"; a.activeMs = 100; a.comboFromMs = 300;
                a.damage = 24; a.hitstopFrames = 7; a.knockDistance = 1.5f; a.knockTime = 0.26f; a.stun = 1.0f; a.stunsHeavy = true; a.power = 3; a.bowls = true;
                a.hitboxOffset = new Vector2(1.1f, 0.9f); a.hitboxSize = new Vector2(2.2f, 1.9f);
                a.lungeDistance = 0.5f; a.lungeMs = 125; a.magnetRange = 3f;
                a.shake = 0.5f; a.rumbleLow = 0.5f; a.rumbleHigh = 0.9f; a.rumbleTime = 0.18f;
                a.swingSfx = "swing_heavy"; a.hitSfx = "pan_bong_heavy"; a.bodySfx = "body_thud_heavy"; a.missSfx = "miss";
            });
            // the toss: the low-to-high backhand with the stick up; light enemies fly, heavy ones only take the hit
            s.toss = Atk("Attacks/pan-toss", reset, a =>
            {
                a.anim = "tim_pan-attack-2"; a.activeMs = 100; a.comboFromMs = 234;
                a.damage = 10; a.hitstopFrames = 5; a.knockDistance = 0.15f; a.knockTime = 0.2f; a.stun = 0.75f; a.power = 1; a.launch = 11.5f;
                a.hitboxOffset = new Vector2(0.9f, 1.2f); a.hitboxSize = new Vector2(1.9f, 2.4f);
                a.lungeDistance = 0.3f; a.lungeMs = 120; a.magnetRange = 1.9f;
                a.shake = 0.3f; a.rumbleLow = 0.3f; a.rumbleHigh = 0.5f; a.rumbleTime = 0.1f;
                a.swingSfx = "swing"; a.hitSfx = "pan_bong"; a.bodySfx = "body_thud"; a.missSfx = "miss";
            });
            // ---- enemy attacks: windups live in data and are multiplied by the assist
            s.slimePlop = Atk("Attacks/slime-plop", reset, a =>
            {
                a.anim = "truffle-slime_windup"; a.windup = 0.5f; a.punishWindow = 0.6f; a.warnSfx = "warn_slime"; a.blockable = true;
                a.damage = 12; a.knockDistance = 0.8f; a.knockTime = 0.2f; a.hitstopFrames = 6;
            });
            s.toadExhale = Atk("Attacks/toad-exhale", reset, a =>
            {
                a.anim = "spore-toad_inflate"; a.windup = 0.8f; a.punishWindow = 1.0f; a.warnSfx = "warn_toad"; a.blockable = true;
                a.damage = 18; a.knockDistance = 0.9f; a.knockTime = 0.22f; a.hitstopFrames = 6;
            });
            s.moleUndermine = Atk("Attacks/mole-undermine", reset, a =>
            {
                a.anim = "moss-mole_emerge"; a.windup = 0.5f; a.punishWindow = 1.1f; a.warnSfx = "warn_mole"; a.blockable = false;
                a.damage = 14; a.knockDistance = 0.6f; a.knockTime = 0.2f; a.hitstopFrames = 6;
            });
            s.moleClod = Atk("Attacks/mole-clod", reset, a =>
            {
                a.anim = "moss-mole_mound"; a.windup = 0.7f; a.warnSfx = "warn_mole"; a.blockable = true;
                a.damage = 10; a.knockDistance = 0.5f; a.knockTime = 0.15f; a.hitstopFrames = 5;
            });
            s.testProjectile = Atk("Attacks/test-projectile", reset, a => { a.damage = 10; a.windup = 0.5f; a.warnSfx = "warn_slime"; a.blockable = true; });

            s.slime = En("Enemies/truffle-slime", reset, e =>
            {
                e.id = "truffle-slime"; e.hp = 46; e.weight = Weight.Light; e.moveSpeed = 2.5f; e.noticeRange = 7.5f; e.attackRange = 3.0f;
                e.bodySize = new Vector2(1.3f, 0.85f); e.attack = s.slimePlop; e.provision = 1;
            });
            s.toad = En("Enemies/spore-toad", reset, e =>
            {
                e.id = "spore-toad"; e.hp = 100; e.weight = Weight.Heavy; e.moveSpeed = 3.2f; e.noticeRange = 7f; e.attackRange = 3.1f;
                e.bodySize = new Vector2(1.5f, 1.25f); e.attack = s.toadExhale; e.provision = 1;
            });
            s.mole = En("Enemies/moss-mole", reset, e =>
            {
                e.id = "moss-mole"; e.hp = 40; e.weight = Weight.Light; e.moveSpeed = 3.4f; e.noticeRange = 9f; e.attackRange = 0.2f;
                e.bodySize = new Vector2(1.1f, 1.0f); e.attack = s.moleUndermine; e.provision = 1;
            });

            s.room = Get<RoomData>("CellarRoom", reset, out bool rf);
            if (rf)
            {
                s.room.waves.Clear();
                s.room.waves.Add(W("Слизни", (s.slime, -1.5f, 0f, -1), (s.slime, 2.5f, 0f, -1), (s.slime, 6f, 0f, -1)));
                s.room.waves.Add(W("Жаба", (s.toad, 4f, 0f, -1)));
                s.room.waves.Add(W("Кроты", (s.mole, -2f, 0f, 1), (s.mole, 4.5f, 0f, -1)));
                s.room.waves.Add(W("Смешанная", (s.slime, 2f, 0f, -1), (s.mole, -3f, 0f, 1), (s.slime, -9f, RoomLayout.ShelfLow.yMax, 1), (s.toad, 6f, 0f, -1)));
                s.room.waves[3].spawns[2].late = s.room.waves[3].spawns[3].late = true;   // in two groups: four at once was a wall for a newcomer
                EditorUtility.SetDirty(s.room);
            }
            EditorUtility.SetDirty(s.feel);
            AssetDatabase.SaveAssets();
            return s;
        }

        static Wave W(string name, params (EnemyData e, float x, float y, int f)[] spawns)
        {
            var w = new Wave { name = name };
            foreach (var sp in spawns) w.spawns.Add(new SpawnEntry { enemy = sp.e, position = new Vector2(sp.x, sp.y), facing = sp.f });
            return w;
        }

        internal static AttackData Atk(string n, bool reset, System.Action<AttackData> set)
        {
            var a = Get<AttackData>(n, reset, out bool fresh);
            if (fresh) { set(a); EditorUtility.SetDirty(a); }
            return a;
        }

        internal static EnemyData En(string n, bool reset, System.Action<EnemyData> set)
        {
            var e = Get<EnemyData>(n, reset, out bool fresh);
            if (fresh) { set(e); EditorUtility.SetDirty(e); }
            return e;
        }
    }
}
