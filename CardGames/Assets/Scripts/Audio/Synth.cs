using System;
using UnityEngine;

namespace CardGames.Audio
{
    /// <summary>
    /// Процедурный синтезатор: генерирует фоновую музыку (свои лаунж-петли) и звуки карт прямо в коде,
    /// без внешних аудиофайлов.
    /// </summary>
    public static class Synth
    {
        public const int Rate = 22050;

        enum Wave { Pad, Bass, Pluck, Bell }

        static float Mtof(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        // ---------- музыка ----------

        /// <summary>Спокойная петля для меню: Cmaj7 – Am7 – Dm7 – G7, 80 bpm.</summary>
        public static AudioClip MenuMusic()
        {
            int[][] chords =
            {
                new[] { 55, 59, 60, 64 }, new[] { 55, 57, 60, 64 }, new[] { 53, 57, 60, 62 }, new[] { 53, 55, 59, 62 },
                new[] { 55, 59, 60, 64 }, new[] { 55, 57, 60, 64 }, new[] { 53, 57, 60, 62 }, new[] { 53, 55, 59, 65 },
            };
            int[] bass = { 36, 45, 38, 43, 36, 45, 38, 43 };
            return Music("MenuLoop", 80f, chords, bass, drums: false, arpPerBeat: 1, seed: 7);
        }

        /// <summary>Лаунж-петля для игры в миноре: Am7 – Dm7 – G7 – Cmaj7 – Fmaj7 – Bm7b5 – E7 – Am, 96 bpm.</summary>
        public static AudioClip GameMusic()
        {
            int[][] chords =
            {
                new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 62 }, new[] { 55, 59, 62, 65 }, new[] { 55, 59, 60, 64 },
                new[] { 57, 60, 64, 65 }, new[] { 57, 59, 62, 65 }, new[] { 56, 59, 62, 64 }, new[] { 57, 60, 64, 69 },
            };
            int[] bass = { 45, 38, 43, 36, 41, 47, 40, 45 };
            return Music("GameLoop", 96f, chords, bass, drums: true, arpPerBeat: 2, seed: 11);
        }

        static AudioClip Music(string name, float bpm, int[][] chords, int[] bass, bool drums, int arpPerBeat, int seed)
        {
            float beat = 60f / bpm;
            float bar = beat * 4f;
            int len = (int)(chords.Length * bar * Rate);
            var buf = new float[len];
            var rnd = new System.Random(seed);
            int[] arpPattern = { 0, 2, 1, 3, 2, 1, 3, 0 };

            for (int b = 0; b < chords.Length; b++)
            {
                float t0 = b * bar;
                var ch = chords[b];

                foreach (int m in ch)
                    Tone(buf, t0, bar, Mtof(m), 0.045f, Wave.Pad, 0.35f, 0.6f);

                Tone(buf, t0, beat * 1.6f, Mtof(bass[b]), 0.26f, Wave.Bass, 0.01f, 0.2f);
                Tone(buf, t0 + beat * 2f, beat * 1.2f, Mtof(bass[b] + (b % 2 == 0 ? 7 : 0)), 0.2f, Wave.Bass, 0.01f, 0.2f);
                if (drums) Tone(buf, t0 + beat * 3.5f, beat * 0.5f, Mtof(bass[b] + 12), 0.12f, Wave.Bass, 0.01f, 0.1f);

                int steps = 4 * arpPerBeat;
                for (int s = 0; s < steps; s++)
                {
                    // немного «живости»: иногда пропускаем ноту
                    if (rnd.NextDouble() < 0.12) continue;
                    float swing = (arpPerBeat == 2 && s % 2 == 1) ? beat * 0.08f : 0f;
                    float ts = t0 + s * beat / arpPerBeat + swing;
                    int note = ch[arpPattern[(s + b) % arpPattern.Length] % ch.Length] + 12;
                    Tone(buf, ts, beat / arpPerBeat * 2f, Mtof(note), drums ? 0.07f : 0.09f,
                         drums ? Wave.Pluck : Wave.Bell, 0.004f, 0.3f);
                }

                if (drums)
                {
                    for (int q = 0; q < 4; q++)
                    {
                        float tb = t0 + q * beat;
                        if (q == 0 || q == 2) Kick(buf, tb, 0.5f);
                        if (q == 1 || q == 3) Noise(buf, tb, 0.18f, 0.12f, 22f, rnd, highpass: false);
                        Noise(buf, tb + beat * 0.5f + beat * 0.08f, 0.05f, 0.06f, 70f, rnd, highpass: true);
                        Noise(buf, tb, 0.04f, 0.035f, 90f, rnd, highpass: true);
                    }
                }
            }
            return ToClip(name, buf, 0.7f);
        }

        static void Tone(float[] buf, float start, float dur, float freq, float amp, Wave w, float attack, float release)
        {
            int len = buf.Length;
            int s0 = (int)(start * Rate);
            int n = (int)((dur + release) * Rate);
            float twoPi = Mathf.PI * 2f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env;
                switch (w)
                {
                    case Wave.Pad:
                        env = Mathf.Min(1f, t / attack) * (t < dur ? 1f : Mathf.Max(0f, 1f - (t - dur) / release));
                        break;
                    case Wave.Bass:
                        env = Mathf.Min(1f, t / attack) * Mathf.Exp(-t * 2.5f) * (t < dur ? 1f : Mathf.Max(0f, 1f - (t - dur) / release));
                        break;
                    case Wave.Bell:
                        env = Mathf.Min(1f, t / attack) * Mathf.Exp(-t * 3.5f);
                        break;
                    default:
                        env = Mathf.Min(1f, t / attack) * Mathf.Exp(-t * 7f);
                        break;
                }
                if (env < 0.0005f && t > attack) { if (w != Wave.Pad || t > dur) break; }

                float p = twoPi * freq * t;
                float v;
                switch (w)
                {
                    case Wave.Pad: v = Mathf.Sin(p) * 0.6f + Mathf.Sin(p * 1.004f) * 0.4f + Mathf.Sin(p * 2f) * 0.12f; break;
                    case Wave.Bass: v = Mathf.Sin(p) + Mathf.Sin(p * 2f) * 0.25f * Mathf.Exp(-t * 6f); break;
                    case Wave.Bell: v = Mathf.Sin(p) + Mathf.Sin(p * 3.01f) * 0.25f * Mathf.Exp(-t * 6f) + Mathf.Sin(p * 2f) * 0.2f; break;
                    default: v = Mathf.Sin(p) + Mathf.Sin(p * 2f) * 0.45f * Mathf.Exp(-t * 9f) + Mathf.Sin(p * 3f) * 0.2f * Mathf.Exp(-t * 14f); break;
                }
                buf[(s0 + i) % len] += amp * env * v;
            }
        }

        static void Kick(float[] buf, float start, float amp)
        {
            int len = buf.Length;
            int s0 = (int)(start * Rate);
            int n = (int)(0.3f * Rate);
            float phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = 48f + 95f * Mathf.Exp(-t * 28f);
                phase += 2f * Mathf.PI * f / Rate;
                buf[(s0 + i) % len] += Mathf.Sin(phase) * Mathf.Exp(-t * 12f) * amp;
            }
        }

        static void Noise(float[] buf, float start, float dur, float amp, float decay, System.Random rnd, bool highpass)
        {
            int len = buf.Length;
            int s0 = (int)(start * Rate);
            int n = (int)(dur * Rate);
            float prev = 0, lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rnd.NextDouble() * 2 - 1);
                float y;
                if (highpass) { y = x - prev; prev = x; }
                else { lp += (x - lp) * 0.35f; y = lp; }
                buf[(s0 + i) % len] += y * Mathf.Exp(-t * decay) * amp;
            }
        }

        // ---------- звуки ----------

        public static AudioClip Sfx(string key)
        {
            var rnd = new System.Random(key.GetHashCode());
            float[] buf;
            switch (key)
            {
                case "click":
                    buf = new float[(int)(0.08f * Rate)];
                    ToneOnce(buf, 0, 0.06f, 1300, 0.5f, 60f);
                    break;
                case "play":
                case "beat":
                    buf = new float[(int)(0.15f * Rate)];
                    NoiseOnce(buf, 0, 0.12f, 0.9f, 45f, rnd);
                    ToneOnce(buf, 0, 0.1f, key == "play" ? 170f : 230f, 0.6f, 35f);
                    break;
                case "deal":
                    buf = new float[(int)(0.3f * Rate)];
                    for (int k = 0; k < 3; k++) NoiseOnce(buf, k * 0.08f, 0.06f, 0.6f, 70f, rnd);
                    break;
                case "bito":
                    buf = new float[(int)(0.4f * Rate)];
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.38f));
                        buf[i] = (float)(rnd.NextDouble() * 2 - 1) * env * 0.35f;
                    }
                    Smooth(buf, 0.25f);
                    break;
                case "take":
                    buf = new float[(int)(0.35f * Rate)];
                    Sweep(buf, 520f, 180f, 0.5f);
                    break;
                case "transfer":
                    buf = new float[(int)(0.3f * Rate)];
                    Sweep(buf, 300f, 820f, 0.45f);
                    break;
                case "win":
                    buf = new float[(int)(1.2f * Rate)];
                    int[] up = { 72, 76, 79, 84 };
                    for (int k = 0; k < up.Length; k++) ToneOnce(buf, k * 0.13f, 0.6f, Mtof(up[k]), 0.4f, 4f);
                    break;
                case "lose":
                    buf = new float[(int)(1.2f * Rate)];
                    int[] down = { 67, 63, 60, 55 };
                    for (int k = 0; k < down.Length; k++) ToneOnce(buf, k * 0.18f, 0.6f, Mtof(down[k]), 0.4f, 4f);
                    break;
                default:
                    buf = new float[(int)(0.1f * Rate)];
                    ToneOnce(buf, 0, 0.08f, 880, 0.4f, 40f);
                    break;
            }
            return ToClip("sfx_" + key, buf, 0.8f);
        }

        static void ToneOnce(float[] buf, float start, float dur, float freq, float amp, float decay)
        {
            int s0 = (int)(start * Rate);
            int n = Math.Min((int)(dur * Rate), buf.Length - s0);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * decay);
                buf[s0 + i] += (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * freq * t)) * env * amp;
            }
        }

        static void NoiseOnce(float[] buf, float start, float dur, float amp, float decay, System.Random rnd)
        {
            int s0 = (int)(start * Rate);
            int n = Math.Min((int)(dur * Rate), buf.Length - s0);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = (float)(rnd.NextDouble() * 2 - 1);
                lp += (x - lp) * 0.5f;
                buf[s0 + i] += lp * Mathf.Exp(-t * decay) * amp;
            }
        }

        static void Sweep(float[] buf, float f0, float f1, float amp)
        {
            float phase = 0;
            float dur = buf.Length / (float)Rate;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(f0, f1, t / dur);
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Min(1f, t / 0.01f) * (1f - t / dur);
                buf[i] = (Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2f)) * env * amp;
            }
        }

        static void Smooth(float[] buf, float k)
        {
            float y = 0;
            for (int i = 0; i < buf.Length; i++) { y += (buf[i] - y) * k; buf[i] = y * 2f; }
        }

        static AudioClip ToClip(string name, float[] buf, float peak)
        {
            float max = 0.0001f;
            foreach (var v in buf) max = Mathf.Max(max, Mathf.Abs(v));
            float g = peak / max;
            for (int i = 0; i < buf.Length; i++) buf[i] *= g;
            var clip = AudioClip.Create(name, buf.Length, 1, Rate, false);
            clip.SetData(buf, 0);
            return clip;
        }
    }
}
