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
            d["voice_goblin"] = Syllable(330f, 0.075f, 1500f, 2);
            d["ambient_bakery"] = Room(61f, 9f);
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
