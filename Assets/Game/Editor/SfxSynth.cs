using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kitchen.EditorTools
{
    /// <summary>Placeholder sounds synthesized in code (no library sounds: those need a licence).
    /// Every clip gets a 5 ms fade in/out. Deterministic: same seed, same files.</summary>
    public static class SfxSynth
    {
        public const string Dir = "Assets/Game/Audio/Synth";
        const int SR = 44100;
        static System.Random _rnd;

        static float N() => (float)(_rnd.NextDouble() * 2.0 - 1.0);

        delegate float Fn(float t);

        static float[] Gen(float dur, Fn f)
        {
            int n = (int)(dur * SR);
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = f(i / (float)SR);
            return a;
        }

        // ---------------------------------------------------------------- building blocks
        /// <summary>Oscillator with a pitch sweep (phase accumulated). shape: 0 sine, 1 triangle, 2 square, 3 saw.</summary>
        static float[] Sweep(float dur, float f0, float f1, float curve = 1f, int shape = 0)
        {
            int n = (int)(dur * SR);
            var a = new float[n];
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float k = Mathf.Pow(i / (float)n, curve);
                float f = Mathf.Lerp(f0, f1, k);
                ph += f / SR;
                float p = (float)(ph - Math.Floor(ph));
                a[i] = shape switch
                {
                    1 => 1f - 4f * Mathf.Abs(p - 0.5f),
                    2 => p < 0.5f ? 0.8f : -0.8f,
                    3 => 2f * p - 1f,
                    _ => Mathf.Sin(2f * Mathf.PI * p)
                };
            }
            return a;
        }

        static float[] Noise(float dur) { int n = (int)(dur * SR); var a = new float[n]; for (int i = 0; i < n; i++) a[i] = N(); return a; }

        static float[] Brown(float dur)
        {
            int n = (int)(dur * SR); var a = new float[n]; float v = 0;
            for (int i = 0; i < n; i++) { v = Mathf.Clamp(v + N() * 0.02f, -1f, 1f) * 0.998f; a[i] = v; }
            return a;
        }

        /// <summary>State-variable filter; cutoff may sweep from c0 to c1. mode: 0 lowpass, 1 bandpass, 2 highpass.</summary>
        static float[] Svf(float[] x, float c0, float c1, float q, int mode)
        {
            var y = new float[x.Length];
            float low = 0, band = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float c = Mathf.Lerp(c0, c1, i / (float)x.Length);
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(c, SR * 0.2f) / SR);
                low += f * band;
                float high = x[i] - low - q * band;
                band += f * high;
                y[i] = mode == 0 ? low : mode == 1 ? band : high;
            }
            return y;
        }

        static float[] Env(float[] x, Fn env) { for (int i = 0; i < x.Length; i++) x[i] *= env(i / (float)SR); return x; }
        static Fn Decay(float tau, float attack = 0.002f) => t => (t < attack ? t / attack : 1f) * Mathf.Exp(-(t - attack) / tau);
        static Fn Bell(float dur) => t => Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);

        static float[] Mix(params (float[] x, float gain, float at)[] parts)
        {
            int n = 0;
            foreach (var p in parts) n = Math.Max(n, (int)(p.at * SR) + p.x.Length);
            var o = new float[n];
            foreach (var p in parts)
            {
                int off = (int)(p.at * SR);
                for (int i = 0; i < p.x.Length; i++) o[off + i] += p.x[i] * p.gain;
            }
            return o;
        }

        /// <summary>Inharmonic metal partials: the frying pan "bong".</summary>
        static float[] Metal(float f0, float dur, float[] ratios, float[] amps, float[] taus, float drop = 0.03f)
        {
            int n = (int)(dur * SR);
            var o = new float[n];
            for (int k = 0; k < ratios.Length; k++)
            {
                double ph = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)SR;
                    float f = f0 * ratios[k] * (1f + drop * Mathf.Exp(-t / 0.03f));
                    ph += f / SR;
                    o[i] += Mathf.Sin((float)(2 * Math.PI * ph)) * amps[k] * Mathf.Exp(-t / taus[k]) * (t < 0.002f ? t / 0.002f : 1f);
                }
            }
            return o;
        }

        static float[] Formant(float[] src, float center, float q = 0.35f) => Svf(src, center, center, q, 1);

        // ---------------------------------------------------------------- the clips
        static Dictionary<string, float[]> Build()
        {
            _rnd = new System.Random(20271009);
            var d = new Dictionary<string, float[]>();
            var panR = new[] { 1f, 2.76f, 5.40f, 8.93f, 13.3f };
            // cast-iron pan: a bright clang transient, a heavy body ring and a 120 Hz thump
            d["pan_bong"] = Mix(
                (Metal(196f, 0.8f, panR, new[] { 1f, 0.7f, 0.45f, 0.28f, 0.14f }, new[] { 0.5f, 0.3f, 0.16f, 0.09f, 0.05f }), 0.8f, 0f),
                (Metal(1240f, 0.18f, new[] { 1f, 1.53f, 2.31f }, new[] { 1f, 0.6f, 0.4f }, new[] { 0.05f, 0.035f, 0.025f }), 0.35f, 0f),
                (Env(Sweep(0.14f, 130f, 62f), Decay(0.06f)), 1.0f, 0f),
                (Env(Svf(Noise(0.035f), 4200f, 1500f, 0.5f, 0), Decay(0.008f)), 0.7f, 0f));
            d["pan_bong_heavy"] = Mix(
                (Metal(150f, 1.1f, panR, new[] { 1f, 0.6f, 0.35f, 0.2f, 0.1f }, new[] { 0.7f, 0.38f, 0.2f, 0.1f, 0.05f }, 0.05f), 0.8f, 0f),
                (Env(Sweep(0.2f, 120f, 45f), Decay(0.08f)), 1f, 0f),
                (Env(Svf(Noise(0.07f), 2500f, 600f, 0.6f, 0), Decay(0.02f)), 0.7f, 0f));
            d["body_thud"] = Mix((Env(Sweep(0.16f, 150f, 55f, 0.6f), Decay(0.06f)), 1f, 0f), (Env(Svf(Noise(0.05f), 900f, 300f, 0.7f, 0), Decay(0.015f)), 0.8f, 0f));
            d["body_thud_heavy"] = Mix((Env(Sweep(0.25f, 110f, 38f, 0.6f), Decay(0.1f)), 1f, 0f), (Env(Svf(Noise(0.09f), 600f, 200f, 0.6f, 0), Decay(0.03f)), 0.9f, 0f));
            d["swing"] = Env(Svf(Noise(0.17f), 700f, 2600f, 0.5f, 1), Bell(0.17f));
            d["swing_heavy"] = Env(Svf(Noise(0.26f), 380f, 1700f, 0.45f, 1), Bell(0.26f));
            d["miss"] = Mix((Env(Svf(Noise(0.14f), 2600f, 4200f, 0.6f, 1), Bell(0.14f)), 0.6f, 0f), (Env(Sweep(0.16f, 640f, 360f, 1f, 1), Decay(0.06f)), 0.35f, 0.05f));
            d["pop"] = Mix((Env(Sweep(0.06f, 280f, 1100f, 0.5f), Decay(0.03f)), 1f, 0f), (Env(Sweep(0.05f, 500f, 1400f, 0.5f), Decay(0.025f)), 0.6f, 0.05f),
                           (Env(Svf(Noise(0.02f), 4000f, 2000f, 0.7f, 1), Decay(0.006f)), 0.5f, 0f));
            d["pickup"] = Mix((Env(Sweep(0.09f, 880f, 1320f), Decay(0.07f)), 0.8f, 0f), (Env(Sweep(0.12f, 1320f, 1760f), Decay(0.08f)), 0.6f, 0.06f));
            d["provision_bounce"] = Env(Sweep(0.05f, 900f, 700f, 1f, 1), Decay(0.015f));
            d["roll"] = Env(Svf(Noise(0.36f), 300f, 900f, 0.5f, 1), Bell(0.36f));
            d["step"] = Env(Svf(Noise(0.04f), 1400f, 700f, 0.8f, 0), Decay(0.012f));
            d["jump"] = Mix((Env(Sweep(0.08f, 280f, 560f), Decay(0.04f)), 0.4f, 0f), (Env(Svf(Noise(0.12f), 800f, 2000f, 0.6f, 1), Bell(0.12f)), 0.5f, 0f));
            d["land"] = Mix((Env(Sweep(0.08f, 130f, 60f), Decay(0.04f)), 0.8f, 0f), (Env(Svf(Noise(0.05f), 1100f, 400f, 0.7f, 0), Decay(0.015f)), 0.6f, 0f));
            d["plop_land"] = Mix(
                (Env(Sweep(0.35f, 95f, 32f, 0.6f), Decay(0.14f)), 1f, 0f),
                (Env(Svf(Noise(0.2f), 1500f, 200f, 0.6f, 0), Decay(0.06f)), 0.9f, 0f),
                (Metal(120f, 0.7f, panR, new[] { 1f, 0.5f, 0.3f, 0.15f, 0.08f }, new[] { 0.45f, 0.25f, 0.12f, 0.06f, 0.04f }), 0.45f, 0f));
            d["block_clang"] = Mix(
                (Metal(620f, 0.6f, new[] { 1f, 2.32f, 4.25f, 6.63f }, new[] { 1f, 0.6f, 0.4f, 0.25f }, new[] { 0.3f, 0.18f, 0.1f, 0.06f }, 0.02f), 0.75f, 0f),
                (Env(Svf(Noise(0.03f), 6000f, 3000f, 0.6f, 2), Decay(0.008f)), 0.6f, 0f));
            d["bong_up"] = Env(Svf(Noise(0.1f), 2800f, 3400f, 0.4f, 1), Bell(0.1f));
            d["reflect"] = Mix((Env(Sweep(0.15f, 500f, 1600f), Decay(0.08f)), 0.6f, 0f),
                               (Metal(880f, 0.35f, new[] { 1f, 2.3f, 4.1f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.15f, 0.08f, 0.05f }), 0.4f, 0f));
            d["tim_hurt"] = Env(Formant(Sweep(0.2f, 190f, 120f, 1f, 2), 750f, 0.3f), Decay(0.09f, 0.01f));
            d["hurt_crunch"] = Mix((Env(Svf(Noise(0.09f), 3200f, 1400f, 0.35f, 1), Decay(0.025f)), 1f, 0f),
                                   (Metal(980f, 0.25f, new[] { 1f, 2.1f, 3.7f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.06f, 0.04f, 0.03f }), 0.5f, 0f));
            d["armor_clank"] = Mix((Metal(330f, 0.22f, new[] { 1f, 1.9f, 3.1f }, new[] { 1f, 0.5f, 0.25f }, new[] { 0.06f, 0.04f, 0.02f }), 0.8f, 0f),
                                   (Env(Svf(Noise(0.03f), 900f, 500f, 0.6f, 0), Decay(0.01f)), 0.6f, 0f));
            d["roll_ready"] = Mix((Env(Sweep(0.04f, 1400f, 1900f), Decay(0.012f)), 0.6f, 0f), (Env(Svf(Noise(0.02f), 5000f, 5000f, 0.6f, 1), Decay(0.006f)), 0.4f, 0f));
            d["sub_thud"] = Env(Sweep(0.22f, 95f, 38f, 0.5f), Decay(0.08f, 0.003f));
            d["tim_death"] = Env(Formant(Sweep(0.8f, 300f, 95f, 0.8f, 1), 600f, 0.4f), t => Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.8f - t) / 0.3f));
            var crunch = Env(Svf(Noise(0.05f), 2600f, 1800f, 0.4f, 1), Decay(0.015f));
            d["snack_munch"] = Mix((crunch, 1f, 0f), (crunch, 0.9f, 0.18f), (crunch, 0.85f, 0.36f));
            d["snack_done"] = Mix((Env(Sweep(0.12f, 660f, 660f), Decay(0.08f)), 0.6f, 0f), (Env(Sweep(0.2f, 990f, 990f), Decay(0.12f)), 0.6f, 0.1f));
            // warnings: each attack has its own
            // every warning starts with a short bright chirp (1.8-2.6 kHz) that cuts through impacts, then its own body
            var chirp = Env(Sweep(0.07f, 1800f, 2600f), Decay(0.03f, 0.002f));
            d["warn_slime"] = Mix((chirp, 0.45f, 0f), (Env(Sweep(0.45f, 180f, 520f, 1.4f), t => Mathf.Clamp01(t / 0.03f) * (0.6f + 0.4f * Mathf.Sin(t * 60f))), 0.8f, 0f),
                                  (Env(Svf(Noise(0.45f), 500f, 1200f, 0.3f, 1), Bell(0.45f)), 0.3f, 0f));
            d["warn_toad"] = Mix((Env(Sweep(0.09f, 1500f, 2100f, 1f, 1), Decay(0.04f, 0.002f)), 0.45f, 0f), (Env(Sweep(0.75f, 140f, 430f, 1.2f, 1), t => Mathf.Clamp01(t / 0.05f) * (0.7f + 0.3f * Mathf.Sin(t * 45f))), 0.8f, 0f),
                                 (Env(Svf(Noise(0.75f), 1200f, 2400f, 0.5f, 1), t => t / 0.75f), 0.25f, 0f));
            var pulses = Mix((chirp, 0.35f, 0f), (chirp, 0.3f, 0.12f), (chirp, 0.25f, 0.24f));
            d["warn_mole"] = Mix((pulses, 1f, 0f), (Env(Svf(Brown(0.5f), 160f, 260f, 0.5f, 0), t => Mathf.Clamp01(t / 0.45f)), 4f, 0f),
                                 (Env(Sweep(0.5f, 48f, 70f), t => Mathf.Clamp01(t / 0.4f)), 0.7f, 0f),
                                 (Env(Svf(Noise(0.5f), 1800f, 2400f, 0.6f, 1), t => 0.2f + 0.8f * Mathf.Abs(Mathf.Sin(t * 50f))), 0.15f, 0f));
            d["slime_land"] = Mix((Env(Svf(Noise(0.12f), 1600f, 300f, 0.5f, 0), Decay(0.04f)), 1f, 0f), (Env(Sweep(0.16f, 170f, 70f), Decay(0.06f)), 0.8f, 0f));
            d["slime_leap"] = Env(Sweep(0.16f, 250f, 640f, 0.7f), Decay(0.08f));
            d["slime_notice"] = Env(Sweep(0.12f, 380f, 720f), Decay(0.06f));
            d["slime_hop"] = Env(Svf(Noise(0.06f), 900f, 500f, 0.6f, 0), Decay(0.02f));
            var sniff = Env(Svf(Noise(0.05f), 3000f, 3000f, 0.5f, 1), Bell(0.05f));
            d["slime_sniff"] = Mix((sniff, 1f, 0f), (sniff, 0.8f, 0.1f));
            d["toad_croak"] = Env(Formant(Sweep(0.38f, 115f, 95f, 1f, 2), 500f, 0.4f), t => Mathf.Clamp01(t / 0.02f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 28f)) * Mathf.Clamp01((0.38f - t) / 0.1f));
            d["toad_exhale"] = Mix((Env(Svf(Noise(0.6f), 1800f, 700f, 0.5f, 1), t => Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t / 0.25f)), 1f, 0f),
                                   (Env(Svf(Brown(0.4f), 300f, 150f, 0.5f, 0), Decay(0.15f)), 3f, 0f));
            d["toad_deflate"] = Env(Sweep(0.3f, 420f, 150f, 1f, 1), Decay(0.15f));
            d["toad_lick"] = Env(Sweep(0.05f, 800f, 2200f), Decay(0.02f));
            d["toad_hop"] = Env(Sweep(0.1f, 160f, 240f), Decay(0.05f));
            d["toad_land"] = Mix((Env(Sweep(0.14f, 110f, 50f), Decay(0.06f)), 1f, 0f), (Env(Svf(Noise(0.06f), 700f, 300f, 0.6f, 0), Decay(0.02f)), 0.6f, 0f));
            var scratch = Env(Svf(Noise(0.07f), 1800f, 900f, 0.5f, 1), Decay(0.025f));
            d["mole_dig"] = Mix((scratch, 1f, 0f), (scratch, 0.7f, 0.09f));
            var squeak = Env(Sweep(0.07f, 1200f, 1650f), Decay(0.03f));
            d["mole_notice"] = Mix((squeak, 0.7f, 0f), (squeak, 0.6f, 0.1f));
            d["mole_emerge"] = Mix((Env(Svf(Noise(0.3f), 2000f, 500f, 0.5f, 0), Decay(0.08f)), 1f, 0f), (Env(Sweep(0.15f, 120f, 60f), Decay(0.06f)), 0.8f, 0f), (squeak, 0.5f, 0.05f));
            d["stun"] = Mix((Env(Sweep(0.1f, 1500f, 1500f), Decay(0.06f)), 0.4f, 0f), (Env(Sweep(0.1f, 1900f, 1900f), Decay(0.06f)), 0.4f, 0.08f), (Env(Sweep(0.15f, 2300f, 2300f), Decay(0.08f)), 0.4f, 0.16f));
            d["spawn"] = Env(Svf(Noise(0.22f), 600f, 1800f, 0.6f, 1), Bell(0.22f));
            d["gate_close"] = Mix((Metal(95f, 0.8f, new[] { 1f, 2.7f, 5.1f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.35f, 0.2f, 0.1f }), 0.7f, 0f),
                                  (Env(Svf(Brown(0.6f), 200f, 100f, 0.5f, 0), Decay(0.25f)), 4f, 0f));
            d["wave_start"] = Env(Sweep(0.3f, 90f, 60f), Decay(0.1f));
            // pizzicato triad sting (cellar: bassoon and pizzicato strings)
            Fn pluck = Decay(0.09f, 0.003f);
            d["wave_clear"] = Mix((Env(Sweep(0.3f, 523f, 523f, 1f, 1), pluck), 0.5f, 0f), (Env(Sweep(0.3f, 659f, 659f, 1f, 1), pluck), 0.5f, 0.11f), (Env(Sweep(0.45f, 784f, 784f, 1f, 1), Decay(0.16f, 0.003f)), 0.55f, 0.22f));
            d["restart"] = Env(Svf(Noise(0.35f), 400f, 2400f, 0.5f, 1), Bell(0.35f));
            d["ui_move"] = Env(Svf(Noise(0.02f), 3000f, 3000f, 0.6f, 1), Decay(0.006f));
            d["ui_click"] = Env(Sweep(0.05f, 700f, 900f, 1f, 1), Decay(0.015f));
            d["ui_open"] = Env(Sweep(0.12f, 400f, 700f, 1f, 1), Decay(0.05f));
            d["ui_close"] = Env(Sweep(0.12f, 700f, 400f, 1f, 1), Decay(0.05f));
            // ambient: low cellar hum, seamless 8 s loop
            var amb = Mix((Env(Svf(Brown(8f), 140f, 140f, 0.6f, 0), t => 1f), 3.0f, 0f),
                          (Env(Sweep(8f, 55f, 55f), t => 0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI / 8f)), 0.25f, 0f),
                          (Env(Sweep(8f, 82.5f, 82.5f), t => 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / 4f + 1f)), 0.08f, 0f));
            int xf = SR / 2;
            for (int i = 0; i < xf; i++) { float k = i / (float)xf; amb[i] = amb[i] * k + amb[amb.Length - xf + i] * (1 - k); }
            Array.Resize(ref amb, amb.Length - xf);
            d["ambient_cellar"] = amb;
            d["counter_ready"] = Mix((Metal(1320f, 0.35f, new[] { 1f, 2.01f, 3.02f }, new[] { 1f, 0.5f, 0.25f }, new[] { 0.14f, 0.08f, 0.04f }), 0.8f, 0f), (Env(Sweep(0.09f, 900f, 2400f), Decay(0.05f)), 0.4f, 0f));
            d["fed_up"] = Mix((Env(Svf(Noise(0.22f), 900f, 380f, 0.8f, 1), Decay(0.07f, 0.012f)), 0.9f, 0f), (Env(Sweep(0.2f, 150f, 95f, 1f, 1), Decay(0.08f, 0.01f)), 0.6f, 0f));
            d["elite_in"] = Mix((Env(Sweep(0.18f, 392f, 392f, 1f, 1), Decay(0.1f, 0.003f)), 0.6f, 0f), (Env(Sweep(0.18f, 466f, 466f, 1f, 1), Decay(0.1f, 0.003f)), 0.6f, 0.14f), (Env(Sweep(0.5f, 311f, 311f, 1f, 1), Decay(0.22f, 0.003f)), 0.7f, 0.28f));

            // ---------------------------------------------------------------- the whole game: cooking, gadgets, furniture, voices
            float[] Boil(float dur, float f0, float f1, int n)
            {
                var parts = new (float[], float, float)[n];
                for (int i = 0; i < n; i++) { float a = f0 + (f1 - f0) * (float)_rnd.NextDouble(); parts[i] = (Env(Sweep(0.07f, a, a * 1.9f, 0.6f), Decay(0.03f)), 0.5f + 0.5f * (float)_rnd.NextDouble(), dur * i / n); }
                return Mix(parts);
            }
            float[] Chord(float at, float len, params float[] notes)
            {
                var parts = new (float[], float, float)[notes.Length];
                for (int i = 0; i < notes.Length; i++) parts[i] = (Env(Sweep(len, notes[i], notes[i], 1f, 1), Decay(len * 0.4f, 0.004f)), 0.5f, at * i);
                return Mix(parts);
            }
            d["burn"] = Mix((Env(Svf(Noise(0.35f), 900f, 2600f, 0.6f, 1), Bell(0.35f)), 0.9f, 0f), (Env(Svf(Brown(0.3f), 400f, 900f, 0.5f, 0), Decay(0.1f, 0.02f)), 3f, 0f));
            d["bubble"] = Boil(0.16f, 260f, 420f, 3);
            d["ferment_pop"] = Mix((Env(Sweep(0.12f, 120f, 520f, 0.5f), Decay(0.06f)), 1f, 0f), (Env(Svf(Noise(0.3f), 1800f, 500f, 0.6f, 0), Decay(0.09f)), 0.8f, 0.02f), (Boil(0.3f, 300f, 700f, 6), 0.6f, 0.06f));
            d["freeze"] = Mix((Metal(1900f, 0.4f, new[] { 1f, 1.47f, 2.09f }, new[] { 1f, 0.6f, 0.4f }, new[] { 0.12f, 0.09f, 0.05f }), 0.6f, 0f), (Env(Svf(Noise(0.3f), 5000f, 7000f, 0.5f, 1), Bell(0.3f)), 0.5f, 0f));
            d["shatter"] = Mix((Env(Svf(Noise(0.2f), 6000f, 3000f, 0.5f, 2), Decay(0.04f)), 0.9f, 0f), (Metal(2400f, 0.35f, new[] { 1f, 1.31f, 1.77f, 2.6f }, new[] { 1f, 0.8f, 0.6f, 0.4f }, new[] { 0.08f, 0.07f, 0.05f, 0.04f }), 0.6f, 0.01f));
            d["fire_breath"] = Mix((Env(Svf(Noise(0.5f), 500f, 1800f, 0.6f, 1), Bell(0.5f)), 1f, 0f), (Env(Svf(Brown(0.5f), 300f, 200f, 0.5f, 0), Bell(0.5f)), 4f, 0f));
            d["trap_snap"] = Mix((Env(Svf(Noise(0.03f), 4000f, 1500f, 0.5f, 0), Decay(0.008f)), 1f, 0f), (Metal(420f, 0.2f, new[] { 1f, 2.6f }, new[] { 1f, 0.5f }, new[] { 0.06f, 0.03f }), 0.6f, 0f), (Env(Sweep(0.08f, 170f, 80f), Decay(0.03f)), 0.9f, 0f));
            d["cooker_whistle"] = Env(Mix((Sweep(1f, 900f, 2300f, 0.8f), 0.5f, 0f), (Svf(Noise(1f), 3000f, 5000f, 0.4f, 1), 0.35f, 0f)), t => Mathf.Clamp01(t / 0.2f));
            d["cooker_boom"] = Mix((Env(Sweep(0.4f, 110f, 34f, 0.6f), Decay(0.16f)), 1f, 0f), (Env(Svf(Noise(0.4f), 2400f, 300f, 0.5f, 0), Decay(0.1f)), 1f, 0f), (Metal(260f, 0.5f, panR, new[] { 1f, 0.5f, 0.3f, 0.15f, 0.08f }, new[] { 0.2f, 0.14f, 0.1f, 0.06f, 0.03f }), 0.4f, 0.02f));
            d["toaster"] = Mix((Env(Sweep(0.05f, 500f, 1300f), Decay(0.02f)), 0.8f, 0f), (Metal(900f, 0.15f, new[] { 1f, 2.2f }, new[] { 1f, 0.4f }, new[] { 0.05f, 0.03f }), 0.5f, 0f));
            d["spit"] = Mix((Env(Sweep(0.1f, 600f, 220f, 0.6f), Decay(0.04f)), 0.9f, 0f), (Env(Svf(Noise(0.08f), 1600f, 700f, 0.5f, 1), Decay(0.03f)), 0.6f, 0f));
            d["jar_break"] = Mix((Env(Svf(Noise(0.12f), 7000f, 4000f, 0.5f, 2), Decay(0.03f)), 0.8f, 0f), (Metal(1600f, 0.25f, new[] { 1f, 1.4f, 2.2f }, new[] { 1f, 0.7f, 0.5f }, new[] { 0.05f, 0.04f, 0.03f }), 0.5f, 0f), (Env(Svf(Noise(0.14f), 900f, 300f, 0.5f, 0), Decay(0.05f)), 0.9f, 0.03f));
            d["wall_crack"] = Mix((Env(Svf(Noise(0.1f), 1500f, 500f, 0.5f, 0), Decay(0.03f)), 1f, 0f), (Env(Sweep(0.1f, 140f, 70f), Decay(0.04f)), 0.8f, 0f), (crunch, 0.4f, 0.04f));
            d["wall_fall"] = Mix((Env(Svf(Brown(0.8f), 500f, 120f, 0.5f, 0), Decay(0.3f)), 5f, 0f), (Env(Svf(Noise(0.6f), 1400f, 300f, 0.5f, 0), Decay(0.18f)), 0.8f, 0f));
            d["chest_open"] = Mix((Env(Svf(Noise(0.22f), 500f, 1100f, 0.3f, 1), Bell(0.22f)), 0.6f, 0f), (Chord(0.07f, 0.4f, 659f, 831f, 988f), 0.7f, 0.12f));
            d["curse"] = Mix((Env(Sweep(0.7f, 220f, 98f, 1f, 1), t => 0.6f + 0.4f * Mathf.Sin(t * 40f)), 0.8f, 0f), (Boil(0.6f, 120f, 240f, 7), 0.6f, 0f));
            d["goods_get"] = Chord(0.08f, 0.5f, 784f, 988f, 1175f, 1568f);
            d["gadget_get"] = Mix((Metal(700f, 0.3f, new[] { 1f, 2.4f }, new[] { 1f, 0.4f }, new[] { 0.1f, 0.05f }), 0.5f, 0f), (Chord(0.09f, 0.4f, 523f, 784f), 0.7f, 0.05f));
            d["gadget_ready"] = Mix((Env(Sweep(0.05f, 1100f, 1500f), Decay(0.02f)), 0.6f, 0f), (Metal(1400f, 0.15f, new[] { 1f, 2f }, new[] { 1f, 0.3f }, new[] { 0.05f, 0.03f }), 0.3f, 0f));
            var shake = Env(Svf(Noise(0.06f), 5000f, 4000f, 0.5f, 1), Bell(0.06f));
            d["spice_shake"] = Mix((shake, 1f, 0f), (shake, 0.9f, 0.1f), (shake, 0.9f, 0.2f));
            d["fire_open"] = Mix((Env(Svf(Noise(0.4f), 700f, 1500f, 0.6f, 1), Bell(0.4f)), 0.7f, 0f), (Chord(0.06f, 0.3f, 392f, 523f), 0.4f, 0.05f));
            d["sizzle"] = Mix((Env(Svf(Noise(0.9f), 5500f, 4200f, 0.5f, 1), t => Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t / 0.4f) * (0.75f + 0.25f * Mathf.Sin(t * 90f))), 1f, 0f), (Chord(0.1f, 0.5f, 523f, 659f, 784f, 1047f), 0.45f, 0.15f));
            d["coin_pay"] = Mix((Metal(2100f, 0.2f, new[] { 1f, 1.5f }, new[] { 1f, 0.5f }, new[] { 0.06f, 0.04f }), 0.6f, 0f), (Metal(2500f, 0.2f, new[] { 1f, 1.5f }, new[] { 1f, 0.5f }, new[] { 0.06f, 0.04f }), 0.6f, 0.08f));
            d["ui_refuse"] = Mix((Env(Sweep(0.08f, 240f, 190f, 1f, 2), Decay(0.04f)), 0.6f, 0f), (Env(Sweep(0.1f, 200f, 150f, 1f, 2), Decay(0.05f)), 0.6f, 0.09f));
            d["map_open"] = Env(Svf(Noise(0.2f), 2200f, 3600f, 0.4f, 1), Bell(0.2f));
            d["lift"] = Mix((Env(Svf(Brown(0.9f), 250f, 350f, 0.4f, 0), Bell(0.9f)), 4f, 0f), (Metal(330f, 0.3f, new[] { 1f, 2.7f }, new[] { 1f, 0.4f }, new[] { 0.1f, 0.05f }), 0.5f, 0.7f));
            d["lift_spit"] = Mix((Env(Svf(Brown(0.4f), 250f, 500f, 0.4f, 0), Bell(0.4f)), 3f, 0f), (Env(Sweep(0.1f, 200f, 900f, 0.5f), Decay(0.05f)), 1f, 0.3f), (Env(Svf(Noise(0.2f), 900f, 300f, 0.5f, 0), Decay(0.07f)), 0.8f, 0.32f));
            d["upgrade"] = Chord(0.09f, 0.7f, 392f, 523f, 659f, 784f, 1047f);
            // voices: one syllable per guest, the pitch wanders with every letter
            float[] Syllable(float f, float len, float formant, int shape) => Env(Formant(Sweep(len, f, f * 0.86f, 1f, shape), formant, 0.35f), Bell(len));
            d["voice_mimic"] = Mix((Syllable(150f, 0.09f, 620f, 3), 1f, 0f), (Env(Svf(Noise(0.03f), 2000f, 1200f, 0.5f, 1), Decay(0.01f)), 0.3f, 0f));
            float[] Room(float hum, float crackle)
            {
                var r = Mix((Env(Svf(Brown(8f), 220f, 220f, 0.6f, 0), t => 1f), 2.4f, 0f), (Env(Sweep(8f, hum, hum), t => 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI / 8f)), 0.12f, 0f));
                for (int i = 0; i < crackle * 8; i++) { int at = _rnd.Next(r.Length - 2000); for (int k = 0; k < 500; k++) r[at + k] += N() * 0.5f * Mathf.Exp(-k / 60f); }
                for (int i = 0; i < xf; i++) { float k = i / (float)xf; r[i] = r[i] * k + r[r.Length - xf + i] * (1 - k); }
                Array.Resize(ref r, r.Length - xf);
                return r;
            }
            d["ambient_tavern"] = Room(98f, 6f);
            d["ambient_kitchen"] = Room(73f, 4f);
            // ---------------------------------------------------------------- demo: the cleaver, the bakeries, the Basilisk
            d["cleaver_swing"] = Env(Svf(Noise(0.1f), 1800f, 5200f, 0.4f, 1), Bell(0.1f));
            d["cleaver_hit"] = Mix((Env(Svf(Noise(0.05f), 5200f, 2600f, 0.5f, 1), Decay(0.014f)), 1f, 0f), (Metal(1750f, 0.16f, new[] { 1f, 1.62f, 2.7f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.05f, 0.03f, 0.02f }), 0.5f, 0f), (Env(Sweep(0.09f, 170f, 70f), Decay(0.035f)), 0.8f, 0f));
            d["cleaver_heavy"] = Mix((Env(Svf(Noise(0.09f), 4200f, 900f, 0.5f, 0), Decay(0.025f)), 1f, 0f), (Metal(980f, 0.4f, new[] { 1f, 1.62f, 2.7f }, new[] { 1f, 0.6f, 0.3f }, new[] { 0.12f, 0.07f, 0.04f }), 0.6f, 0f), (Env(Sweep(0.2f, 120f, 45f), Decay(0.08f)), 1f, 0f));
            float[] whirl = Env(Svf(Noise(0.5f), 1200f, 2400f, 0.35f, 1), t => Mathf.Clamp01(t / 0.03f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 15f)) * Mathf.Clamp01((0.5f - t) / 0.15f));
            d["cleaver_throw"] = whirl;
            d["cleaver_catch"] = Mix((Env(Svf(Noise(0.04f), 1500f, 800f, 0.6f, 0), Decay(0.012f)), 1f, 0f), (Metal(1300f, 0.12f, new[] { 1f, 1.6f }, new[] { 1f, 0.4f }, new[] { 0.04f, 0.02f }), 0.3f, 0f));
            d["whisk"] = Mix((whirl, 0.6f, 0f), (Metal(2600f, 0.4f, new[] { 1f, 1.2f, 1.5f }, new[] { 1f, 0.7f, 0.5f }, new[] { 0.1f, 0.08f, 0.06f }), 0.3f, 0f));
            d["gong"] = Metal(140f, 1.6f, new[] { 1f, 1.52f, 2.41f, 3.17f, 4.6f }, new[] { 1f, 0.7f, 0.5f, 0.3f, 0.2f }, new[] { 0.9f, 0.6f, 0.4f, 0.25f, 0.12f }, 0.06f);
            d["flour_poof"] = Mix((Env(Svf(Noise(0.4f), 900f, 2200f, 0.7f, 1), Decay(0.12f, 0.02f)), 1f, 0f), (Env(Sweep(0.12f, 150f, 70f), Decay(0.05f)), 0.7f, 0f));
            d["glaze_on"] = Chord(0.05f, 0.35f, 1047f, 1319f, 1568f);
            d["glaze_hit"] = Mix((Metal(2300f, 0.14f, new[] { 1f, 1.4f }, new[] { 1f, 0.6f }, new[] { 0.04f, 0.03f }), 0.7f, 0f), (Env(Sweep(0.06f, 260f, 160f), Decay(0.03f)), 0.7f, 0f));
            d["glaze_break"] = Mix((Env(Svf(Noise(0.18f), 7000f, 4200f, 0.5f, 2), Decay(0.035f)), 0.9f, 0f), (Chord(0.04f, 0.25f, 2093f, 1760f, 1397f), 0.5f, 0f));
            // the mice, the salamander, the hen, the dough: every attack warns in its own voice
            float[] Squeak(float a, float b, float len) => Env(Sweep(len, a, b, 1f, 1), Decay(len * 0.5f, 0.004f));
            d["notice_ash-mouse"] = Mix((Squeak(1700f, 2300f, 0.07f), 0.7f, 0f), (Squeak(1900f, 2500f, 0.06f), 0.6f, 0.09f));
            d["mouse_squeak"] = Squeak(2100f, 1500f, 0.12f);
            d["warn_mouse"] = Mix((chirp, 0.4f, 0f), (Env(Sweep(0.42f, 900f, 2400f, 1.6f, 1), t => Mathf.Clamp01(t / 0.02f) * (0.55f + 0.45f * Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 17f)))), 0.5f, 0.03f));
            d["mouse_bite"] = Mix((Squeak(2600f, 1700f, 0.06f), 0.5f, 0f), (Env(Svf(Noise(0.05f), 3200f, 1800f, 0.4f, 1), Decay(0.015f)), 0.9f, 0.04f));
            var hiss = Env(Svf(Noise(0.45f), 4500f, 6500f, 0.5f, 1), Bell(0.45f));
            d["notice_oven-salamander"] = Mix((hiss, 0.8f, 0f), (Env(Sweep(0.2f, 260f, 190f, 1f, 2), Decay(0.08f)), 0.3f, 0f));
            d["warn_salamander"] = Mix((chirp, 0.4f, 0f), (Env(Svf(Noise(0.65f), 900f, 4200f, 0.5f, 1), t => Mathf.Clamp01(t / 0.6f)), 0.8f, 0f), (Env(Sweep(0.65f, 95f, 210f, 1.5f, 3), t => Mathf.Clamp01(t / 0.5f) * 0.8f), 0.45f, 0f));
            d["salamander_dash"] = Mix((Env(Svf(Noise(0.5f), 2600f, 700f, 0.5f, 1), Decay(0.2f, 0.01f)), 1f, 0f), (Env(Svf(Brown(0.5f), 350f, 200f, 0.5f, 0), Decay(0.2f)), 3f, 0f));
            float[] Cluck(float f) => Env(Formant(Sweep(0.08f, f, f * 0.7f, 1f, 2), 1100f, 0.4f), Decay(0.03f, 0.004f));
            d["notice_fire-hen"] = Mix((Cluck(520f), 1f, 0f), (Cluck(560f), 1f, 0.1f), (Cluck(820f), 1.1f, 0.2f));
            d["hen_flap"] = Env(Svf(Noise(0.07f), 700f, 1500f, 0.6f, 1), Bell(0.07f));
            d["warn_hen"] = Mix((chirp, 0.35f, 0f), (Env(Formant(Sweep(0.6f, 420f, 1250f, 1.3f, 2), 1400f, 0.35f), t => Mathf.Clamp01(t / 0.03f) * (0.6f + 0.4f * Mathf.Sin(t * 70f))), 0.9f, 0f));
            d["hen_dive"] = Env(Sweep(0.35f, 1900f, 500f, 0.8f, 1), Decay(0.2f, 0.01f));
            d["hen_land"] = Mix((Env(Sweep(0.16f, 160f, 60f), Decay(0.06f)), 1f, 0f), (Cluck(700f), 0.6f, 0.06f), (Env(Svf(Noise(0.25f), 1500f, 500f, 0.5f, 1), Decay(0.08f)), 0.6f, 0f));
            d["hen_eggs"] = Mix((Cluck(760f), 1f, 0f), (Cluck(700f), 1f, 0.09f), (Cluck(640f), 1f, 0.18f));
            d["egg_crack"] = Mix((Env(Svf(Noise(0.05f), 4800f, 2500f, 0.5f, 1), Decay(0.012f)), 1f, 0f), (Env(Svf(Noise(0.2f), 900f, 2000f, 0.6f, 1), Decay(0.07f)), 0.6f, 0.02f));
            d["notice_dough-toad"] = Mix((Env(Sweep(0.05f, 400f, 1200f, 0.5f), Decay(0.03f)), 0.8f, 0f), (Env(Formant(Sweep(0.4f, 85f, 70f, 1f, 2), 420f, 0.4f), Decay(0.2f, 0.03f)), 1f, 0.08f));
            d["warn_dough"] = Mix((Env(Sweep(0.09f, 1500f, 2100f, 1f, 1), Decay(0.04f, 0.002f)), 0.4f, 0f), (Env(Sweep(0.75f, 70f, 240f, 1.4f, 1), t => Mathf.Clamp01(t / 0.05f) * (0.75f + 0.25f * Mathf.Sin(t * 26f))), 1f, 0f), (Boil(0.7f, 180f, 360f, 9), 0.5f, 0f));
            d["dough_leap"] = Env(Sweep(0.22f, 130f, 420f, 0.7f), Decay(0.1f));
            d["dough_slap"] = Mix((Env(Svf(Noise(0.12f), 1800f, 400f, 0.5f, 0), Decay(0.035f)), 1f, 0f), (Env(Sweep(0.3f, 105f, 36f, 0.6f), Decay(0.12f)), 1f, 0f));
            // the bakery itself
            d["warn_oven"] = Mix((Env(Svf(Brown(0.85f), 140f, 420f, 0.4f, 0), t => Mathf.Clamp01(t / 0.8f)), 4f, 0f), (Env(Sweep(0.85f, 190f, 380f, 1.4f, 1), t => Mathf.Clamp01(t / 0.7f) * 0.7f), 0.5f, 0f), (Metal(420f, 0.3f, new[] { 1f, 2.3f }, new[] { 1f, 0.4f }, new[] { 0.1f, 0.05f }), 0.4f, 0f));
            var ding = Metal(1150f, 0.3f, new[] { 1f, 2.02f, 3.1f }, new[] { 1f, 0.5f, 0.25f }, new[] { 0.14f, 0.08f, 0.04f });
            d["alarm"] = Mix((ding, 0.7f, 0f), (ding, 0.7f, 0.12f), (ding, 0.7f, 0.24f), (ding, 0.7f, 0.36f), (ding, 0.7f, 0.48f), (ding, 0.7f, 0.6f), (ding, 0.7f, 0.72f), (ding, 0.7f, 0.84f));
            d["cart_roll"] = Mix((Env(Svf(Brown(1.2f), 260f, 200f, 0.4f, 0), t => Mathf.Clamp01(t / 0.1f) * Mathf.Clamp01((1.2f - t) / 0.3f)), 4f, 0f), (Metal(310f, 0.3f, new[] { 1f, 2.6f }, new[] { 1f, 0.4f }, new[] { 0.1f, 0.05f }), 0.4f, 0.95f));
            d["fire_land"] = Mix((Env(Svf(Noise(0.35f), 2200f, 600f, 0.5f, 1), Decay(0.1f)), 1f, 0f), (Env(Sweep(0.15f, 140f, 55f), Decay(0.06f)), 0.8f, 0f));
            d["boss_roar"] = Mix((Env(Formant(Sweep(1.1f, 130f, 62f, 0.7f, 3), 520f, 0.35f), t => Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((1.1f - t) / 0.5f) * (0.8f + 0.2f * Mathf.Sin(t * 110f))), 1f, 0f), (Env(Svf(Brown(1.1f), 260f, 120f, 0.5f, 0), Bell(1.1f)), 4f, 0f));
            d["warn_spit"] = Mix((chirp, 0.4f, 0f), (Env(Sweep(0.75f, 110f, 330f, 1.4f, 3), t => Mathf.Clamp01(t / 0.4f) * 0.8f), 0.6f, 0f), (Boil(0.7f, 240f, 520f, 10), 0.5f, 0f));
            d["warn_tail"] = Mix((chirp, 0.35f, 0f), (Env(Svf(Noise(0.75f), 300f, 900f, 0.4f, 1), t => Mathf.Clamp01(t / 0.7f)), 0.9f, 0f), (Env(Sweep(0.75f, 70f, 50f, 1f, 1), t => Mathf.Clamp01(t / 0.1f)), 0.8f, 0f));
            d["warn_heat"] = Mix((Env(Svf(Brown(1.15f), 160f, 700f, 0.4f, 0), t => Mathf.Clamp01(t / 1.1f)), 4f, 0f), (Env(Sweep(1.15f, 400f, 1500f, 1.5f), t => Mathf.Clamp01(t / 1f) * 0.6f), 0.4f, 0f));
            d["warn_gaze"] = Mix((Env(Sweep(0.95f, 520f, 1560f, 1f, 1), t => Mathf.Clamp01(t / 0.05f) * (0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * (6f + 14f * t)))), 0.8f, 0f), (Env(Sweep(0.95f, 65f, 65f), t => Mathf.Clamp01(t / 0.2f)), 0.7f, 0f));
            d["basilisk_spit"] = Mix((Env(Sweep(0.2f, 480f, 120f, 0.6f), Decay(0.07f)), 0.9f, 0f), (Env(Svf(Noise(0.4f), 900f, 2400f, 0.6f, 1), Decay(0.12f, 0.01f)), 0.9f, 0f));
            d["basilisk_tail"] = Mix((Env(Svf(Noise(0.32f), 260f, 1500f, 0.4f, 1), Bell(0.32f)), 1f, 0f), (Env(Sweep(0.25f, 90f, 40f), Decay(0.1f)), 0.8f, 0.05f));
            d["basilisk_breath"] = Mix((Env(Svf(Noise(0.9f), 600f, 1600f, 0.6f, 1), Bell(0.9f)), 1f, 0f), (Env(Svf(Brown(0.9f), 320f, 200f, 0.5f, 0), Bell(0.9f)), 5f, 0f));
            d["basilisk_gaze"] = Env(Mix((Sweep(1.4f, 880f, 860f, 1f, 1), 0.4f, 0f), (Sweep(1.4f, 885f, 900f, 1f, 1), 0.4f, 0f), (Sweep(1.4f, 110f, 108f, 1f, 3), 0.3f, 0f)), t => Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((1.4f - t) / 0.4f));
            var pant = Env(Svf(Noise(0.22f), 900f, 600f, 0.5f, 1), Bell(0.22f));
            d["basilisk_pant"] = Mix((pant, 1f, 0f), (pant, 0.8f, 0.34f), (pant, 0.9f, 0.68f));
            d["oven_shut"] = Mix((Metal(120f, 0.6f, new[] { 1f, 2.7f, 5.1f }, new[] { 1f, 0.6f, 0.3f }, new[] { 0.25f, 0.14f, 0.07f }), 0.9f, 0f), (Env(Svf(Noise(0.08f), 1200f, 400f, 0.6f, 0), Decay(0.03f)), 0.9f, 0f));
            d["voice_skeleton"] = Mix((Metal(640f, 0.08f, new[] { 1f, 1.7f }, new[] { 1f, 0.5f }, new[] { 0.025f, 0.015f }), 0.8f, 0f), (Syllable(260f, 0.07f, 1300f, 1), 0.5f, 0f));
            // ---------------------------------------------------------------- early access: the mine, the pantry, the siphon and the rolling pin
            float[] Drip(float f, float len = 0.12f) => Env(Sweep(len, f, f * 2.1f, 0.6f), Decay(len * 0.35f, 0.002f));
            float[] Ice(float f, float len = 0.3f) => Metal(f, len, new[] { 1f, 1.47f, 2.09f, 3.4f }, new[] { 1f, 0.6f, 0.4f, 0.25f }, new[] { 0.09f, 0.06f, 0.04f, 0.02f });
            float[] Crack(float len, float a, float b) => Env(Svf(Noise(len), a, b, 0.4f, 1), Decay(len * 0.2f));
            float[] Thump(float f, float len) => Env(Sweep(len, f, f * 0.35f, 0.6f), Decay(len * 0.4f));
            float[] Rise(float len, float a, float b, int shape, float wob) => Env(Sweep(len, a, b, 1.4f, shape), t => Mathf.Clamp01(t / (len * 0.4f)) * (0.75f + 0.25f * Mathf.Sin(t * wob)));
            d["warn_flop"] = Mix((chirp, 0.4f, 0f), (Env(Formant(Sweep(0.6f, 95f, 210f, 1.3f, 2), 420f, 0.4f), t => Mathf.Clamp01(t / 0.08f) * (0.7f + 0.3f * Mathf.Sin(t * 34f))), 1f, 0f), (Env(Sweep(0.12f, 180f, 90f), Decay(0.05f)), 0.8f, 0.02f));
            d["splash"] = Mix((Env(Svf(Noise(0.45f), 1800f, 500f, 0.5f, 1), Decay(0.13f, 0.005f)), 1f, 0f), (Drip(320f), 0.5f, 0.05f), (Drip(480f), 0.4f, 0.14f), (Drip(390f), 0.4f, 0.23f));
            d["cap_pop"] = Mix((Env(Sweep(0.05f, 380f, 950f, 0.5f), Decay(0.02f)), 1f, 0f), (Env(Svf(Noise(0.12f), 5200f, 3000f, 0.5f, 1), Decay(0.03f)), 0.5f, 0.01f));
            d["cap_hit"] = Mix((Metal(2100f, 0.12f, new[] { 1f, 1.6f, 2.8f }, new[] { 1f, 0.5f, 0.2f }, new[] { 0.03f, 0.02f, 0.01f }), 0.6f, 0f), (Thump(220f, 0.1f), 1f, 0f), (Crack(0.04f, 4200f, 2000f), 0.6f, 0f));
            d["siphon_jet"] = Mix((Env(Svf(Noise(0.6f), 2400f, 4800f, 0.5f, 1), t => Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.6f - t) / 0.35f)), 1f, 0f), (Boil(0.5f, 300f, 900f, 14), 0.5f, 0f), (Thump(130f, 0.2f), 0.7f, 0f));
            d["pin_hit"] = Mix((Thump(120f, 0.28f), 1f, 0f), (Metal(310f, 0.2f, new[] { 1f, 2.1f }, new[] { 1f, 0.4f }, new[] { 0.05f, 0.03f }), 0.5f, 0f), (Crack(0.07f, 1600f, 500f), 0.9f, 0f));
            d["pin_roll"] = Env(Mix((Env(Svf(Brown(0.9f), 300f, 220f, 0.4f, 0), t => 0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 11f)), 5f, 0f), (Sweep(0.9f, 72f, 60f, 1f, 1), 0.4f, 0f)), t => Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((0.9f - t) / 0.3f));
            d["frost_breath"] = Env(Svf(Noise(0.7f), 5200f, 2600f, 0.5f, 1), Bell(0.7f));
            d["ice_slide"] = Mix((Env(Svf(Noise(0.6f), 3600f, 2200f, 0.35f, 1), Bell(0.6f)), 0.9f, 0f), (Ice(900f, 0.3f), 0.25f, 0.02f));
            d["snow_poof"] = Mix((Env(Svf(Noise(0.22f), 1500f, 700f, 0.5f, 0), Decay(0.06f, 0.004f)), 1f, 0f), (Thump(140f, 0.1f), 0.5f, 0f));
            d["claw_slam"] = Mix((Thump(95f, 0.35f), 1f, 0f), (Crack(0.16f, 2400f, 600f), 0.9f, 0f), (Metal(240f, 0.25f, new[] { 1f, 2.4f, 3.9f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.08f, 0.05f, 0.03f }), 0.5f, 0f));
            d["eel_zap"] = Env(Mix((Sweep(0.35f, 1400f, 180f, 0.6f, 3), 0.6f, 0f), (Svf(Noise(0.35f), 4200f, 1600f, 0.3f, 1), 0.8f, 0f)), t => Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-t / 0.12f) * (Mathf.Sin(t * 2f * Mathf.PI * 46f) > -0.2f ? 1f : 0.25f));
            d["angler_snap"] = Mix((Thump(150f, 0.22f), 0.9f, 0f), (Crack(0.05f, 3000f, 1400f), 1f, 0f), (Crack(0.05f, 2600f, 1200f), 0.9f, 0.06f), (Env(Formant(Sweep(0.25f, 160f, 80f, 1f, 3), 480f, 0.4f), Decay(0.1f)), 0.6f, 0.02f));
            d["rabbit_land"] = Mix((Thump(190f, 0.12f), 1f, 0f), (Env(Svf(Noise(0.12f), 2600f, 1200f, 0.5f, 1), Decay(0.03f)), 0.6f, 0f));
            d["shrimp_go"] = Env(Sweep(0.22f, 700f, 1900f, 0.7f, 1), Decay(0.1f, 0.004f));
            d["shrimp_bounce"] = Mix((Ice(1500f, 0.16f), 0.7f, 0f), (Thump(260f, 0.08f), 0.6f, 0f));
            d["moth_dust"] = Mix((Env(Svf(Noise(0.4f), 6500f, 4200f, 0.4f, 1), t => Bell(0.4f)(t) * (0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 24f))), 0.8f, 0f), (Ice(2900f, 0.3f), 0.2f, 0.08f));
            d["crab_whistle"] = Env(Sweep(0.9f, 2300f, 2420f, 1f, 1), t => Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.9f - t) / 0.1f) * (0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * 32f)));
            d["crab_ram"] = Mix((Env(Svf(Brown(0.8f), 360f, 240f, 0.5f, 0), Bell(0.8f)), 5f, 0f), (Env(Sweep(0.8f, 120f, 60f, 1f, 3), Bell(0.8f)), 0.5f, 0f));
            d["mammoth_sob"] = Mix((Env(Formant(Sweep(0.5f, 420f, 250f, 0.8f, 3), 900f, 0.35f), t => Bell(0.5f)(t) * (0.8f + 0.2f * Mathf.Sin(t * 60f))), 1f, 0f), (Env(Formant(Sweep(0.5f, 460f, 230f, 0.8f, 3), 900f, 0.35f), t => Bell(0.5f)(t) * (0.8f + 0.2f * Mathf.Sin(t * 60f))), 0.9f, 0.55f), (Ice(2100f, 0.3f), 0.2f, 0.4f));
            // hello from every newcomer
            d["notice_puffball-mouse"] = Mix((Squeak(1500f, 2000f, 0.08f), 0.7f, 0f), (Env(Svf(Noise(0.14f), 900f, 1500f, 0.6f, 1), Decay(0.05f)), 0.5f, 0.05f));
            d["notice_crayfish"] = Mix((Metal(520f, 0.12f, new[] { 1f, 2.2f }, new[] { 1f, 0.4f }, new[] { 0.03f, 0.02f }), 0.9f, 0f), (Metal(520f, 0.12f, new[] { 1f, 2.2f }, new[] { 1f, 0.4f }, new[] { 0.03f, 0.02f }), 0.9f, 0.12f));
            d["notice_eel"] = Mix((Rise(0.3f, 300f, 620f, 1, 50f), 0.7f, 0f), (Env(Svf(Noise(0.08f), 5000f, 3000f, 0.3f, 1), Decay(0.02f)), 0.6f, 0.22f));
            d["notice_angler"] = Env(Formant(Sweep(0.35f, 110f, 80f, 1f, 3), 420f, 0.4f), Decay(0.16f, 0.01f));
            d["notice_bog-toad"] = Mix((Env(Formant(Sweep(0.35f, 100f, 78f, 1f, 2), 360f, 0.4f), Decay(0.16f, 0.02f)), 1f, 0f), (Drip(300f), 0.6f, 0.25f));
            d["notice_rabbit"] = Mix((Thump(210f, 0.07f), 1f, 0f), (Thump(210f, 0.07f), 1f, 0.09f), (Thump(210f, 0.07f), 1f, 0.18f), (Thump(230f, 0.07f), 1f, 0.27f));
            d["notice_shrimp"] = Mix((Crack(0.03f, 5200f, 3600f), 1f, 0f), (Crack(0.03f, 5600f, 3800f), 0.9f, 0.08f), (Ice(1800f, 0.2f), 0.3f, 0.02f));
            d["notice_moth"] = Env(Svf(Noise(0.3f), 2800f, 4200f, 0.4f, 1), t => Bell(0.3f)(t) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 30f)));
            d["notice_frost-slime"] = Mix((Env(Sweep(0.18f, 260f, 520f, 0.7f), Decay(0.07f)), 1f, 0f), (Ice(1600f, 0.25f), 0.35f, 0.05f));
            d["notice_snow-mole"] = Mix((Env(Svf(Noise(0.2f), 1200f, 2200f, 0.5f, 1), Decay(0.06f)), 0.8f, 0f), (Squeak(700f, 950f, 0.1f), 0.5f, 0.08f));
            // warnings: each attack in its own voice
            d["warn_puff"] = Mix((chirp, 0.35f, 0f), (Rise(0.55f, 160f, 520f, 0, 40f), 0.9f, 0f));
            d["warn_crayfish"] = Mix((chirp, 0.4f, 0f), (Env(Metal(180f, 0.65f, new[] { 1f, 2.7f, 4.2f }, new[] { 1f, 0.5f, 0.3f }, new[] { 0.4f, 0.3f, 0.2f }), t => Mathf.Clamp01(t / 0.6f)), 0.9f, 0f));
            d["warn_eel"] = Mix((chirp, 0.35f, 0f), (Env(Sweep(0.55f, 220f, 1700f, 1.8f, 3), t => Mathf.Clamp01(t / 0.5f) * (Mathf.Sin(t * 2f * Mathf.PI * (20f + 60f * t)) > 0f ? 1f : 0.3f)), 0.6f, 0f));
            d["warn_angler"] = Mix((chirp, 0.35f, 0f), (Env(Svf(Brown(0.6f), 120f, 420f, 0.5f, 0), t => Mathf.Clamp01(t / 0.5f)), 5f, 0f), (Ice(1250f, 0.4f), 0.4f, 0f));
            d["warn_bog"] = Mix((chirp, 0.35f, 0f), (Rise(0.75f, 90f, 260f, 2, 22f), 0.4f, 0f), (Boil(0.7f, 160f, 420f, 12), 0.8f, 0f));
            d["warn_rabbit"] = Mix((chirp, 0.4f, 0f), (Thump(170f, 0.08f), 1f, 0.02f), (Thump(190f, 0.08f), 1f, 0.16f), (Thump(215f, 0.08f), 1f, 0.28f), (Thump(245f, 0.08f), 1f, 0.38f), (Thump(280f, 0.08f), 1f, 0.46f));
            d["warn_shrimp"] = Mix((chirp, 0.35f, 0f), (Env(Sweep(0.65f, 500f, 2600f, 1.3f, 1), t => Mathf.Clamp01(t / 0.1f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * (8f + 26f * t)))), 0.7f, 0f));
            d["warn_moth"] = Mix((chirp, 0.35f, 0f), (Env(Svf(Noise(0.65f), 2600f, 6800f, 0.35f, 1), t => Mathf.Clamp01(t / 0.6f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 18f))), 0.9f, 0f));
            d["warn_moth_dive"] = Mix((chirp, 0.35f, 0f), (Env(Sweep(0.75f, 1300f, 420f, 1f, 1), t => Mathf.Clamp01(t / 0.1f) * (0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 13f))), 0.6f, 0f));
            d["warn_frost"] = Mix((chirp, 0.4f, 0f), (Env(Sweep(0.5f, 190f, 430f, 1.3f), t => Mathf.Clamp01(t / 0.05f)), 0.7f, 0f), (Ice(1900f, 0.4f), 0.35f, 0.1f));
            d["warn_slide"] = Mix((chirp, 0.35f, 0f), (Env(Svf(Noise(0.55f), 1800f, 4800f, 0.35f, 1), t => Mathf.Clamp01(t / 0.5f)), 0.8f, 0f), (Ice(760f, 0.4f), 0.4f, 0f));
            d["warn_snowball"] = Mix((chirp, 0.35f, 0f), (Env(Svf(Noise(0.12f), 1400f, 900f, 0.5f, 0), Decay(0.04f)), 1f, 0.08f), (Env(Svf(Noise(0.12f), 1500f, 900f, 0.5f, 0), Decay(0.04f)), 1f, 0.28f), (Env(Svf(Noise(0.12f), 1700f, 900f, 0.5f, 0), Decay(0.04f)), 1f, 0.46f), (Squeak(600f, 1200f, 0.25f), 0.4f, 0.5f));
            d["warn_icicle"] = Mix((Ice(2400f, 0.3f), 0.6f, 0f), (Crack(0.05f, 5200f, 3000f), 0.8f, 0.1f), (Ice(2100f, 0.3f), 0.6f, 0.22f), (Crack(0.05f, 4600f, 2600f), 0.9f, 0.34f));
            d["warn_freezer"] = Mix((Env(Svf(Noise(0.85f), 3200f, 6200f, 0.35f, 1), t => Mathf.Clamp01(t / 0.8f)), 0.7f, 0f), (Env(Sweep(0.85f, 60f, 60f, 1f, 2), t => Mathf.Clamp01(t / 0.2f) * 0.6f), 0.4f, 0f));
            d["warn_ram"] = Mix((chirp, 0.35f, 0f), (Env(Metal(150f, 0.85f, new[] { 1f, 2.3f, 3.6f }, new[] { 1f, 0.6f, 0.4f }, new[] { 0.7f, 0.5f, 0.3f }), t => Mathf.Clamp01(t / 0.8f)), 0.9f, 0f), (Rise(0.85f, 60f, 140f, 3, 36f), 0.5f, 0f));
            d["warn_slam"] = Mix((chirp, 0.35f, 0f), (Env(Sweep(0.75f, 240f, 720f, 1.2f, 3), t => Mathf.Clamp01(t / 0.6f) * 0.7f), 0.5f, 0f), (Env(Svf(Noise(0.75f), 500f, 1800f, 0.4f, 1), t => Mathf.Clamp01(t / 0.7f)), 0.7f, 0f));
            d["warn_roof"] = Mix((Thump(80f, 0.2f), 1f, 0f), (Thump(80f, 0.2f), 1f, 0.22f), (Env(Svf(Brown(0.85f), 200f, 600f, 0.4f, 0), t => Mathf.Clamp01(t / 0.8f)), 5f, 0f), (Crack(0.05f, 2400f, 1200f), 0.7f, 0.5f), (Crack(0.05f, 2000f, 1000f), 0.7f, 0.68f));
            d["warn_leap"] = Mix((chirp, 0.35f, 0f), (Boil(0.75f, 200f, 620f, 14), 0.6f, 0f), (Rise(0.75f, 120f, 480f, 1, 18f), 0.7f, 0f));
            d["warn_slide_big"] = Mix((chirp, 0.35f, 0f), (Env(Svf(Noise(0.85f), 900f, 3600f, 0.35f, 1), t => Mathf.Clamp01(t / 0.8f) * (Mathf.Sin(t * 2f * Mathf.PI * 4.5f) > 0f ? 1f : 0.4f)), 1f, 0f), (Rise(0.85f, 70f, 110f, 3, 20f), 0.5f, 0f));
            d["warn_trunk"] = Mix((chirp, 0.35f, 0f), (Env(Formant(Sweep(0.75f, 200f, 640f, 1.2f, 3), 900f, 0.35f), t => Mathf.Clamp01(t / 0.5f)), 0.8f, 0f), (Ice(2600f, 0.3f), 0.3f, 0.3f));
            d["warn_roar"] = Mix((Env(Svf(Noise(0.95f), 500f, 2600f, 0.5f, 1), t => Mathf.Clamp01(t / 0.9f)), 0.9f, 0f), (Env(Formant(Sweep(0.95f, 90f, 180f, 1f, 3), 600f, 0.4f), t => Mathf.Clamp01(t / 0.8f)), 0.6f, 0f));
            d["warn_stomp"] = Mix((chirp, 0.35f, 0f), (Env(Formant(Sweep(0.7f, 520f, 900f, 0.7f, 3), 1400f, 0.3f), t => Mathf.Clamp01(t / 0.04f) * (0.8f + 0.2f * Mathf.Sin(t * 80f))), 0.7f, 0f), (Rise(0.75f, 55f, 80f, 1, 30f), 0.8f, 0f));
            var snuffle = Env(Svf(Noise(0.16f), 1200f, 2800f, 0.5f, 1), Bell(0.16f));
            d["warn_sulk"] = Mix((chirp, 0.3f, 0f), (snuffle, 1f, 0.05f), (snuffle, 1f, 0.28f), (Env(Formant(Sweep(0.35f, 260f, 420f, 1f, 3), 900f, 0.4f), t => Mathf.Clamp01(t / 0.3f)), 0.8f, 0.45f));
            d["voice_frog"] = Syllable(410f, 0.055f, 1000f, 2);
            d["voice_troll"] = Syllable(105f, 0.11f, 520f, 2);
            d["voice_ghost"] = Env(Sweep(0.12f, 540f, 480f, 1f, 1), t => Bell(0.12f)(t) * (0.7f + 0.3f * Mathf.Sin(t * 120f)));
            d["voice_goblin"] = Syllable(330f, 0.075f, 1500f, 2);
            d["ambient_bakery"] = Room(61f, 9f);
            // ---------------------------------------------------------------- 1.0: the garden, the King's kitchen, the pepper mill and the peel
            float[] Buzz(float len, float a, float b, float k = 0.7f) => Env(Sweep(len, a, b, 1f, 3), t => Mathf.Clamp01(t / 0.03f) * (k + (1f - k) * Mathf.Sin(t * 2f * Mathf.PI * 38f)));
            float[] Plate(float f, float len = 0.2f) => Metal(f, len, new[] { 1f, 2.32f, 3.85f, 5.1f }, new[] { 1f, 0.55f, 0.35f, 0.2f }, new[] { 0.06f, 0.04f, 0.025f, 0.015f });
            float[] Leaf(float len, float a, float b) => Env(Svf(Noise(len), a, b, 0.35f, 1), t => Bell(len)(t) * (0.6f + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 17f)));
            float[] Swell(float len, float a, float b) => Env(Svf(Brown(len), a, b, 0.45f, 0), t => Mathf.Clamp01(t / (len * 0.9f)));
            d["warn_flytrap"] = Mix((chirp, 0.35f, 0f), (Leaf(0.55f, 700f, 2600f), 0.9f, 0f), (Env(Formant(Sweep(0.55f, 120f, 330f, 1.4f, 2), 700f, 0.4f), t => Mathf.Clamp01(t / 0.5f)), 0.8f, 0f));
            d["warn_wasp"] = Mix((chirp, 0.3f, 0f), (Buzz(0.58f, 190f, 620f), 0.7f, 0f));
            d["warn_spider"] = Mix((chirp, 0.3f, 0f), (Env(Sweep(0.2f, 1760f, 1660f, 1f, 1), Decay(0.07f)), 0.7f, 0f), (Env(Sweep(0.2f, 1980f, 1860f, 1f, 1), Decay(0.07f)), 0.7f, 0.18f), (Env(Sweep(0.2f, 2220f, 2090f, 1f, 1), Decay(0.07f)), 0.7f, 0.36f));
            d["warn_web"] = Mix((chirp, 0.35f, 0f), (Rise(0.65f, 240f, 760f, 2, 60f), 0.5f, 0f), (Leaf(0.6f, 2600f, 5200f), 0.5f, 0f));
            d["warn_fat"] = Mix((chirp, 0.35f, 0f), (Rise(0.75f, 60f, 210f, 1, 16f), 1f, 0f), (Boil(0.7f, 120f, 300f, 8), 0.6f, 0f));
            d["warn_burp"] = Mix((chirp, 0.35f, 0f), (Env(Formant(Sweep(0.75f, 60f, 130f, 1.5f, 3), 360f, 0.4f), t => Mathf.Clamp01(t / 0.6f) * (0.7f + 0.3f * Mathf.Sin(t * 60f))), 1f, 0f));
            d["warn_drip"] = Mix((chirp, 0.35f, 0f), (Drip(260f, 0.2f), 0.8f, 0.02f), (Drip(320f, 0.2f), 0.8f, 0.18f), (Drip(390f, 0.2f), 0.8f, 0.34f), (Drip(470f, 0.2f), 0.8f, 0.5f), (Drip(560f, 0.2f), 0.8f, 0.64f));
            d["warn_whip"] = Mix((chirp, 0.35f, 0f), (Leaf(0.75f, 400f, 2400f), 1f, 0f), (Rise(0.75f, 90f, 260f, 1, 12f), 0.7f, 0f));
            d["warn_vines"] = Mix((chirp, 0.3f, 0f), (Swell(0.85f, 140f, 800f), 4f, 0f), (Crack(0.04f, 2200f, 1200f), 0.8f, 0.2f), (Crack(0.04f, 2500f, 1300f), 0.8f, 0.42f), (Crack(0.04f, 2900f, 1400f), 0.9f, 0.6f), (Crack(0.04f, 3300f, 1500f), 1f, 0.74f));
            d["warn_lunge"] = Mix((chirp, 0.35f, 0f), (Env(Formant(Sweep(0.85f, 110f, 520f, 1.6f, 3), 800f, 0.35f), t => Mathf.Clamp01(t / 0.7f)), 1f, 0f), (Leaf(0.8f, 900f, 3200f), 0.5f, 0f));
            d["warn_tray"] = Mix((chirp, 0.35f, 0f), (Plate(620f, 0.3f), 0.8f, 0.02f), (Plate(760f, 0.3f), 0.8f, 0.24f), (Plate(930f, 0.3f), 0.8f, 0.46f), (Rise(0.75f, 200f, 420f, 1, 9f), 0.4f, 0f));
            d["warn_ladle"] = Mix((chirp, 0.35f, 0f), (Env(Metal(140f, 0.85f, new[] { 1f, 2.1f, 3.3f }, new[] { 1f, 0.6f, 0.4f }, new[] { 0.7f, 0.5f, 0.3f }), t => Mathf.Clamp01(t / 0.8f)), 1f, 0f), (Env(Svf(Noise(0.85f), 300f, 1400f, 0.4f, 1), t => Mathf.Clamp01(t / 0.8f)), 0.6f, 0f));
            d["warn_inhale"] = Mix((chirp, 0.3f, 0f), (Env(Svf(Noise(0.88f), 3600f, 600f, 0.5f, 1), t => Mathf.Clamp01(t / 0.8f)), 1f, 0f), (Rise(0.88f, 160f, 70f, 2, 10f), 0.6f, 0f));
            d["warn_boiler"] = Mix((Plate(480f, 0.1f), 0.5f, 0f), (Plate(500f, 0.1f), 0.5f, 0.13f), (Plate(520f, 0.1f), 0.6f, 0.25f), (Plate(540f, 0.1f), 0.6f, 0.36f), (Plate(560f, 0.1f), 0.7f, 0.46f), (Plate(580f, 0.1f), 0.7f, 0.55f), (Plate(600f, 0.1f), 0.8f, 0.63f), (Plate(620f, 0.1f), 0.8f, 0.7f), (Swell(0.95f, 200f, 900f), 3f, 0f));
            d["bud"] = Mix((Env(Sweep(0.22f, 180f, 520f, 0.6f, 1), Decay(0.09f)), 1f, 0f), (Leaf(0.2f, 900f, 2000f), 0.4f, 0f));
            d["steam_blast"] = Mix((Env(Svf(Noise(1.3f), 1800f, 3600f, 0.5f, 1), t => Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((1.3f - t) / 0.7f)), 1f, 0f), (Thump(90f, 0.3f), 0.8f, 0f));
            d["tray"] = Mix((Env(Svf(Noise(0.35f), 700f, 2600f, 0.4f, 1), Bell(0.35f)), 0.9f, 0f), (Plate(880f, 0.4f), 0.6f, 0f));
            d["inhale"] = Env(Mix((Svf(Noise(2.4f), 900f, 1500f, 0.5f, 1), 1f, 0f), (Svf(Brown(2.4f), 260f, 420f, 0.5f, 0), 4f, 0f)), t => Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((2.4f - t) / 0.4f) * (0.85f + 0.15f * Mathf.Sin(t * 2f * Mathf.PI * 7f)));
            d["gulp"] = Mix((Env(Formant(Sweep(0.22f, 320f, 90f, 0.7f, 2), 520f, 0.4f), Decay(0.1f, 0.01f)), 1f, 0f), (Thump(120f, 0.16f), 0.8f, 0.12f));
            d["thread"] = Env(Sweep(0.3f, 1500f, 760f, 0.8f, 1), t => Decay(0.1f)(t) * (0.8f + 0.2f * Mathf.Sin(t * 200f)));
            d["web_spit"] = Mix((Env(Svf(Noise(0.16f), 1200f, 500f, 0.5f, 1), Decay(0.05f)), 1f, 0f), (Env(Sweep(0.18f, 520f, 160f, 0.7f), Decay(0.06f)), 0.7f, 0f));
            d["wasp_dive"] = Buzz(0.32f, 780f, 300f, 0.6f);
            d["vines"] = Mix((Leaf(0.5f, 600f, 2600f), 1f, 0f), (Crack(0.1f, 2000f, 600f), 0.9f, 0f), (Thump(110f, 0.25f), 0.9f, 0f));
            d["king_order"] = Mix((Env(Formant(Sweep(0.35f, 150f, 120f, 1f, 3), 700f, 0.35f), Bell(0.35f)), 1f, 0f), (Env(Formant(Sweep(0.55f, 185f, 110f, 1f, 3), 900f, 0.35f), Bell(0.55f)), 1f, 0.34f), (Plate(700f, 0.3f), 0.3f, 0.34f));
            d["king_sigh"] = Mix((Env(Svf(Noise(1.4f), 900f, 400f, 0.5f, 1), Bell(1.4f)), 0.7f, 0f), (Env(Formant(Sweep(1.2f, 170f, 85f, 0.8f, 2), 480f, 0.4f), Bell(1.2f)), 0.8f, 0f));
            d["king_eats"] = Mix((Crack(0.06f, 1600f, 700f), 1f, 0.1f), (Crack(0.06f, 1400f, 600f), 1f, 0.5f), (Crack(0.06f, 1500f, 650f), 1f, 0.95f), (d["gulp"], 0.7f, 1.25f));
            d["overheat"] = Mix((Env(Svf(Noise(0.6f), 5200f, 2200f, 0.5f, 1), Decay(0.2f)), 1f, 0f), (Plate(1250f, 0.4f), 0.5f, 0f));
            d["sneeze"] = Mix((Env(Svf(Noise(0.14f), 2600f, 3800f, 0.5f, 1), t => Mathf.Clamp01(t / 0.13f)), 0.5f, 0f), (Env(Svf(Noise(0.4f), 3200f, 900f, 0.6f, 1), Decay(0.1f, 0.004f)), 1.2f, 0.16f), (Env(Formant(Sweep(0.25f, 420f, 200f, 0.8f, 2), 1100f, 0.4f), Decay(0.09f)), 0.7f, 0.16f));
            d["peel_hit"] = Mix((Env(Svf(Noise(0.09f), 2400f, 700f, 0.5f, 0), Decay(0.025f)), 1f, 0f), (Thump(170f, 0.16f), 1f, 0f), (Metal(430f, 0.18f, new[] { 1f, 1.9f }, new[] { 1f, 0.4f }, new[] { 0.04f, 0.02f }), 0.4f, 0f));
            d["notice_flytrap"] = Mix((Leaf(0.25f, 900f, 2000f), 0.8f, 0f), (Crack(0.05f, 2400f, 1200f), 0.9f, 0.16f));
            d["notice_pepper-wasp"] = Buzz(0.35f, 260f, 420f, 0.5f);
            d["notice_pumpkin-spider"] = Mix((Crack(0.03f, 3800f, 2600f), 1f, 0f), (Crack(0.03f, 4000f, 2700f), 1f, 0.07f), (Crack(0.03f, 4300f, 2800f), 1f, 0.14f), (Crack(0.03f, 4600f, 2900f), 1f, 0.21f));
            d["notice_nectar-toad"] = Mix((Env(Formant(Sweep(0.35f, 140f, 190f, 1f, 2), 620f, 0.4f), Decay(0.16f, 0.02f)), 1f, 0f), (Drip(620f), 0.4f, 0.2f));
            d["notice_thorn-mole"] = Mix((Leaf(0.2f, 1200f, 2600f), 0.8f, 0f), (Squeak(620f, 880f, 0.1f), 0.5f, 0.08f));
            d["notice_fat-slime"] = Env(Sweep(0.3f, 150f, 260f, 0.7f), Decay(0.12f)); d["notice_fat-toad"] = Env(Formant(Sweep(0.5f, 75f, 58f, 1f, 2), 340f, 0.4f), Decay(0.24f, 0.03f));
            d["notice_fat-hen"] = Mix((Cluck(360f), 1f, 0f), (Cluck(390f), 1f, 0.16f), (Cluck(520f), 1.1f, 0.34f)); d["notice_tin-mouse"] = Mix((Squeak(1500f, 2000f, 0.08f), 0.7f, 0f), (Plate(900f, 0.15f), 0.5f, 0.06f));
            d["notice_soup-slime"] = Mix((Env(Sweep(0.18f, 230f, 460f, 0.7f), Decay(0.07f)), 1f, 0f), (Drip(360f), 0.5f, 0.08f));
            d["voice_fisherman"] = Mix((Syllable(120f, 0.1f, 420f, 2), 0.9f, 0f), (Drip(280f, 0.08f), 0.25f, 0.02f)); d["voice_vampire"] = Syllable(235f, 0.08f, 1250f, 1); d["voice_yeti"] = Env(Syllable(150f, 0.12f, 600f, 0), Bell(0.12f)); d["voice_king"] = Syllable(92f, 0.12f, 700f, 3); d["voice_tim"] = Syllable(190f, 0.07f, 800f, 0);
            d["ambient_garden"] = Room(74f, 9f); d["ambient_king"] = Room(52f, 9f);
            return d;
        }

        [MenuItem("Kitchen/Synthesize placeholder sounds")]
        public static List<string> WriteAll()
        {
            Directory.CreateDirectory(Dir);
            var written = new List<string>();
            foreach (var kv in Build())
            {
                var x = kv.Value;
                bool loop = kv.Key.StartsWith("ambient");
                float peak = 1e-6f;
                foreach (var v in x) peak = Mathf.Max(peak, Mathf.Abs(v));
                float g = (loop ? 0.5f : 0.89f) / peak;
                int fade = (int)(0.005f * SR);
                for (int i = 0; i < x.Length; i++)
                {
                    float e = 1f;
                    if (!loop)
                    {
                        if (i < fade) e = i / (float)fade;
                        if (i > x.Length - fade) e = (x.Length - i) / (float)fade;
                    }
                    x[i] = Mathf.Clamp(x[i] * g * e, -1f, 1f);
                }
                string path = $"{Dir}/{kv.Key}.wav";
                WriteWav(path, x);
                written.Add(path);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var p in written)
            {
                var imp = (AudioImporter)AssetImporter.GetAtPath(p);
                var s = imp.defaultSampleSettings;
                bool amb = p.Contains("ambient");
                s.loadType = amb ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = amb ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                imp.defaultSampleSettings = s;
                imp.forceToMono = true;
                imp.loadInBackground = false;
                imp.SaveAndReimport();
            }
            Debug.Log($"[SfxSynth] wrote {written.Count} clips");
            return written;
        }

        static void WriteWav(string path, float[] x)
        {
            using var f = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(f);
            int bytes = x.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
            foreach (var v in x) w.Write((short)Mathf.RoundToInt(v * 32767f));
        }
    }
}
