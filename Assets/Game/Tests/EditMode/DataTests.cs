using System.IO;
using System.Linq;
using Kitchen;
using Kitchen.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class DataTests
{
    static T Load<T>(string p) where T : Object => AssetDatabase.LoadAssetAtPath<T>(p);
    static AnimLibrary Lib => Load<AnimLibrary>(GameReadyImporter.LibraryPath);

    static AttackData[] EnemyAttacks() => new[]
    {
        Load<AttackData>("Assets/Game/Data/Attacks/slime-plop.asset"),
        Load<AttackData>("Assets/Game/Data/Attacks/toad-exhale.asset"),
        Load<AttackData>("Assets/Game/Data/Attacks/mole-undermine.asset"),
        Load<AttackData>("Assets/Game/Data/Attacks/test-projectile.asset"),
        Load<AttackData>("Assets/Game/Data/Attacks/mole-clod.asset"),
    };

    [TearDown] public void Reset() => GameSettings.ResetDefaults();

    [Test]
    public void EnemyWindupsAreAtLeastHalfASecond_EliteAtLeast08()
    {
        foreach (var a in EnemyAttacks())
        {
            Assert.IsNotNull(a);
            Assert.GreaterOrEqual(a.windup, a.elite ? 0.8f : 0.5f, a.name);
        }
    }

    [Test]
    public void AssistMultipliesEveryWindup([Values(1f, 1.25f, 1.5f)] float mult)
    {
        GameSettings.TelegraphMult = mult;
        foreach (var a in EnemyAttacks()) Assert.AreEqual(a.windup * mult, a.Windup, 1e-5f, a.name);
    }

    [Test]
    public void ToadWindupIs08_SlimeAndMole05_FromWiki()
    {
        var e = EnemyAttacks();
        Assert.AreEqual(0.5f, e[0].windup, 1e-4f);
        Assert.AreEqual(0.8f, e[1].windup, 1e-4f);
        Assert.AreEqual(0.5f, e[2].windup, 1e-4f);
        Assert.AreEqual(0.6f, e[0].punishWindow, 1e-4f);
        Assert.AreEqual(1.0f, e[1].punishWindow, 1e-4f);
        Assert.AreEqual(0.8f, e[2].punishWindow, 1e-4f);
    }

    [Test]
    public void PanAttack1_ContactAt134ms_Total469ms_FromAnimationData()
    {
        var a = Lib.Get("tim_pan-attack-1");
        Assert.AreEqual(0.134f, a.HitTime, 0.0005f);
        Assert.AreEqual(0.469f, a.Duration, 0.0005f);
        var atk = Load<AttackData>("Assets/Game/Data/Attacks/pan-1.asset");
        Assert.AreEqual("tim_pan-attack-1", atk.anim);
    }

    [Test]
    public void HitStopFramesWithinLimits()
    {
        string[] light = { "pan-1", "pan-2", "pan-toss" };
        string[] heavy = { "pan-3", "plop", "pan-counter" };
        foreach (var n in light)
        {
            var a = Load<AttackData>($"Assets/Game/Data/Attacks/{n}.asset");
            Assert.That(a.hitstopFrames, Is.InRange(3, 6), n);
        }
        var p1 = Load<AttackData>("Assets/Game/Data/Attacks/pan-1.asset");
        foreach (var n in heavy)
        {
            var a = Load<AttackData>($"Assets/Game/Data/Attacks/{n}.asset");
            Assert.That(a.hitstopFrames, Is.GreaterThan(p1.hitstopFrames), n + " is heavier than the first hit");
            Assert.That(a.hitstopFrames, Is.InRange(6, 10), n);
        }
        var f = Load<FeelSettings>("Assets/Game/Data/FeelSettings.asset");
        Assert.That(f.killExtraHitstopFrames, Is.InRange(2, 6), "kill adds a short extra pause");
    }

    [Test]
    public void ImporterReadsApprovedSheetsFromTheWiki()
    {
        var run = Lib.Get("tim_run");
        Assert.IsTrue(run.approved);
        Assert.AreEqual(8, run.frames.Length);
        Assert.IsTrue(run.frameMs.All(m => m == 83));
        Assert.IsTrue(run.loop);
        Assert.AreEqual(0.5f, run.pivotNorm.x, 1e-3f);
        Assert.AreEqual(GameReadyImporter.BasePpu, run.frames[0].pixelsPerUnit, 1e-3f);
        Assert.AreEqual(1.8f, 360f / run.frames[0].pixelsPerUnit, 1e-3f, "Tim is 1.8 units tall");
        var impact = Lib.Get("vfx_impact");
        Assert.IsTrue(impact.approved);
        Assert.AreEqual(5, impact.frames.Length);
        var crab = Lib.Get("crab-foreman_claw-slam");
        Assert.AreEqual(4, crab.hitFrame);
        Assert.AreEqual(2f, crab.worldScale, 1e-4f);
        Assert.AreEqual(100f, crab.frames[0].pixelsPerUnit, 1e-3f, "world_scale 2 halves the PPU");
        Assert.IsTrue(File.Exists(Path.Combine(GameReadyImporter.CopyDir, "tim/pan/tim_run_sheet__approved.png")));
    }

    [Test]
    public void ApprovedSheetReplacesPlaceholderWithTheSameName()
    {
        // every approved animation wins over a placeholder of the same name, and placeholders fill the rest
        foreach (var a in Lib.anims)
        {
            bool approvedExists = Directory.GetFiles(GameReadyImporter.WikiDir, a.animName + "__approved.json", SearchOption.AllDirectories).Length > 0;
            Assert.AreEqual(approvedExists, a.approved, a.animName);
        }
        Assert.IsFalse(Lib.Get("tim_pan-attack-1").approved, "attack is a placeholder until its approved sheet lands");
    }

    [Test]
    public void AllAnimationsTheGameUsesExist()
    {
        string[] used =
        {
            "tim_idle", "tim_run", "tim_jump-rise", "tim_jump-fall", "tim_pan-attack-1", "tim_pan-attack-2", "tim_pan-attack-3",
            "tim_plop-dive", "tim_plop-land", "tim_bong", "tim_bong-hit", "tim_roll", "tim_hurt", "tim_snack", "tim_death",
            "truffle-slime_hop", "truffle-slime_death", "truffle-slime_notice", "truffle-slime_windup", "truffle-slime_leap",
            "truffle-slime_pancake", "truffle-slime_hurt", "spore-toad_idle", "spore-toad_inflate", "spore-toad_release",
            "spore-toad_notice", "spore-toad_deflate", "spore-toad_hurt", "spore-toad_death", "moss-mole_dig", "moss-mole_notice",
            "moss-mole_burrow", "moss-mole_mound", "moss-mole_emerge", "moss-mole_stunned", "moss-mole_hurt", "vfx_impact",
            "vfx_pop-cloud", "vfx_dust", "vfx_stun-stars", "vfx_spore-cloud", "vfx_spore-puff", "vfx_dirt"
        };
        foreach (var n in used) Assert.IsTrue(Lib.anims.Any(a => a.animName == n), n);
    }

    [Test]
    public void SynthClipsHave5msFades()
    {
        foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxSynth.Dir }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (p.Contains("ambient")) continue;
            var bytes = File.ReadAllBytes(p);
            short first = System.BitConverter.ToInt16(bytes, 44);
            short last = System.BitConverter.ToInt16(bytes, bytes.Length - 2);
            Assert.LessOrEqual(Mathf.Abs(first), 200, p);
            Assert.LessOrEqual(Mathf.Abs(last), 200, p);
        }
    }

    [Test]
    public void MixerHasMusicSfxAmbient()
    {
        var m = Load<UnityEngine.Audio.AudioMixer>(MixerBuilder.Path);
        foreach (var g in new[] { "Music", "SFX", "Ambient" }) Assert.IsNotEmpty(m.FindMatchingGroups("Master/" + g), g);
    }
}
