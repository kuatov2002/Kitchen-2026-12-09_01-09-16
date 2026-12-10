using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Kitchen.EditorTools
{
    /// <summary>Builds the combat prototype scene and its data from code, so the whole room is reproducible.
    /// Run: Kitchen/Build combat scene (or `unity command script run` on AgentScripts).</summary>
    public static class SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/CombatPrototype.unity";
        const string DataDir = "Assets/Game/Data";
        const string P = "Assets/Game/Art/Placeholders";

        [MenuItem("Kitchen/Build combat scene")]
        public static void BuildMenu() => Build(false);

        public static string Build(bool resetData)
        {
            // new scene first: switching scenes unloads unreferenced assets loaded before it
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameReadyImporter.Rebuild();
            if (!Directory.Exists(SfxSynth.Dir) || Directory.GetFiles(SfxSynth.Dir, "*.wav").Length == 0) SfxSynth.WriteAll();
            var mixer = MixerBuilder.Ensure();
            var lib = AssetDatabase.LoadAssetAtPath<AnimLibrary>(GameReadyImporter.LibraryPath);
            var mats = Materials();
            var d = DataBuilder.Build(resetData);

            // ---------------------------------------------------------------- camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = RoomLayout.RoomCamSize;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#2a1830");
            cam.transform.position = new Vector3(RoomLayout.RoomCamCenter.x, RoomLayout.RoomCamCenter.y, -10f);
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false; urp.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<AudioListener>();
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.IgnoreTimeScale = true;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.6f);

            var rigGo = new GameObject("CameraRig");
            var rig = rigGo.AddComponent<CameraRig>();
            var look = new GameObject("LookTarget").transform; look.SetParent(rigGo.transform);
            rig.lookTarget = look;
            var follow = new GameObject("FollowCam").AddComponent<CinemachineCamera>();
            follow.transform.SetParent(rigGo.transform);
            follow.Follow = look;
            follow.Lens = new LensSettings { OrthographicSize = RoomLayout.RoomCamSize, NearClipPlane = -1, FarClipPlane = 100 };
            var comp = follow.gameObject.AddComponent<CinemachinePositionComposer>();
            comp.Damping = new Vector3(0.45f, 0.25f, 0f);
            comp.CameraDistance = 10f;
            comp.Composition.ScreenPosition = new Vector2(0f, 0.22f);
            follow.gameObject.AddComponent<CinemachineImpulseListener>();
            var roomCam = new GameObject("RoomCam").AddComponent<CinemachineCamera>();
            roomCam.transform.SetParent(rigGo.transform);
            roomCam.transform.position = new Vector3(RoomLayout.RoomCamCenter.x, RoomLayout.RoomCamCenter.y, -10f);
            roomCam.Lens = new LensSettings { OrthographicSize = RoomLayout.RoomCamSize, NearClipPlane = -1, FarClipPlane = 100 };
            var rl = roomCam.gameObject.AddComponent<CinemachineImpulseListener>();
            rl.Gain = 1f;
            follow.Priority = 5; roomCam.Priority = 20;

            // ---------------------------------------------------------------- systems
            var sys = new GameObject("Systems");
            sys.AddComponent<TimeManager>();
            sys.AddComponent<Arena>();
            var fxGo = new GameObject("Fx");
            var fx = fxGo.AddComponent<Fx>();
            fx.library = lib; fx.spriteMaterial = mats.sprite;
            var imp = fxGo.AddComponent<CinemachineImpulseSource>();
            imp.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion;   // sharp jolt that rings down
            imp.ImpulseDefinition.ImpulseDuration = 0.2f;
            imp.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            imp.DefaultVelocity = Vector3.down;
            fx.impulse = imp;
            var sfx = new GameObject("Sfx").AddComponent<Sfx>();
            sfx.clips = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxSynth.Dir }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            sfx.sfxGroup = MixerBuilder.Group(mixer, "SFX"); sfx.ambientGroup = MixerBuilder.Group(mixer, "Ambient"); sfx.musicGroup = MixerBuilder.Group(mixer, "Music");
            var tele = new GameObject("Telegraphs").AddComponent<Telegraphs>();
            tele.white = Spr("props/white", 8f); tele.dangerMaterial = mats.danger;

            // ---------------------------------------------------------------- room visuals
            var room = new GameObject("Room").transform;
            var far = Spr("room/far"); var wall = Spr("room/wall"); var floor = Spr("room/floor");
            for (int i = -1; i <= 2; i++) Place(room, "far", far, new Vector2(-28f + i * 16f + 8f, 6.6f), new Vector2(1.6f, 1.8f), -30, mats.sprite);
            // corridor: tiled wall; arena: one non-repeating wall
            for (int y = 0; y < 2; y++) Place(room, "wall", wall, new Vector2(-19.9f, 3.71f + y * 7.42f), new Vector2(1.45f, 1.45f), -21, mats.sprite);
            Place(room, "wall_room", Spr("room/wall_room"), new Vector2(0f, 5.9f), new Vector2(2f, 2f), -20, mats.sprite);
            for (int i = 0; i < 9; i++) Place(room, "floor", floor, new Vector2(-26f + i * 5.1f, -1.2f), Vector2.one, 0, mats.sprite);
            var shelf = Spr("room/shelf"); var post = Spr("room/post");
            foreach (var r in new[] { RoomLayout.ShelfLow, RoomLayout.ShelfHigh })
                Place(room, "shelf", shelf, new Vector2(r.center.x, r.yMax + 0.07f - 0.24f), new Vector2(r.width / 5.12f, 1f), 2, mats.sprite);
            foreach (var x in new[] { -11.25f, -7.15f })
                Place(room, "post", post, new Vector2(x, RoomLayout.ShelfHigh.yMax * 0.5f), new Vector2(1f, (RoomLayout.ShelfHigh.yMax + 0.1f) / 2.56f), -2, mats.sprite);
            var ledge = Spr("room/ledge");
            var L = RoomLayout.Ledge;
            float ly = 1.9f / 1.13f;
            Place(room, "ledge", ledge, new Vector2(L.center.x, L.yMax + 0.07f * ly - 0.64f * ly), new Vector2(L.width / 2.56f, ly), 1, mats.sprite);
            var gateSpr = Spr("room/gate");
            var gate = Place(room, "gate_locked", gateSpr, new Vector2(RoomLayout.Gate.center.x, 2.2f), new Vector2(1.6f, 4.4f / 2.56f), 1, mats.sprite);   // behind the shelves (2), the danger marks and everyone: it never hides a foothold
            Place(room, "exit_gate", gateSpr, new Vector2(12.15f, 2.2f), new Vector2(1.6f, 4.4f / 2.56f), -1, mats.sprite);
            Place(room, "entry_gate", gateSpr, new Vector2(-25.9f, 2.2f), new Vector2(1.6f, 4.4f / 2.56f), -1, mats.sprite);   // the corridor's closed end
            var white = Spr("props/white", 8f);
            var mass = Hex("#3a2440");
            foreach (var r in new[] { RoomLayout.CorridorCeiling, RoomLayout.LeftWallTop, RoomLayout.RightWall, RoomLayout.CorridorEnd })
            {
                var m = Place(room, "mass", white, r.center, new Vector2(r.width, r.height), -5, mats.sprite);
                m.GetComponent<SpriteRenderer>().color = mass;
            }
            // the corridor ceiling ends in a mossy stone lintel (the floor tile, flipped), so the dark mass reads as
            // masonry and not as a missing piece of the background
            var cc = RoomLayout.CorridorCeiling;
            const int lintelTiles = 3;
            float tileW = cc.width / lintelTiles;
            for (int i = 0; i < lintelTiles; i++)
                Place(room, "lintel", floor, new Vector2(cc.xMin + tileW * (i + 0.5f), cc.yMin + 0.51f), new Vector2(tileW / 5.12f, -0.4f), -4, mats.sprite);
            // the room's side walls above the gates show their stone edge too, so a wall never reads as open air
            foreach (var (edgeX, into) in new[] { (RoomLayout.LeftWallTop.xMax, 1f), (RoomLayout.RightWall.xMin, -1f) })
                for (int i = 0; i < 3; i++)
                {
                    var edge = Place(room, "wall_edge", floor, new Vector2(edgeX - into * 0.45f, 6.4f + i * 4f), new Vector2(4f / 5.12f, 0.35f), -4, mats.sprite);
                    edge.transform.rotation = Quaternion.Euler(0f, 0f, -90f * into);
                }
            var truffle = Spr("props/truffle");
            foreach (var x in RoomLayout.Truffles.Take(4)) Place(room, "truffle", truffle, new Vector2(x, 0.2f), Vector2.one, 1, mats.sprite);

            // ---------------------------------------------------------------- Tim
            var timGo = new GameObject("Tim");
            var timSr = Child(timGo, "sprite", 20, mats.sprite);
            var tim = timGo.AddComponent<Player>();
            tim.lib = lib; tim.spriteRenderer = timSr;
            tim.combo = new[] { d.pan1, d.pan2, d.pan3 }; tim.plop = d.plop; tim.counter = d.counter; tim.toss = d.toss;
            timSr.sprite = lib.Get("tim_idle").frames[0];

            // ---------------------------------------------------------------- enemies
            var enemies = new GameObject("Enemies").transform;
            var slime = MakeEnemy<Slime>(enemies, "Slime", d.slime, lib, mats.sprite, 12);
            var toad = MakeEnemy<Toad>(enemies, "Toad", d.toad, lib, mats.sprite, 11);
            toad.flySprite0 = Spr("props/fly_0"); toad.flySprite1 = Spr("props/fly_1"); toad.tongueSprite = Spr("props/tongue"); toad.spriteMaterial = mats.sprite;
            var mole = MakeEnemy<Mole>(enemies, "Mole", d.mole, lib, mats.sprite, 10);
            mole.clod = d.moleClod;

            // ---------------------------------------------------------------- UI
            var ui = BuildUi(tim, out var fader);

            // ---------------------------------------------------------------- world + director
            var world = sys.AddComponent<CombatWorld>();
            world.feel = d.feel; world.tim = tim; world.spriteMaterial = mats.sprite;
            world.provisionSprite = Spr("props/provision"); world.glowSprite = Spr("props/glow"); world.projectileSprite = Spr("props/white", 8f); world.clodSprite = Spr("props/clod");
            var dir = sys.AddComponent<RoomDirector>();
            dir.room = d.room; dir.tim = tim; dir.slimeTemplate = slime; dir.toadTemplate = toad; dir.moleTemplate = mole;
            dir.gateVisual = gate.transform; dir.cameraRig = rig; dir.fader = fader;
            world.director = dir;
            rig.followCam = follow; rig.roomCam = roomCam; rig.tim = tim;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            return ScenePath;
        }

        // ---------------------------------------------------------------- helpers
        public struct Mats { public Material sprite, danger; }

        internal static Mats Materials()
        {
            Directory.CreateDirectory(DataDir + "/Materials");
            return new Mats { sprite = Mat("KitchenSprite", "Kitchen/Sprite"), danger = Mat("KitchenDanger", "Kitchen/Danger") };
        }

        static Material Mat(string name, string shader)
        {
            string p = $"{DataDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find(shader);
            return m;
        }

        public static Sprite Spr(string rel, float ppu = GameReadyImporter.BasePpu) => GameReadyImporter.ImportSingle($"{P}/{rel}.png", ppu);

        static GameObject Place(Transform parent, string name, Sprite s, Vector2 pos, Vector2 scale, int order, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingOrder = order; sr.sharedMaterial = mat;
            return go;
        }

        internal static SpriteRenderer Child(GameObject parent, string name, int order, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order; sr.sharedMaterial = mat;
            return sr;
        }

        internal static T MakeEnemy<T>(Transform root, string name, EnemyData data, AnimLibrary lib, Material mat, int order) where T : Enemy
        {
            var go = new GameObject(name);
            go.transform.SetParent(root);
            var sr = Child(go, "sprite", order, mat);
            var e = go.AddComponent<T>();
            e.data = data; e.lib = lib; e.spriteRenderer = sr; e.garnishSprite = Spr("props/garnish");
            go.SetActive(false);
            return e;
        }

        internal static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        internal static GameObject BuildUi(Player tim, out ScreenFader fader, bool wholeGame = false)
        {
            var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(canvasGo.transform);

            // HUD: ladle with soup (health) + snack baskets, top left
            var hudGo = new GameObject("HUD", typeof(RectTransform));
            hudGo.transform.SetParent(canvasGo.transform, false);
            var hudRt = (RectTransform)hudGo.transform;
            hudRt.anchorMin = hudRt.anchorMax = hudRt.pivot = new Vector2(0, 1);
            hudRt.anchoredPosition = new Vector2(36, -30);
            var hud = hudGo.AddComponent<Hud>();
            hud.tim = tim;
            var ladle = new GameObject("Ladle", typeof(RectTransform)).GetComponent<RectTransform>();
            ladle.SetParent(hudRt, false);
            ladle.anchorMin = ladle.anchorMax = ladle.pivot = new Vector2(0, 1);
            ladle.sizeDelta = new Vector2(520, 120); ladle.localScale = Vector3.one * 0.62f;
            var spBack = GameReadyImporter.ImportSingle($"{P}/hud/ladle_back.png", 100, true);
            var spFill = GameReadyImporter.ImportSingle($"{P}/hud/soup_fill.png", 100, true);
            var spFrame = GameReadyImporter.ImportSingle($"{P}/hud/ladle_frame.png", 100, true);
            Img(ladle, "back", spBack, Vector2.zero, new Vector2(520, 120));
            var chip = Img(ladle, "chip", Spr("props/white", 8f), new Vector2(30, -22), new Vector2(478, 76));
            chip.type = Image.Type.Filled; chip.fillMethod = Image.FillMethod.Horizontal; chip.fillOrigin = (int)Image.OriginHorizontal.Right;
            chip.color = Hex("#fff3e6"); hud.chip = chip;
            var fill = Img(ladle, "soup", spFill, new Vector2(30, -22), new Vector2(478, 76));
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = (int)Image.OriginHorizontal.Right;   // the bowl keeps the soup longest: half health never reads as empty
            fill.fillAmount = 1f;
            Img(ladle, "frame", spFrame, Vector2.zero, new Vector2(520, 120));
            hud.ladle = ladle; hud.soupFill = fill;
            hud.basketFull = GameReadyImporter.ImportSingle($"{P}/hud/basket_full.png", 100, true);
            hud.basketEmpty = GameReadyImporter.ImportSingle($"{P}/hud/basket_empty.png", 100, true);
            hud.baskets = new Image[wholeGame ? 6 : 3];   // two to start with, more are earned
            for (int i = 0; i < hud.baskets.Length; i++)
            {
                var b = Img(hudRt, "basket" + i, hud.basketFull, new Vector2(340 + i * 74, -2), new Vector2(72, 72));
                b.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                b.rectTransform.anchoredPosition += new Vector2(36, -36);
                hud.baskets[i] = b;
            }
            hud.filling = Img(hudRt, "filling", hud.basketFull, new Vector2(340, -2), new Vector2(72, 72));
            hud.filling.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            hud.filling.type = Image.Type.Filled; hud.filling.fillMethod = Image.FillMethod.Vertical; hud.filling.fillOrigin = (int)Image.OriginVertical.Bottom;
            hud.filling.fillAmount = 0f; hud.filling.enabled = false;

            if (!wholeGame) BuildPause(canvasGo, tim);

            var fadeGo = new GameObject("Fader", typeof(RectTransform), typeof(Image));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)fadeGo.transform);
            var fi = fadeGo.GetComponent<Image>(); fi.color = new Color(0.06f, 0.03f, 0.07f, 0f); fi.raycastTarget = false;
            fader = fadeGo.AddComponent<ScreenFader>(); fader.image = fi; fader.enabled = false;
            return canvasGo;
        }

        static void BuildPause(GameObject canvasGo, Player tim)
        {
            // pause with combat settings
            var pause = new GameObject("Pause", typeof(RectTransform), typeof(Image));
            pause.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)pause.transform);
            pause.GetComponent<Image>().color = new Color(0.12f, 0.07f, 0.13f, 0.82f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var header = new GameObject("Header", typeof(RectTransform), typeof(Text), typeof(Outline));
            header.transform.SetParent(pause.transform, false);
            var hrt = (RectTransform)header.transform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 1f); hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0, -90); hrt.sizeDelta = new Vector2(1100, 70);
            var ht = header.GetComponent<Text>();
            ht.font = font; ht.fontSize = 40; ht.fontStyle = FontStyle.Bold; ht.alignment = TextAnchor.MiddleLeft;
            ht.color = new Color(1f, 0.85f, 0.55f); ht.text = "Пауза: настройки боя";
            header.GetComponent<Outline>().effectColor = new Color(0.16f, 0.08f, 0.1f, 0.9f);
            var listGo = new GameObject("List", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listGo.transform.SetParent(pause.transform, false);
            var lrt = (RectTransform)listGo.transform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 1f); lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0, -180); lrt.sizeDelta = new Vector2(1100, 700);
            var vlg = listGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 10; vlg.childControlHeight = false; vlg.childControlWidth = false; vlg.childForceExpandHeight = false;
            var pm = canvasGo.AddComponent<PauseMenu>();
            pm.tim = tim; pm.panel = pause; pm.list = lrt; pm.font = font;
        }

        internal static Image Img(Transform parent, string name, Sprite s, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.sprite = s; img.raycastTarget = false;
            return img;
        }

        internal static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
    }
}
