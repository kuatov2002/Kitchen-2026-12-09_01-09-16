using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Kitchen.EditorTools
{
    /// <summary>Builds Assets/Scenes/Game.unity: the one scene of the game. Places themselves are built at run time.</summary>
    public static class GameSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";

        [MenuItem("Kitchen/Build game scene")]
        public static void BuildMenu() => Build();

        public static string Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameReadyImporter.Rebuild();
            var mixer = MixerBuilder.Ensure();
            var lib = AssetDatabase.LoadAssetAtPath<AnimLibrary>(GameReadyImporter.LibraryPath);
            var mats = SceneBuilder.Materials();
            var d = DataBuilder.Build(false);
            var content = ContentBuilder.Build(d);
            Sprite Pic(string n) => content.sprites.Find(s => s.name == n);

            // ---------------------------------------------------------------- camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = LevelCamera.Size; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = SceneBuilder.Hex("#150c18");
            cam.transform.position = new Vector3(0f, 0f, -10f);
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>(); urp.renderPostProcessing = false; urp.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>().IgnoreTimeScale = true;
            var rig = new GameObject("LevelCamera").AddComponent<LevelCamera>();
            var vcam = new GameObject("Cam").AddComponent<CinemachineCamera>(); vcam.transform.SetParent(rig.transform);
            vcam.Lens = new LensSettings { OrthographicSize = LevelCamera.Size, NearClipPlane = -1, FarClipPlane = 100 };
            vcam.gameObject.AddComponent<CinemachineImpulseListener>();
            rig.cam = vcam;

            // ---------------------------------------------------------------- systems
            var sys = new GameObject("Systems");
            sys.AddComponent<TimeManager>(); sys.AddComponent<Arena>();
            var fxGo = new GameObject("Fx");
            var fx = fxGo.AddComponent<Fx>(); fx.library = lib; fx.spriteMaterial = mats.sprite; fx.prewarm = 80;
            var imp = fxGo.AddComponent<CinemachineImpulseSource>();
            imp.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion; imp.ImpulseDefinition.ImpulseDuration = 0.2f;
            imp.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform; imp.DefaultVelocity = Vector3.down;
            fx.impulse = imp;
            var sfx = new GameObject("Sfx").AddComponent<Sfx>();
            sfx.clips = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxSynth.Dir }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            sfx.sfxGroup = MixerBuilder.Group(mixer, "SFX"); sfx.ambientGroup = MixerBuilder.Group(mixer, "Ambient"); sfx.musicGroup = MixerBuilder.Group(mixer, "Music");
            var tele = new GameObject("Telegraphs").AddComponent<Telegraphs>(); tele.white = SceneBuilder.Spr("props/white", 8f); tele.dangerMaterial = mats.danger;
            new GameObject("Floaters").AddComponent<Floaters>();

            // ---------------------------------------------------------------- Tim
            var timGo = new GameObject("Tim");
            var timSr = SceneBuilder.Child(timGo, "sprite", 20, mats.sprite);
            var tim = timGo.AddComponent<Player>();
            tim.lib = lib; tim.spriteRenderer = timSr; tim.combo = new[] { d.pan1, d.pan2, d.pan3 }; tim.plop = d.plop; tim.counter = d.counter; tim.toss = d.toss;
            timSr.sprite = lib.Get("tim_idle").frames[0];
            var packGo = new GameObject("Backpack"); packGo.transform.SetParent(timGo.transform, false);
            var pack = packGo.AddComponent<Backpack>(); pack.tim = tim; pack.sr = packGo.AddComponent<SpriteRenderer>(); pack.sr.sprite = Pic("backpack"); pack.sr.sharedMaterial = mats.sprite;
            rig.tim = tim;

            var pool = new GameObject("Enemies").AddComponent<EnemyPool>();
            // animations of beasts and weapons this stage does not have stay out of the build
            lib.anims = AssetDatabase.FindAssets("t:FrameAnim", new[] { "Assets/Game/Data/Anims" }).Select(g => AssetDatabase.LoadAssetAtPath<FrameAnim>(AssetDatabase.GUIDToAssetPath(g))).Where(a => Wanted(a.animName, content)).ToList();
            lib.Invalidate(); EditorUtility.SetDirty(lib);
            foreach (var e in content.enemies) pool.templates.Add(Beast(pool.transform, e, lib, mats.sprite, d));

            // ---------------------------------------------------------------- UI
            var ui = SceneBuilder.BuildUi(tim, out var fader, true);
            var hud = ui.GetComponentInChildren<Hud>();
            var hudRt = (RectTransform)hud.transform;
            hud.body = hud.gameObject;
            hud.hpText = Label(hudRt, new Vector2(160f, -86f));
            // the drawn ladle: the groove is a hole in the frame, the soup behind it has the groove's shape
            var size = new Vector2(520f, 520f * Pic("hud_ladle").rect.height / Pic("hud_ladle").rect.width);
            foreach (var img in hud.ladle.GetComponentsInChildren<Image>())
            {
                img.sprite = Pic(img.name == "frame" ? "hud_ladle" : "hud_soup");
                img.rectTransform.anchoredPosition = Vector2.zero; img.rectTransform.sizeDelta = size;
                if (img.name == "back") img.color = SceneBuilder.Hex("#24100e");
                if (img.name == "frame") img.color = SceneBuilder.Hex("#b08a80");      // the wood steps back: the soup is what is read
            }
            hud.soup = SceneBuilder.Hex("#ffb02e"); hud.fillMin = 0.13f; hud.fillMax = 0.965f;
            hud.basketFull = Pic("basket"); hud.basketEmpty = Pic("hud_basket_empty");
            foreach (var b in hud.baskets) { b.sprite = hud.basketFull; b.preserveAspect = true; }
            hud.filling.gameObject.SetActive(false);
            hud.gadgets = new HudGadget[2];
            for (int i = 0; i < 2; i++)
            {
                var rt = new GameObject("Gadget" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(hudRt, false); rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(52f + i * 124f, -948f); rt.sizeDelta = new Vector2(104f, 104f);
                var g = rt.gameObject.AddComponent<HudGadget>(); g.tim = tim; g.slot = i;
                g.dim = Picture(rt, new Color(0.35f, 0.3f, 0.36f, 0.8f)); g.full = Picture(rt, Color.white);
                g.full.type = Image.Type.Filled; g.full.fillMethod = Image.FillMethod.Vertical; g.full.fillOrigin = (int)Image.OriginVertical.Bottom;
                hud.gadgets[i] = g;
            }
            // the boss's wooden board, bottom middle: the fill lies behind the frame
            var bar = new GameObject("BossBar", typeof(RectTransform)).GetComponent<RectTransform>();
            bar.SetParent(ui.transform, false); bar.SetAsFirstSibling(); bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0f); bar.pivot = new Vector2(0.5f, 0.5f); bar.sizeDelta = new Vector2(980f, 84f); bar.anchoredPosition = new Vector2(0f, -90f);
            Image Layer(string n, Color col, Vector2 sz, Sprite sp) { var i = Picture(bar, col); i.name = n; i.enabled = true; i.preserveAspect = false; i.sprite = sp; i.rectTransform.anchorMin = i.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); i.rectTransform.sizeDelta = sz; i.rectTransform.anchoredPosition = Vector2.zero; return i; }
            Layer("frame", Color.white, new Vector2(980f, 84f), Pic("hud_boss"));      // its groove is drawn dark: the fill lies in it
            hud.bossFill = Layer("fill", SceneBuilder.Hex("#d9562b"), new Vector2(768f, 34f), SceneBuilder.Spr("props/white", 8f));
            hud.bossFill.type = Image.Type.Filled; hud.bossFill.fillMethod = Image.FillMethod.Horizontal;
            hud.bossBar = bar; bar.gameObject.SetActive(false);
            var num = new GameObject("DamageNumbers", typeof(RectTransform)); num.transform.SetParent(ui.transform, false);
            SceneBuilder.Stretch((RectTransform)num.transform); num.transform.SetAsFirstSibling(); num.AddComponent<DamageNumbers>();

            // ---------------------------------------------------------------- the game
            var world = sys.AddComponent<CombatWorld>();
            world.feel = d.feel; world.tim = tim; world.spriteMaterial = mats.sprite; world.loadPlayerSettings = false;
            var provision = SceneBuilder.Spr("props/provision");
            content.sprites.Add(provision); content.sprites.Add(SceneBuilder.Spr("props/cleaver")); EditorUtility.SetDirty(content);
            world.provisionSprite = provision; world.glowSprite = SceneBuilder.Spr("props/glow"); world.projectileSprite = SceneBuilder.Spr("props/white", 8f); world.clodSprite = SceneBuilder.Spr("props/clod");
            var game = sys.AddComponent<Game>();
            game.content = content; game.tim = tim; game.fader = fader; game.canvas = ui.GetComponent<Canvas>(); game.hud = hud;

            EnsureIncluded("Kitchen/Level", "Kitchen/Sprite", "Kitchen/Danger");
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            return ScenePath;
        }

        static bool Wanted(string anim, Content c)
        {
            string who = anim.Split('_')[0];
            if (who == "tim") { string w = anim.Split('_')[1]; return w is not ("siphon" or "pin" or "mill" or "peel") || c.weapons.Any(x => x.prefix == "tim_" + w + "_"); }
            return who == "vfx" || c.enemies.Any(e => e.id == who) || AssetDatabase.LoadAssetAtPath<EnemyData>($"Assets/Game/Data/Enemies/{who}.asset") == null;
        }

        static Enemy Beast(Transform root, EnemyData e, AnimLibrary lib, Material mat, DataBuilder.Set d)
        {
            AttackData A(string n) => AssetDatabase.LoadAssetAtPath<AttackData>($"Assets/Game/Data/Attacks/{n}.asset");
            switch (e.id)
            {
                case "puffball-mouse": return SceneBuilder.MakeEnemy<Mouse>(root, e.id, e, lib, mat, 13);
                case "crayfish": return SceneBuilder.MakeEnemy<Crayfish>(root, e.id, e, lib, mat, 12);
                case "eel": return SceneBuilder.MakeEnemy<Eel>(root, e.id, e, lib, mat, 14);
                case "angler": return SceneBuilder.MakeEnemy<Angler>(root, e.id, e, lib, mat, 11);
                case "bog-toad": return SceneBuilder.MakeEnemy<BogToad>(root, e.id, e, lib, mat, 11);
                case "rabbit": return SceneBuilder.MakeEnemy<Rabbit>(root, e.id, e, lib, mat, 12);
                case "shrimp": return SceneBuilder.MakeEnemy<Shrimp>(root, e.id, e, lib, mat, 13);
                case "moth": return SceneBuilder.MakeEnemy<Moth>(root, e.id, e, lib, mat, 14);
                case "frost-slime": return SceneBuilder.MakeEnemy<FrostSlime>(root, e.id, e, lib, mat, 12);
                case "snow-mole": return SceneBuilder.MakeEnemy<Mole>(root, e.id, e, lib, mat, 10);
                case "crab-foreman":
                    var cr = SceneBuilder.MakeEnemy<Crab>(root, e.id, e, lib, mat, 10);
                    cr.slam = A("crab-slam"); cr.roof = A("crab-roof"); cr.leap = A("crab-leap"); cr.helper = Content.Enemy("crayfish");
                    return cr;
                case "flytrap": return SceneBuilder.MakeEnemy<Flytrap>(root, e.id, e, lib, mat, 12);
                case "pepper-wasp": return SceneBuilder.MakeEnemy<Wasp>(root, e.id, e, lib, mat, 14);
                case "pumpkin-spider": return SceneBuilder.MakeEnemy<Spider>(root, e.id, e, lib, mat, 13);
                case "nectar-toad": return SceneBuilder.MakeEnemy<NectarToad>(root, e.id, e, lib, mat, 11);
                case "thorn-mole": var tm = SceneBuilder.MakeEnemy<Mole>(root, e.id, e, lib, mat, 10); tm.thorns = A("thorn-fan"); return tm;
                case "fat-slime": return SceneBuilder.MakeEnemy<FatSlime>(root, e.id, e, lib, mat, 12);
                case "fat-toad": return SceneBuilder.MakeEnemy<FatToad>(root, e.id, e, lib, mat, 11);
                case "fat-hen": return SceneBuilder.MakeEnemy<FatHen>(root, e.id, e, lib, mat, 12);
                case "tin-mouse": return SceneBuilder.MakeEnemy<TinMouse>(root, e.id, e, lib, mat, 13);
                case "soup-slime": return SceneBuilder.MakeEnemy<SoupSlime>(root, e.id, e, lib, mat, 12);
                case "soup-slime-small": var ss = SceneBuilder.MakeEnemy<SoupSlime>(root, e.id, e, lib, mat, 12); ss.small = true; return ss;
                case "sundew-matriarch":
                    var su = SceneBuilder.MakeEnemy<Sundew>(root, e.id, e, lib, mat, 10);
                    su.whip = A("sundew-whip"); su.vines = A("sundew-vines"); su.lunge = A("sundew-lunge"); su.helper = Content.Enemy("pumpkin-spider");
                    return su;
                case "glutton-king":
                    var gk = SceneBuilder.MakeEnemy<King>(root, e.id, e, lib, mat, 10);
                    gk.ladle = A("king-ladle"); gk.inhale = A("king-inhale"); gk.helpers = new[] { Content.Enemy("soup-slime"), Content.Enemy("tin-mouse"), Content.Enemy("fat-slime") };
                    return gk;
                case "icicle-mammoth":
                    var ma = SceneBuilder.MakeEnemy<Mammoth>(root, e.id, e, lib, mat, 10);
                    ma.icicle = A("mammoth-icicle"); ma.roar = A("mammoth-roar"); ma.stomp = A("mammoth-stomp"); ma.sulk = A("mammoth-sulk");
                    return ma;
                case "truffle-slime":
                case "honey-slime":
                    return SceneBuilder.MakeEnemy<Slime>(root, e.id, e, lib, mat, 12);
                case "spore-toad":
                    var t = SceneBuilder.MakeEnemy<Toad>(root, e.id, e, lib, mat, 11);
                    t.flySprite0 = SceneBuilder.Spr("props/fly_0"); t.flySprite1 = SceneBuilder.Spr("props/fly_1"); t.tongueSprite = SceneBuilder.Spr("props/tongue"); t.spriteMaterial = mat;
                    return t;
                case "moss-mole":
                    var m = SceneBuilder.MakeEnemy<Mole>(root, e.id, e, lib, mat, 10); m.clod = d.moleClod;
                    return m;
                case "ash-mouse": return SceneBuilder.MakeEnemy<Mouse>(root, e.id, e, lib, mat, 13);
                case "oven-salamander": return SceneBuilder.MakeEnemy<Salamander>(root, e.id, e, lib, mat, 12);
                case "fire-hen": return SceneBuilder.MakeEnemy<Hen>(root, e.id, e, lib, mat, 14);
                case "dough-toad": return SceneBuilder.MakeEnemy<DoughToad>(root, e.id, e, lib, mat, 11);
                case "oven-basilisk":
                    var b = SceneBuilder.MakeEnemy<Basilisk>(root, e.id, e, lib, mat, 10);
                    b.tail = A("basilisk-tail"); b.breath = A("basilisk-heat"); b.gaze = A("basilisk-gaze");
                    return b;
                default: throw new System.Exception("no class for " + e.id);
            }
        }

        static Image Picture(RectTransform p, Color c)
        {
            var go = new GameObject("pic", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(p, false); SceneBuilder.Stretch((RectTransform)go.transform);
            var i = go.GetComponent<Image>(); i.color = c; i.raycastTarget = false; i.preserveAspect = true; i.enabled = false;
            return i;
        }

        static Text Label(RectTransform p, Vector2 pos)
        {
            var go = new GameObject("hp", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(p, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(240f, 44f);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = 28; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(1f, 0.957f, 0.878f); t.enabled = false;
            return t;
        }

        /// <summary>Shaders that only code asks for must be named, or a build drops them.</summary>
        static void EnsureIncluded(params string[] names)
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                bool has = !s;
                for (int i = 0; i < arr.arraySize; i++) has |= arr.GetArrayElementAtIndex(i).objectReferenceValue == s;
                if (has) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = s;
            }
            so.ApplyModifiedProperties();
        }
    }
}
