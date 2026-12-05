using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Procedural sound (no audio files). Adaptive music per GDD §6: wind + glass chimes before restoration,
    /// then a plucked-guitar layer (first sprinkler), then kalimba + birds (Zone 1 restored).
    /// </summary>
    public class AudioFX : MonoBehaviour
    {
        const int Rate = 22050;
        AudioSource wind, suck, spray, repair, charge, motor, guitar, kalimba, one;
        AudioSource[] pool;
        int poolIdx;
        AudioClip tok, pop, build, place, deny, beep, chime, boot, powerDown, step, toast, glass;
        AudioClip[] birds;
        // juice pass (all procedural): pickups per resource, tool start/stop, craft, ghost, restore, pots, battery, UI, steps, water
        AudioSource water, ui;
        AudioClip pickScrap, pickGlass, pickCopper, pickSeed, pickWater, pickAmber, pickPart;
        AudioClip magOn, magOff, sprayOn_, sprayOff, repOn, repOff;
        AudioClip craftStart, craftDone, ghostOk, ghostBad, placePop, restoreWave, potWake, potBloom, batTick;
        AudioClip uiClick, uiOpen, uiClose, valve, flow, bloom, plip;
        AudioClip[] steps;
        bool wasSuck, wasSpray, wasRepair;
        float waterTarget, plipT = 2f, lastPickT;
        int stepIdx;
        public static int PlayedCount;   // capture/audit: one-shots actually played
        float guitarTarget, kalimbaTarget, chimeTimer = 3f, birdTimer = 5f;
        bool birdsOn;
        public static AudioFX I { get; private set; }

        public static AudioFX Create(Transform parent)
        {
            var go = new GameObject("AudioFX");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<AudioFX>();
            a.Init();
            I = a;
            return a;
        }

        void Init()
        {
            one = gameObject.AddComponent<AudioSource>();
            one.playOnAwake = false;
            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
            }
            wind = Loop(NoiseClip("Wind", 8f, 0.992f, 0.9f, 0f, true), 0.10f, true);
            suck = Loop(MagnetLoop(), 0f, false);
            spray = Loop(SprayLoop(), 0f, false);
            repair = Loop(RepairLoop(), 0f, false);
            charge = Loop(BuzzClip("Charge", 2f, 330f), 0f, false);
            motor = Loop(BuzzClip("Motor", 2f, 70f), 0f, false);
            guitar = Loop(GuitarLoop(), 0f, true);
            kalimba = Loop(KalimbaLoop(), 0f, true);

            tok = Pluck("Tok", 1200f, 0.08f, 0.5f, 30f);
            pop = Sweep("Pop", 500f, 1400f, 0.14f, 0.35f);
            build = Arp("Build", new[] { 523.3f, 659.3f, 784f, 1046.5f }, 0.09f, 0.35f);
            place = Sweep("Place", 220f, 90f, 0.18f, 0.5f);
            deny = Sweep("Deny", 260f, 170f, 0.22f, 0.3f);
            beep = Arp("Beep", new[] { 880f, 660f }, 0.12f, 0.25f);
            chime = Bell("Chime", new[] { 523.3f, 659.3f, 784f, 987.8f, 1174.7f }, 3.5f, 0.22f);
            boot = Arp("Boot", new[] { 392f, 523.3f, 784f }, 0.12f, 0.3f);
            powerDown = Sweep("PowerDown", 600f, 120f, 0.7f, 0.3f);
            step = Pluck("Step", 180f, 0.05f, 0.25f, 60f);
            toast = Arp("Toast", new[] { 784f, 1046.5f }, 0.07f, 0.18f);
            glass = Bell("Glass", new[] { 1567.98f }, 3f, 0.12f);
            InitJuice();
            birds = new[] { Bird("Bird1", 2800f, 3600f, 0.12f, 3), Bird("Bird2", 3400f, 2600f, 0.1f, 4), Bird("Bird3", 2200f, 3000f, 0.18f, 2) };
        }

        AudioSource Loop(AudioClip c, float vol, bool play)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c;
            s.loop = true;
            s.playOnAwake = false;
            s.volume = vol;
            if (play) s.Play();
            return s;
        }

        // ---------- synthesis ----------
        static AudioClip Make(string name, float[] d)
        {
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip NoiseClip(string name, float sec, float lp, float gain, float hum, bool gusts)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            var r = new System.Random(name.GetHashCode());
            float y = 0f, y2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float x = (float)r.NextDouble() * 2f - 1f;
                y = lp * y + (1f - lp) * x;
                y2 = 0.5f * y2 + 0.5f * y;
                float v = y2 * (lp > 0.9f ? 9f : 2.5f);
                if (gusts) v *= 0.6f + 0.4f * Mathf.Sin(i / (float)n * Mathf.PI * 4f) * Mathf.Sin(i / (float)n * Mathf.PI * 2f + 1f);
                if (hum > 0f) v += Mathf.Sin(2f * Mathf.PI * hum * i / Rate) * 0.25f;
                float edge = Mathf.Clamp01(Mathf.Min(i, n - 1 - i) / (Rate * 0.05f));
                d[i] = v * gain * edge;
            }
            return Make(name, d);
        }

        static AudioClip BuzzClip(string name, float sec, float f)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 2.01f * t) * 0.2f +
                          Mathf.Sin(2f * Mathf.PI * f * 0.5f * t) * 0.3f;
                v *= 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 6f * t);
                float edge = Mathf.Clamp01(Mathf.Min(i, n - 1 - i) / (Rate * 0.02f));
                d[i] = v * 0.18f * edge;
            }
            return Make(name, d);
        }

        static AudioClip Pluck(string name, float f, float sec, float gain, float decay)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 2000f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 2.7f * t)) * env * gain;
            }
            return Make(name, d);
        }

        static AudioClip Sweep(string name, float f0, float f1, float sec, float gain)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = Mathf.Lerp(f0, f1, t);
                ph += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.2f)) * (1f - t * 0.5f);
                d[i] = Mathf.Sin(ph) * env * gain;
            }
            return Make(name, d);
        }

        static AudioClip Arp(string name, float[] notes, float noteSec, float gain)
        {
            float total = noteSec * notes.Length + 0.5f;
            int n = (int)(Rate * total);
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int s0 = (int)(k * noteSec * Rate);
                for (int i = s0; i < n; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    float env = Mathf.Exp(-t * 6f) * Mathf.Clamp01(t * 800f);
                    d[i] += (Mathf.Sin(2f * Mathf.PI * notes[k] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[k] * t)) * env * gain;
                }
            }
            return Make(name, d);
        }

        static AudioClip Bell(string name, float[] notes, float sec, float gain)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int s0 = (int)(k * 0.11f * Rate);
                for (int i = s0; i < n; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    float env = Mathf.Exp(-t * 1.6f) * Mathf.Clamp01(t * 600f);
                    float f = notes[k];
                    d[i] += (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 3f)) * env * gain / Mathf.Sqrt(notes.Length);
                }
            }
            return Make(name, d);
        }

        static AudioClip Bird(string name, float f0, float f1, float chirp, int count)
        {
            float total = count * chirp * 1.6f + 0.2f;
            int n = (int)(Rate * total);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                int c = (int)(t / (chirp * 1.6f));
                float lt = t - c * chirp * 1.6f;
                if (c >= count || lt > chirp) continue;
                float u = lt / chirp;
                float f = Mathf.Lerp(f0, f1, u) + Mathf.Sin(u * 40f) * 120f;
                ph += 2f * Mathf.PI * f / Rate;
                d[i] = Mathf.Sin(ph) * Mathf.Sin(Mathf.PI * u) * 0.12f;
            }
            return Make(name, d);
        }

        /// <summary>Karplus-Strong strummed chords, 16 s loop (C - Am - F - G).</summary>
        static AudioClip GuitarLoop()
        {
            float sec = 16f;
            int n = (int)(Rate * sec);
            var d = new float[n];
            float[][] chords =
            {
                new[] { 130.8f, 196f, 261.6f, 329.6f, 392f },
                new[] { 110f, 164.8f, 220f, 261.6f, 329.6f },
                new[] { 87.3f, 174.6f, 220f, 261.6f, 349.2f },
                new[] { 98f, 146.8f, 196f, 246.9f, 392f }
            };
            var r = new System.Random(7);
            for (int bar = 0; bar < 4; bar++)
            {
                for (int strum = 0; strum < 2; strum++)
                {
                    float tStart = bar * 4f + strum * 2f;
                    var ch = chords[bar];
                    for (int s = 0; s < ch.Length; s++)
                        KS(d, (int)((tStart + s * 0.035f) * Rate), ch[s], strum == 0 ? 0.11f : 0.07f, r);
                }
            }
            return Make("Guitar", d);
        }

        static void KS(float[] d, int start, float f, float gain, System.Random r)
        {
            int period = Mathf.Max(2, Mathf.RoundToInt(Rate / f));
            var buf = new float[period];
            for (int i = 0; i < period; i++) buf[i] = (float)r.NextDouble() * 2f - 1f;
            int len = (int)(Rate * 3.5f);
            int idx = 0;
            for (int i = 0; i < len; i++)
            {
                int o = (start + i) % d.Length;
                float v = buf[idx];
                int nx = (idx + 1) % period;
                buf[idx] = 0.5f * (buf[idx] + buf[nx]) * 0.996f;
                idx = nx;
                d[o] += v * gain;
            }
        }

        /// <summary>Kalimba pentatonic pattern, 16 s loop.</summary>
        static AudioClip KalimbaLoop()
        {
            float sec = 16f;
            int n = (int)(Rate * sec);
            var d = new float[n];
            float[] scale = { 523.3f, 587.3f, 659.3f, 784f, 880f, 1046.5f, 1174.7f };
            int[] pattern = { 0, 2, 4, 3, -1, 2, 5, 4, 3, -1, 1, 3, 2, 4, -1, 6, 5, 3, 4, -1, 2, 0, 1, 2, 4, -1, 3, 5, 6, 5, -1, -1 };
            float step = sec / pattern.Length;
            for (int k = 0; k < pattern.Length; k++)
            {
                if (pattern[k] < 0) continue;
                float f = scale[pattern[k]];
                int s0 = (int)(k * step * Rate);
                int len = (int)(Rate * 2.2f);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)Rate;
                    float env = Mathf.Exp(-t * 2.4f) * Mathf.Clamp01(t * 1500f);
                    float v = Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * f * 5.4f * t) * Mathf.Exp(-t * 14f);
                    d[(s0 + i) % n] += v * env * 0.09f;
                }
            }
            return Make("Kalimba", d);
        }

        // ---------- juice clips ----------
        void InitJuice()
        {
            water = Loop(WaterLoop(), 0f, false);
            ui = gameObject.AddComponent<AudioSource>(); ui.playOnAwake = false;
            pickScrap = Tink("PickScrap", 1320f, new[] { 1f, 2.76f, 5.4f }, new[] { 1f, 0.4f, 0.15f }, 26f, 0.32f, 0.004f);
            pickGlass = Tink("PickGlass", 2093f, new[] { 1f, 2.0f, 3.01f }, new[] { 1f, 0.3f, 0.12f }, 9f, 0.22f, 0f);
            pickCopper = Tink("PickCopper", 784f, new[] { 1f, 1.5f, 2.51f }, new[] { 1f, 0.5f, 0.2f }, 12f, 0.3f, 0f);
            pickSeed = Tink("PickSeed", 660f, new[] { 1f, 2f }, new[] { 1f, 0.25f }, 30f, 0.34f, 0.006f);
            pickWater = Blip("PickWater", 380f, 980f, 0.11f, 0.32f);
            pickAmber = Tink("PickAmber", 523.3f, new[] { 1f, 2.2f, 3.9f }, new[] { 1f, 0.35f, 0.1f }, 18f, 0.34f, 0.003f);
            pickPart = Arp("PickPart", new[] { 659.3f, 987.8f }, 0.06f, 0.2f);
            magOn = Blip("MagOn", 160f, 360f, 0.16f, 0.28f);
            magOff = Blip("MagOff", 340f, 140f, 0.14f, 0.22f);
            sprayOn_ = NoiseBurst("SprayOn", 0.18f, 0.35f, 0.3f, 0.02f);
            sprayOff = NoiseBurst("SprayOff", 0.12f, 0.6f, 0.18f, 0.005f);
            repOn = Blip("RepOn", 520f, 880f, 0.09f, 0.22f);
            repOff = Blip("RepOff", 700f, 420f, 0.08f, 0.18f);
            craftStart = Whirr("CraftStart", 0.55f, 0.22f);
            craftDone = Bell("CraftDone", new[] { 784f, 987.8f, 1174.7f, 1568f }, 1.6f, 0.2f);
            ghostOk = Tink("GhostOk", 1568f, new[] { 1f }, new[] { 1f }, 60f, 0.2f, 0f);
            ghostBad = Tink("GhostBad", 220f, new[] { 1f, 1.5f }, new[] { 1f, 0.3f }, 40f, 0.25f, 0f);
            placePop = PlaceThump();
            restoreWave = Shimmer("RestoreWave", 2.4f, 0.16f);
            potWake = Bell("PotWake", new[] { 523.3f, 659.3f, 784f }, 1.6f, 0.18f);
            potBloom = Bell("PotBloom", new[] { 659.3f, 784f, 987.8f, 1318.5f, 1568f }, 2.6f, 0.2f);
            batTick = Arp("BatTick", new[] { 1046.5f, 880f }, 0.08f, 0.14f);
            uiClick = Tink("UiClick", 1760f, new[] { 1f, 2.4f }, new[] { 1f, 0.2f }, 80f, 0.22f, 0.002f);
            uiOpen = Blip("UiOpen", 600f, 1100f, 0.09f, 0.16f);
            uiClose = Blip("UiClose", 1000f, 560f, 0.08f, 0.14f);
            valve = ValveClip();
            flow = NoiseBurst("Flow", 1.4f, 0.85f, 0.35f, 0.25f);
            bloom = Tink("Bloom", 880f, new[] { 1f, 2f }, new[] { 1f, 0.2f }, 14f, 0.18f, 0f);
            plip = Blip("Plip", 900f, 1900f, 0.05f, 0.16f);
            steps = new[] { StepClip("StepA", 1), StepClip("StepB", 2), StepClip("StepC", 3) };
        }

        /// <summary>Struck metal/glass: inharmonic partials with their own decays, plus an optional click of noise.</summary>
        static AudioClip Tink(string name, float f, float[] ratios, float[] amps, float decay, float gain, float click)
        {
            float sec = Mathf.Clamp(5f / decay, 0.08f, 0.9f);
            int n = (int)(Rate * sec);
            var d = new float[n];
            var r = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                for (int k = 0; k < ratios.Length; k++) v += Mathf.Sin(2f * Mathf.PI * f * ratios[k] * t) * amps[k] * Mathf.Exp(-t * decay * (1f + k * 0.6f));
                if (click > 0f && t < click) v += ((float)r.NextDouble() * 2f - 1f) * (1f - t / click) * 0.6f;
                d[i] = v * gain * Mathf.Clamp01(t * 3000f);
            }
            return Make(name, d);
        }

        /// <summary>Soft round "bloop" (sine glide with a fast in, smooth out).</summary>
        static AudioClip Blip(string name, float f0, float f1, float sec, float gain)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float f = Mathf.Lerp(f0, f1, 1f - (1f - u) * (1f - u));
                ph += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Clamp01(u * 25f) * Mathf.Pow(1f - u, 1.6f);
                d[i] = (Mathf.Sin(ph) + 0.15f * Mathf.Sin(ph * 2f)) * env * gain;
            }
            return Make(name, d);
        }

        static AudioClip NoiseBurst(string name, float sec, float lp, float gain, float attack)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            var r = new System.Random(name.GetHashCode());
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = i / (float)n;
                y = lp * y + (1f - lp) * ((float)r.NextDouble() * 2f - 1f);
                float env = (attack > 0f ? Mathf.Clamp01(t / attack) : 1f) * Mathf.Pow(1f - u, 1.5f);
                d[i] = y * env * gain * (lp > 0.7f ? 3f : 1.2f);
            }
            return Make(name, d);
        }

        /// <summary>Little printer motor spinning up (rising buzz with soft ticks).</summary>
        static AudioClip Whirr(string name, float sec, float gain)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n, t = i / (float)Rate;
                float f = Mathf.Lerp(90f, 260f, Mathf.Sqrt(u));
                ph += 2f * Mathf.PI * f / Rate;
                float v = Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2f) * 0.25f + Mathf.Sin(ph * 3f) * 0.1f;
                float tick = Mathf.Exp(-((t * 14f) % 1f) * 40f) * 0.4f * Mathf.Sin(2f * Mathf.PI * 1800f * t);
                float env = Mathf.Clamp01(u * 8f) * Mathf.Clamp01((1f - u) * 5f);
                d[i] = (v + tick) * env * gain;
            }
            return Make(name, d);
        }

        static AudioClip PlaceThump()
        {
            int n = (int)(Rate * 0.45f);
            var d = new float[n];
            var r = new System.Random(5);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 70f, Mathf.Clamp01(t * 8f)) * t) * Mathf.Exp(-t * 18f);
                y = 0.8f * y + 0.2f * ((float)r.NextDouble() * 2f - 1f);
                float dust = y * Mathf.Exp(-t * 30f) * 1.2f;
                float sparkle = t > 0.06f ? Mathf.Sin(2f * Mathf.PI * 1568f * t) * Mathf.Exp(-(t - 0.06f) * 12f) * 0.25f : 0f;
                d[i] = (body * 0.8f + dust + sparkle) * 0.5f * Mathf.Clamp01(t * 2000f);
            }
            return Make("PlacePop", d);
        }

        /// <summary>Restoration wave: soft rising pentatonic glissando over an airy swell.</summary>
        static AudioClip Shimmer(string name, float sec, float gain)
        {
            int n = (int)(Rate * sec);
            var d = new float[n];
            float[] sc = { 523.3f, 587.3f, 659.3f, 784f, 880f, 1046.5f, 1174.7f, 1318.5f, 1568f, 1760f };
            var r = new System.Random(11);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                y = 0.97f * y + 0.03f * ((float)r.NextDouble() * 2f - 1f);
                d[i] = y * 4f * Mathf.Sin(Mathf.PI * u) * gain * 0.5f;
            }
            for (int k = 0; k < sc.Length; k++)
            {
                int s0 = (int)(k * 0.12f * Rate);
                for (int i = s0; i < n; i++)
                {
                    float t = (i - s0) / (float)Rate;
                    float env = Mathf.Exp(-t * 2.2f) * Mathf.Clamp01(t * 400f);
                    d[i] += Mathf.Sin(2f * Mathf.PI * sc[k] * t) * env * gain * 0.55f;
                }
            }
            return Make(name, d);
        }

        static AudioClip ValveClip()
        {
            int n = (int)(Rate * 0.9f);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = i / (float)n;
                // rusty squeak, then ratchet clicks
                float f = 700f + 220f * Mathf.Sin(t * 9f) + 120f * Mathf.Sin(t * 23f);
                ph += 2f * Mathf.PI * f / Rate;
                float squeak = Mathf.Sin(ph) * Mathf.Clamp01(u * 10f) * Mathf.Clamp01((0.45f - u) * 8f) * 0.25f;
                float clk = Mathf.Exp(-((t * 11f) % 1f) * 60f) * Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.35f * Mathf.Clamp01((u - 0.2f) * 5f);
                d[i] = (squeak + clk) * Mathf.Clamp01((1f - u) * 6f);
            }
            return Make("Valve", d);
        }

        static AudioClip StepClip(string name, int seed)
        {
            int n = (int)(Rate * 0.08f);
            var d = new float[n];
            var r = new System.Random(seed);
            float y = 0f;
            float f = 120f + seed * 18f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                y = 0.75f * y + 0.25f * ((float)r.NextDouble() * 2f - 1f);
                float v = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 70f) + y * Mathf.Exp(-t * 90f) * 0.8f;
                d[i] = v * 0.4f * Mathf.Clamp01(t * 3000f);
            }
            return Make(name, d);
        }

        /// <summary>Seamless loop: the tail is cross-faded into the head.</summary>
        static AudioClip MakeLoop(string name, float[] raw, int fade)
        {
            int n = raw.Length - fade;
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = raw[i];
            for (int i = 0; i < fade; i++) { float w = i / (float)fade; d[i] = raw[i] * w + raw[n + i] * (1f - w); }
            return Make(name, d);
        }

        static AudioClip MagnetLoop()
        {
            int fade = Rate / 4, n = Rate * 2 + fade;
            var d = new float[n];
            var r = new System.Random(3);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                y = 0.93f * y + 0.07f * ((float)r.NextDouble() * 2f - 1f);
                float hum = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.18f;
                hum *= 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 4f * t);
                d[i] = (hum * 0.2f + y * 1.4f) * 0.9f;
            }
            return MakeLoop("MagnetLoop", d, fade);
        }

        static AudioClip SprayLoop()
        {
            int fade = Rate / 4, n = Rate * 2 + fade;
            var d = new float[n];
            var r = new System.Random(4);
            float y = 0f, y2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                y = 0.55f * y + 0.45f * ((float)r.NextDouble() * 2f - 1f);
                y2 = 0.5f * y2 + 0.5f * y;
                d[i] = y2 * 0.32f * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 7f * t));
            }
            return MakeLoop("SprayLoop", d, fade);
        }

        static AudioClip RepairLoop()
        {
            int fade = Rate / 4, n = Rate * 2 + fade;
            var d = new float[n];
            var r = new System.Random(5);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 495f * t) * 0.15f + Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.1f;
                v *= 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 9f * t);
                if (r.NextDouble() < 0.0015) v += 0.6f;   // tiny welding crackle
                d[i] = v * 0.16f;
            }
            return MakeLoop("RepairLoop", d, fade);
        }

        static AudioClip WaterLoop()
        {
            int fade = Rate / 2, n = Rate * 8 + fade;
            var d = new float[n];
            var r = new System.Random(8);
            float y = 0f, y2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                y = 0.96f * y + 0.04f * ((float)r.NextDouble() * 2f - 1f);
                y2 = 0.9f * y2 + 0.1f * y;
                float lap = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 0.37f * t) * Mathf.Sin(2f * Mathf.PI * 0.23f * t + 1f);
                d[i] = y2 * 9f * lap;
            }
            // little drips
            for (int k = 0; k < 9; k++)
            {
                int s0 = (int)(r.NextDouble() * (n - Rate * 0.1f));
                float f0 = 700f + (float)r.NextDouble() * 500f, ph = 0f;
                for (int i = 0; i < Rate * 0.06f; i++)
                {
                    float u = i / (Rate * 0.06f);
                    ph += 2f * Mathf.PI * (f0 + 1200f * u) / Rate;
                    d[s0 + i] += Mathf.Sin(ph) * (1f - u) * 0.12f;
                }
            }
            return MakeLoop("WaterLoop", d, fade);
        }

        // ---------- API ----------
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            guitar.volume = Mathf.MoveTowards(guitar.volume, guitarTarget, dt * 0.08f);
            kalimba.volume = Mathf.MoveTowards(kalimba.volume, kalimbaTarget, dt * 0.08f);
            if (water != null)
            {
                if (waterTarget > 0f && !water.isPlaying) water.Play();
                water.volume = Mathf.MoveTowards(water.volume, waterTarget, dt * 0.12f);
                if (water.volume <= 0f && water.isPlaying && waterTarget <= 0f) water.Pause();
                if (waterTarget > 0f)
                {
                    plipT -= dt;
                    if (plipT <= 0f) { plipT = Random.Range(1.2f, 3.5f); Play(plip, waterTarget * 1.4f, Random.Range(0.8f, 1.3f)); }
                }
            }
            chimeTimer -= dt;
            if (chimeTimer <= 0f)
            {
                chimeTimer = Random.Range(5f, 11f);
                float[] p = { 0.5f, 0.56f, 0.63f, 0.75f, 0.84f, 1f };
                Play(glass, 0.35f, p[Random.Range(0, p.Length)]);
            }
            if (birdsOn)
            {
                birdTimer -= dt;
                if (birdTimer <= 0f)
                {
                    birdTimer = Random.Range(3f, 8f);
                    one.PlayOneShot(birds[Random.Range(0, birds.Length)], 0.4f);
                }
            }
        }

        public void SetMusicStage(int stage)
        {
            guitarTarget = stage >= 1 ? 0.55f : 0f;
            kalimbaTarget = stage >= 2 ? 0.5f : 0f;
            birdsOn = stage >= 2;
        }

        static void Fade(AudioSource s, float target)
        {
            if (s == null) return;
            if (target > 0f && !s.isPlaying) s.Play();
            s.volume = Mathf.MoveTowards(s.volume, target, Time.unscaledDeltaTime * 3f);
            if (s.volume <= 0f && s.isPlaying && target <= 0f) s.Pause();
        }

        public void SetLoops(bool suckOn, bool sprayOn, bool repairOn, bool chargeOn, float motorLevel)
        {
            if (suckOn != wasSuck) { Play(suckOn ? magOn : magOff, suckOn ? 0.32f : 0.26f); wasSuck = suckOn; }
            if (sprayOn != wasSpray) { Play(sprayOn ? sprayOn_ : sprayOff, sprayOn ? 0.3f : 0.24f); wasSpray = sprayOn; }
            if (repairOn != wasRepair) { Play(repairOn ? repOn : repOff, repairOn ? 0.28f : 0.22f); wasRepair = repairOn; }
            Fade(suck, suckOn ? 0.3f : 0f);
            Fade(spray, sprayOn ? 0.28f : 0f);
            Fade(repair, repairOn ? 0.24f : 0f);
            Fade(charge, chargeOn ? 0.08f : 0f);
            Fade(motor, motorLevel * 0.3f);
            if (motor != null) motor.pitch = 0.7f + motorLevel * 0.8f;
        }

        void Play(AudioClip c, float vol, float pitch = 1f)
        {
            if (pool == null || c == null) return;
            var src = pool[poolIdx];
            poolIdx = (poolIdx + 1) % pool.Length;
            src.pitch = pitch;
            src.PlayOneShot(c, vol);
            PlayedCount++;
            if (LogPlays) Debug.Log("[MossBot][sfx] " + c.name + " vol " + vol.ToString("F2") + " pitch " + pitch.ToString("F2"));
        }
        public static bool LogPlays;

        void PlayUi(AudioClip c, float vol)
        {
            if (ui == null || c == null) return;
            ui.PlayOneShot(c, vol);
            PlayedCount++;
            if (LogPlays) Debug.Log("[MossBot][sfx] " + c.name + " vol " + vol.ToString("F2") + " (ui)");
        }

        public void Tok() => Play(tok, 0.55f, Random.Range(0.9f, 1.25f));
        public void Pop() => Play(pop, 0.5f, Random.Range(0.85f, 1.2f));
        public void Build() => Play(build, 0.6f);
        public void Place() { Play(place, 0.35f); Play(placePop, 0.6f); }
        public void Deny() => Play(deny, 0.6f);
        public void Beep() => Play(beep, 0.5f);
        public void Chime() => Play(chime, 0.8f);
        public void Boot() => Play(boot, 0.6f);
        public void PowerDown() => Play(powerDown, 0.6f);
        public void Step() { stepIdx = (stepIdx + 1) % steps.Length; Play(steps[stepIdx], 0.11f, (stepIdx % 2 == 0 ? 1.0f : 0.92f) * Random.Range(0.95f, 1.05f)); }
        public void Toast() => Play(toast, 0.35f);
        // Zone 3 flow
        public void Valve() => Play(valve, 0.4f, Random.Range(0.95f, 1.05f));
        public void Flow() => Play(flow, 0.4f);
        public void Bloom() => Play(bloom, 0.22f, new[] { 1f, 1.125f, 1.25f, 1.5f, 1.68f }[Random.Range(0, 5)]);
        public void RestoreWave() => Play(restoreWave, 0.55f);

        // juice
        public void Pickup(Res r)
        {
            float now = Time.unscaledTime;
            float pitch = now - lastPickT < 0.6f ? Random.Range(1.0f, 1.12f) : Random.Range(0.94f, 1.04f);
            lastPickT = now;
            AudioClip c = r == Res.Scrap ? pickScrap : r == Res.Glass ? pickGlass : r == Res.Copper ? pickCopper : r == Res.Seed ? pickSeed
                : r == Res.Water ? pickWater : r == Res.Amber ? pickAmber : pickPart;
            Play(c, 0.42f, pitch);
        }
        public void CraftStart() => Play(craftStart, 0.45f);
        public void CraftDone() => Play(craftDone, 0.55f);
        public void Ghost(bool valid) => Play(valid ? ghostOk : ghostBad, valid ? 0.16f : 0.22f);
        public void PotWake() => Play(potWake, 0.45f);
        public void PotBloom() => Play(potBloom, 0.6f);
        public void BatteryTick(bool critical) => Play(batTick, critical ? 0.3f : 0.2f, critical ? 1.12f : 1f);
        public void UiClick() => PlayUi(uiClick, 0.3f);
        public void UiOpen() => PlayUi(uiOpen, 0.3f);
        public void UiClose() => PlayUi(uiClose, 0.26f);
        /// <summary>Zone 3 water bed (0 = off); fades slowly.</summary>
        public void SetWaterAmbience(float level) => waterTarget = Mathf.Clamp01(level);
        public float WaterLevel => water != null ? water.volume : 0f;
        public string ClipReport()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in new[] { pickScrap, pickGlass, pickCopper, pickSeed, pickWater, pickAmber, pickPart, magOn, magOff, sprayOn_, sprayOff, repOn, repOff,
                craftStart, craftDone, ghostOk, ghostBad, placePop, restoreWave, potWake, potBloom, batTick, uiClick, uiOpen, uiClose, valve, flow, bloom, plip,
                steps[0], steps[1], steps[2], suck.clip, spray.clip, repair.clip, water.clip })
                sb.Append(c.name).Append(' ').Append(c.length.ToString("F2")).Append("s ").Append(c.loadState).Append("; ");
            return sb.ToString();
        }
    }
}
