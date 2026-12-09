using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Kitchen
{
    /// <summary>Turns the combat log into the measurement table: input latency, press-to-contact, hit-stop per hit,
    /// windups, punish windows, damage windows.</summary>
    public static class Metrics
    {
        public static string Compute(List<CombatLog.Entry> log, int startFrame)
        {
            var inv = CultureInfo.InvariantCulture;
            var lat = new List<int>();
            var pressToHit = new List<float>();
            var hitstops = new Dictionary<string, List<int>>();
            var windups = new Dictionary<string, List<float>>();
            var punish = new Dictionary<string, List<float>>();
            int lastPressFrame = -1; float lastPressGame = -1f; bool awaitingStart = false; bool awaitingHit = false;
            foreach (var e in log)
            {
                if (e.type == "tim" && e.detail == "press_attack") { lastPressFrame = e.frame; lastPressGame = e.game; awaitingStart = true; }
                else if (e.type == "tim" && e.detail == "attack1" && awaitingStart)
                {
                    lat.Add(e.frame - lastPressFrame);
                    awaitingStart = false; awaitingHit = true; lastPressGame = e.game;
                }
                else if (e.type == "tim" && (e.detail == "attack2" || e.detail == "attack3" || e.detail == "plop" || e.detail == "press_attack_buffered")) { awaitingStart = false; awaitingHit = false; }
                else if (e.type == "hit")
                {
                    // "pan-1->truffle-slime hitstop=4 result=Hit"
                    var parts = e.detail.Split(' ');
                    int hs = int.Parse(parts[1].Substring(8), inv);
                    string key = parts[0].Substring(0, parts[0].IndexOf("->")) + (parts[2].EndsWith("Killed") ? " (добивание)" : "");
                    if (!hitstops.TryGetValue(key, out var l)) hitstops[key] = l = new List<int>();
                    l.Add(hs);
                    if (awaitingHit && parts[0].StartsWith("pan-1")) { pressToHit.Add((e.game - lastPressGame) * 1000f); awaitingHit = false; }
                }
                else if (e.detail != null && e.detail.StartsWith("windup_end "))
                {
                    if (!windups.TryGetValue(e.type, out var l)) windups[e.type] = l = new List<float>();
                    l.Add(float.Parse(e.detail.Substring(11), inv));
                }
                else if (e.detail != null && e.detail.StartsWith("punish_end "))
                {
                    if (!punish.TryGetValue(e.type, out var l)) punish[e.type] = l = new List<float>();
                    l.Add(float.Parse(e.detail.Substring(11), inv));
                }
            }
            var sb = new StringBuilder("{\n");
            sb.Append("  \"input_to_attack_frame_frames\": ").Append(Arr(lat)).Append(",\n");
            sb.Append("  \"attack1_start_to_contact_ms\": ").Append(Arr(pressToHit)).Append(",\n");
            sb.Append("  \"hitstop_frames\": {");
            bool first = true;
            foreach (var kv in hitstops) { sb.Append(first ? "" : ", ").Append('"').Append(kv.Key).Append("\": ").Append(Arr(kv.Value)); first = false; }
            sb.Append("},\n  \"windup_s\": {");
            first = true;
            foreach (var kv in windups) { sb.Append(first ? "" : ", ").Append('"').Append(kv.Key).Append("\": ").Append(Arr(kv.Value)); first = false; }
            sb.Append("},\n  \"punish_s\": {");
            first = true;
            foreach (var kv in punish) { sb.Append(first ? "" : ", ").Append('"').Append(kv.Key).Append("\": ").Append(Arr(kv.Value)); first = false; }
            sb.Append("}\n}\n");
            return sb.ToString();
        }

        static string Arr(List<int> l) => "[" + string.Join(", ", l) + "]";
        static string Arr(List<float> l)
        {
            var s = new string[l.Count];
            for (int i = 0; i < l.Count; i++) s[i] = l[i].ToString("0.###", CultureInfo.InvariantCulture);
            return "[" + string.Join(", ", s) + "]";
        }
    }
}
