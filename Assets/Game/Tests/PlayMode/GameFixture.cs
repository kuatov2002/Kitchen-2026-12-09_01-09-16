using System.Collections;
using System.IO;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>What the tests of the whole game share. Input goes through a
/// virtual gamepad, time is a fixed 60 fps step, saves live in a temporary folder.</summary>
public abstract class GameFixture : InputTestFixture
{
    protected const float F = 1f / 60f;
    protected Gamepad _pad;
    protected Player Tim => Combat.Player;
    protected Level L => Level.I;
    protected RunSave Run => Game.Run;

    protected static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
    protected static IEnumerator Seconds(float s) => Frames(Mathf.CeilToInt(s / F));
    protected void Down(UnityEngine.InputSystem.Controls.ButtonControl b) => Press(b, queueEventOnly: true);
    protected void Up(UnityEngine.InputSystem.Controls.ButtonControl b) => Release(b, queueEventOnly: true);
    protected IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl b, int hold = 2) { Down(b); yield return Frames(hold); Up(b); yield return Frames(2); }
    protected IEnumerator Until(System.Func<bool> ok, float seconds, System.Func<string> what) { for (int i = 0; i < seconds * 60 && !ok(); i++) yield return null; Assert.IsTrue(ok(), what()); }
    protected IEnumerator Until(System.Func<bool> ok, float seconds, string what) => Until(ok, seconds, () => what);

    protected IEnumerator Boot()
    {
        LogAssert.ignoreFailingMessages = false;
        BotHooks.Active = true; BotHooks.SuppressAutoStart = true;
        SaveSystem.Dir = Path.Combine(Application.temporaryCachePath, "kitchen-tests");
        if (Directory.Exists(SaveSystem.Dir)) Directory.Delete(SaveSystem.Dir, true);
        GameSettings.ResetDefaults();
        Game.SeedOverride = 5000;
        Time.captureDeltaTime = F;
        _pad = InputSystem.AddDevice<Gamepad>();
        yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
        yield return null;
    }

    /// <summary>A run in its first room. <paramref name="runs"/> runs behind: 0 is the teaching level.</summary>
    protected IEnumerator StartRun(int runs = 3, RoomType? with = null, System.Func<RoomTemplate, bool> room = null)
    {
        yield return Boot();
        // a seed whose level has the room the test is about, and starts in a flat room: the tests put beasts a few units from Tim
        {
            var b = Content.Biome("cellar");
            for (int s = 5000; ; s++)
            {
                Assert.Less(s, 5400, "no level with " + with);
                var l = LevelGenerator.Generate("cellar", Content.Rooms("cellar"), b.graphs, Level.Seed(new RunSave { seed = s + runs + 1 }, b));
                if ((with == null || l.rooms.Any(r => r.type == with)) && (room == null || l.rooms.Any(r => room(r.template))) && l.rooms[0].template.name is "start" or "start_board") { Game.SeedOverride = s; break; }
            }
        }
        Game.Meta = Game.Fresh();
        Game.Meta.runs = runs;
        foreach (var t in new[] { "campfire", "chest", "guest", "merchant", "larder", "lift", "hatch", "vip" }) Game.Meta.SetFlag("used:" + t);
        Game.I.StartRun();
        yield return Until(() => Level.I && !Game.I.Busy, 3f, "the biome is built");
        CombatLog.Begin();
        yield return Until(() => Tim.Grounded, 2f, "Tim stands");
        yield return Frames(5);
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        Time.captureDeltaTime = 0f; SaveSystem.Dir = null; Game.SeedOverride = 0;
        BotHooks.Active = false; BotHooks.SuppressAutoStart = false;
        GameSettings.ResetDefaults(); CombatLog.Enabled = false;
        yield return null;
    }

    protected Level.Room RoomOf(RoomType t) => L.rooms.First(r => r.node.type == t);
    protected T Find<T>() where T : Thing => L.things.OfType<T>().First(t => !t.gone);

    protected IEnumerator GoTo(Thing t, float dx = -1f)
    {
        Tim.Relocate(t.pos + new Vector2(dx, 0.1f));
        yield return Frames(30);
    }

    protected IEnumerator GoOut() { yield return GoTo(Find<WayOut>(), 0f); yield return Tap(_pad.buttonEast); }

    protected Enemy Beast(string id, float dx, bool dummy = true, float hp = 9999f)
    {
        var e = EnemyPool.I.Take(Content.Enemy(id));
        e.zone = new Rect(Tim.body.pos.x - 60f, Tim.body.pos.y - 20f, 120f, 60f); e.elite = false; e.spawnId = -1; e.facing = -1;
        e.Init(Tim.body.pos + new Vector2(dx, 0.05f)); e.dummy = dummy; e.hp = hp;
        return e;
    }

    protected void Cook(string id, int rarity = 0) => Cookbook.Take(Run, new RunDish { id = id, rarity = rarity }, Content.I.dishes);
}
