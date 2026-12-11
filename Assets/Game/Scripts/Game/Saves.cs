using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kitchen
{
    [Serializable] public class Count { public string id; public int n; }

    /// <summary>A dish cooked in this run. Rarity 0 plain, 1 fresh, 2 masterpiece; level grows with second helpings.</summary>
    [Serializable] public class RunDish { public string id; public int rarity; public int level = 1; }

    [Serializable] public class GuestSave { public string id; public int scene; public int fed; public int arrivedRun; public int second; }   // second: how many times it was served a biome's second delicacy

    /// <summary>What stays between runs.</summary>
    [Serializable]
    public class MetaSave
    {
        public int version = 1;
        public int runs, wins, deaths;
        public int kingFed;                            // victories over the Glutton King
        public int provision;                          // in the storeroom
        public List<Count> goods = new();              // delicacies, royal spices, boss trophies
        public List<Count> upgrades = new();           // id -> level
        public List<string> recipes = new();           // unlocked dishes
        public List<string> cooked = new();            // dishes cooked at least once (the recipe book)
        public List<string> utensils = new();          // utensils in the pool
        public List<string> weapons = new();           // "pan", "pan/iron"…
        public string weapon = "pan", aspect = "";
        public List<string> keys = new();
        public List<Count> bestiary = new();           // beast -> how many were popped
        public List<GuestSave> guests = new();
        public List<string> said = new();              // lines that were heard: each sounds once
        public List<string> flags = new();             // one-time facts of the story
        public List<string> stars = new();             // Michelin stars switched on
        public List<Count> starWins = new();           // star -> wins with it on
        public List<string> looks = new();             // bought or earned decorations
        public string gift = "";                       // what a fed guest gives for the next run
        public string giftFrom = "";
        public string lastEnd = "";                    // how the last run ended: "win", "home", "death:<who>"
        public string lastBiome = "";
        public int lastKills, lastHome;                // provision brought home by the last run
        public float playTime;

        public int Upgrade(string id) => SaveSystem.Get(upgrades, id);
        public bool Flag(string f) => flags.Contains(f);
        public void SetFlag(string f) { if (!flags.Contains(f)) flags.Add(f); }
        public GuestSave Guest(string id) => guests.Find(g => g.id == id);
    }

    /// <summary>Something left lying in a room of this biome: a gadget put down or bought over full hands.</summary>
    [Serializable] public class Drop { public int room, id; public string what; public float x, y; }

    /// <summary>One run. Saved whenever Tim enters a room, so leaving in the middle of a run loses nothing but the room he was in.</summary>
    [Serializable]
    public class RunSave
    {
        public int seed;
        public string biome = "cellar";
        public string nextBiome = "home";
        public string place = "biome";                 // "biome" | "kitchen" (the field kitchen after it)
        public List<string> route = new();             // biomes behind, this one included
        public float hp = 100f, maxHp = 100f;
        public int snacks = 2, snackMax = 2;
        public int provision, spice, coins;
        public List<Count> goods = new();              // delicacies in the backpack
        public int sentHome;                           // provision already in the tavern
        public List<RunDish> dishes = new();
        public List<int> menu = new();                 // cuisines of this run
        public string[] utensils = { "", "" };
        public string weapon = "pan", aspect = "";
        public int fires;                              // campfires used: the first is free
        public int rerolls;
        public float time, biomeTime;
        public bool shortcut;                          // the next biome is entered by its middle fire
        public int kills, elites, cleanRooms;
        public int curse;                              // kills left until the indigestion passes
        public string vip = "", vipFrom = "";          // "elites", "goods", "clean"
        public int vipLeft;
        public int room;                               // where Tim is
        public float x, y;                             // and where exactly he last stood firmly
        public List<int> done = new();                 // used objects and cleared rooms of this biome
        public List<int> seen = new();                 // rooms on the map
        public List<Drop> drops = new();
        public string offer = "";                      // "fire id:dishes": what this campfire has already shown, so spice brings others even after a reload
        public List<string> bosses = new();
        public string shop = "";

        public RunDish Dish(string id) => dishes.Find(d => d.id == id);
    }

    /// <summary>JSON files next to the player's other data. Every write goes to a temporary file first: a crash never leaves half a save.</summary>
    public static class SaveSystem
    {
        public static string Dir;                       // null: the default place (the playtest stand and the tests set their own)
        static string Root { get { var d = Dir ?? Path.Combine(Application.persistentDataPath, "save"); Directory.CreateDirectory(d); return d; } }
        static string MetaPath => Path.Combine(Root, "tavern.json");
        static string RunPath => Path.Combine(Root, "run.json");
        public static string LogPath => Path.Combine(Root, "telemetry.jsonl");

        public static bool HasGame => File.Exists(MetaPath);
        public static bool HasRun => File.Exists(RunPath);

        public static MetaSave LoadMeta() => Read<MetaSave>(MetaPath);
        public static RunSave LoadRun() => Read<RunSave>(RunPath);
        public static void Save(MetaSave m) => Write(MetaPath, JsonUtility.ToJson(m, true));
        public static void Save(RunSave r) => Write(RunPath, JsonUtility.ToJson(r, true));
        public static void DropRun() { foreach (var p in new[] { RunPath, RunPath + ".bak", RunPath + ".tmp" }) if (File.Exists(p)) File.Delete(p); }   // the copy too: a finished run must not come back
        public static void DropAll() { DropRun(); if (File.Exists(MetaPath)) File.Delete(MetaPath); if (File.Exists(MetaPath + ".bak")) File.Delete(MetaPath + ".bak"); }

        static T Read<T>(string path) where T : class
        {
            foreach (var p in new[] { path, path + ".bak" })
            {
                if (!File.Exists(p)) continue;
                try { var v = JsonUtility.FromJson<T>(File.ReadAllText(p)); if (v != null) return v; }
                catch (Exception e) { Debug.LogWarning($"[Save] {Path.GetFileName(p)} is broken: {e.Message}"); }
            }
            return null;
        }

        static void Write(string path, string json)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json);
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak"); else File.Move(tmp, path);
        }

        public static int Get(List<Count> l, string id) { var c = l.Find(x => x.id == id); return c?.n ?? 0; }
        public static void Add(List<Count> l, string id, int n)
        {
            var c = l.Find(x => x.id == id);
            if (c == null) l.Add(c = new Count { id = id });
            c.n += n;
            if (c.n <= 0) l.Remove(c);
        }
        public static int Total(List<Count> l) { int s = 0; foreach (var c in l) s += c.n; return s; }
    }

    /// <summary>Local run log (one JSON object per line): what was offered and chosen, where Tim died, how long it took. Off in the settings.</summary>
    public static class Telemetry
    {
        [Serializable] class Line { public string e, a, b; public float t; public int run; public string biome; public int room; public string weapon; }

        public static void Log(string e, string a = "", string b = "")
        {
            if (!GameSettings.Telemetry) return;
            var r = Game.Run;
            var l = new Line { e = e, a = a, b = b, t = r != null ? Mathf.Round(r.time) : 0f, run = Game.Meta != null ? Game.Meta.runs : 0, biome = r?.biome, room = r?.room ?? -1, weapon = r?.weapon };
            try { File.AppendAllText(SaveSystem.LogPath, JsonUtility.ToJson(l) + "\n"); } catch (IOException) { }   // a log is never worth a crash
            if (CombatLog.Enabled) CombatLog.Add("run", e + " " + a + " " + b);
        }
    }

    /// <summary>All text of the game by key: tables in Assets/Game/Data/Strings, one column per language.</summary>
    public static class Loc
    {
        static readonly Dictionary<string, string> Map = new();
        public static int Count => Map.Count;

        /// <summary>Rows are "key;text" (the first ';' splits); "\n" in a text is a line break; # starts a comment.</summary>
        public static void Load(params TextAsset[] tables)
        {
            Map.Clear();
            foreach (var t in tables)
            {
                if (!t) continue;
                foreach (var raw in t.text.Split('\n'))
                {
                    string line = raw.Trim('\r', '﻿');
                    int i = line.IndexOf(';');
                    if (i <= 0 || line[0] == '#') continue;
                    Map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim().Replace("\\n", "\n");
                }
            }
        }

        public static bool Has(string key) => Map.ContainsKey(key);
        public static string T(string key) { if (Map.TryGetValue(key, out var s)) return s; Missing.Add(key); return key; }
        public static string T(string key, params object[] args) => string.Format(T(key), args);
        public static readonly HashSet<string> Missing = new();   // the tests expect it to stay empty
    }
}
