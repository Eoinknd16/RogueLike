using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Roguelike.EditorTools
{
    /// <summary>
    /// Makes the sounds nobody's recorded: bells, springs, water, sand and a raspberry, worked out from sums. The same
    /// every time. Menu: Roguelike > Make Sounds. Each has a few takes, so it doesn't repeat itself.
    /// </summary>
    static class SoundMaker
    {
        const string Out = "Assets/Game/Art/LivingArsenal/Audio/Made/";
        const int Rate = 44100;
        const double Tau = Math.PI * 2.0;

        [MenuItem("Roguelike/Make Sounds")]
        static void MakeAll()
        {
            Directory.CreateDirectory(Out);
            Takes("Bell", 3, (r, i) => Bell(r, 196.0 * (1.0 + 0.012 * i), 3.6));
            Takes("SmallBell", 3, (r, i) => Bell(r, 523.0 * (1.0 + 0.015 * i), 2.0));
            Takes("Clang", 4, (r, i) => Clang(r, 240.0 + 26.0 * i, 0.9));
            Takes("Boing", 4, (r, i) => Boing(r, 105.0 + 11.0 * i, 0.95));
            Takes("Splash", 4, (r, i) => Splash(r, 0.9 + 0.08 * i));
            Takes("Gush", 2, (r, i) => Gush(r, 2.2));
            Takes("Rumble", 4, (r, i) => Rumble(r, 1.1 + 0.1 * i));
            Takes("Erupt", 4, (r, i) => Erupt(r, 1.25));
            Takes("Drill", 3, (r, i) => Drill(r, 0.8, 82.0 + 8.0 * i));
            Takes("Raspberry", 3, (r, i) => Raspberry(r, 1.5 + 0.2 * i, 92.0 + 9.0 * i));
            Takes("Inflate", 3, (r, i) => Inflate(r, 1.35));
            Takes("Poof", 4, (r, i) => Poof(r, 0.55));
            Takes("Yoink", 3, (r, i) => Yoink(r, 0.3, 260.0 + 30.0 * i));
            Takes("Hork", 3, (r, i) => Hork(r, 0.75));
            Takes("Chuckle", 3, (r, i) => Chuckle(r, 5 + i % 2, 205.0 - 14.0 * i));
            Takes("Wood", 4, (r, i) => Wood(r, 0.3, 190.0 + 30.0 * i));
            Takes("Spit", 4, (r, i) => Spit(r, 0.32));
            Takes("Splat", 4, (r, i) => Splat(r, 0.45));
            Friendly();
            Weather();
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Out.TrimEnd('/') }))
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is not AudioImporter importer || importer.forceToMono) continue;
                importer.forceToMono = true;
                importer.SaveAndReimport();
            }
            Debug.Log("Sounds made in " + Out);
        }

        // On its own too, so the rest don't have to be made again.
        [MenuItem("Roguelike/Make Weather Sounds")]
        static void MakeWeather()
        {
            Weather();
            AssetDatabase.Refresh();
        }

        [MenuItem("Roguelike/Make Friendly Sounds")]
        static void MakeFriendly()
        {
            Directory.CreateDirectory(Out);
            Friendly();
            AssetDatabase.Refresh();
        }

        static void Friendly()
        {
            Takes("Purr", 3, (r, i) => Purr(r, 1.7, 24.0 + 2.0 * i));
            Takes("Coo", 4, (r, i) => Coo(r, 0.34 + 0.05 * (i % 2), 250.0 + 28.0 * i, i % 2 == 0));
            Takes("Mumble", 6, (r, i) => Mumble(r, 0.1 + 0.02 * (i % 3), 168.0 + 7.0 * (i * 5 % 6), i));
        }

        // One syllable of nothing, said through a scarf. Each take has a vowel of its own.
        static double[] Mumble(System.Random r, double seconds, double low, int vowel)
        {
            (double first, double second)[] said = { (520, 1050), (420, 1500), (610, 1250), (360, 850), (480, 1700), (560, 950) };
            var (first, second) = said[vowel % said.Length];
            var x = New(seconds + 0.03);
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double u = Math.Min(1, i / (seconds * Rate)), f = low * (1.05 - 0.14 * u + 0.03 * Math.Sin(Tau * 1.5 * u));
                phase += Tau * f / Rate;
                double s = 0;
                for (int k = 1; k <= 14; k++)
                {
                    double h = k * f;
                    s += Math.Sin(phase * k) / Math.Pow(k, 0.7) * (0.12 + Math.Exp(-Math.Pow((h - first) / 170, 2)) + 0.32 * Math.Exp(-Math.Pow((h - second) / 230, 2)));
                }
                // Lips closed at either end, and a bit of breath.
                x[i] = (s + 0.08 * (r.NextDouble() - 0.5)) * Math.Pow(Math.Sin(Math.PI * Math.Min(1, u * 1.02)), 0.7);
            }
            return Finish(x, 0.008, 0.03);
        }

        // A big throat, contented: a soft low thump two dozen times a second, breathing in and out.
        static double[] Purr(System.Random r, double seconds, double rate)
        {
            var x = New(seconds);
            var air = Band(Noise(r, seconds), 60, 700);
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate, breath = 0.55 + 0.45 * Math.Sin(Tau * t / seconds * 2 - 1.2);
                phase += rate * (0.94 + 0.12 * breath) / Rate;
                double beat = phase - Math.Floor(phase), thump = Math.Exp(-beat * 6.5) * (1 - Math.Exp(-beat * 70));
                x[i] = thump * breath * (1.5 * Math.Sin(Tau * 92 * beat / rate) + 1.1 * Math.Sin(Tau * 188 * beat / rate) + 1.6 * air[i]);
            }
            return Finish(x, 0.08, 0.25);
        }

        // "Mrrp?" Small, round, and either asking or pleased.
        static double[] Coo(System.Random r, double seconds, double low, bool asks)
        {
            var x = New(seconds);
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate, u = i / (double)x.Length;
                double f = low * (asks ? 1 + 0.75 * u * u : 1 + 0.34 * Math.Sin(Math.PI * u)) * (1 + 0.035 * Math.Sin(Tau * 27 * t) * (1 - u));   // a roll of the tongue to start
                phase += Tau * f / Rate;
                double form = 480 + 420 * Math.Sin(Math.PI * Math.Min(1, u * 1.2)), s = 0;
                for (int k = 1; k <= 9; k++) s += Math.Sin(phase * k) / k * (0.35 + Math.Exp(-Math.Pow((k * f - form) / 330, 2)));
                x[i] = (s + 0.05 * (r.NextDouble() - 0.5)) * Math.Pow(Math.Sin(Math.PI * Math.Min(1, u * 1.01)), 0.8);
            }
            return Finish(x, 0.012, 0.06);
        }

        static void Weather()
        {
            Directory.CreateDirectory(Out);
            Takes("Rain", 1, (r, i) => Rain(r, 9.0));
            Takes("Wind", 1, (r, i) => Wind(r, 12.0));
            Takes("Thunder", 3, (r, i) => Thunder(r, 4.2 + 0.4 * i));
        }

        static void Takes(string name, int takes, Func<System.Random, int, double[]> make)
        {
            for (int i = 0; i < takes; i++) Write($"{Out}LA_Made_{name}_{i + 1:00}.wav", make(new System.Random(name.GetHashCode2() * 31 + i), i));
        }

        // string.GetHashCode isn't promised to be the same next time.
        static int GetHashCode2(this string s) { int h = 17; foreach (char c in s) h = h * 31 + c; return h & 0x7FFFFFF; }

        // ---------- the sounds ----------

        // A cast bell: its partials aren't in tune with each other, and the low ones last.
        static double[] Bell(System.Random r, double prime, double seconds)
        {
            double[] ratio = { 0.5, 1.0, 1.183, 1.506, 2.0, 2.514, 2.662, 3.011, 4.166, 5.433, 6.796 };
            double[] loud = { 0.55, 0.8, 0.7, 0.35, 1.0, 0.45, 0.4, 0.38, 0.32, 0.2, 0.12 };
            double[] lasts = { 1.0, 0.75, 0.62, 0.45, 0.42, 0.28, 0.24, 0.2, 0.13, 0.08, 0.05 };
            var x = New(seconds);
            for (int k = 0; k < ratio.Length; k++)
            {
                // Each partial's really two, a hair apart, so it beats.
                double f = prime * ratio[k], apart = 0.35 + 0.5 * r.NextDouble(), p1 = r.NextDouble() * Tau, p2 = r.NextDouble() * Tau, fade = seconds * lasts[k] * 0.32;
                for (int i = 0; i < x.Length; i++)
                {
                    double t = i / (double)Rate, a = loud[k] * Math.Exp(-t / fade);
                    x[i] += a * (Math.Sin(Tau * f * t + p1) + 0.6 * Math.Sin(Tau * (f + apart) * t + p2));
                }
            }
            Add(x, Band(Noise(r, 0.05), 1800, 7000), 1.6, t => Math.Exp(-t * 130));   // the clapper
            return Finish(x, 0.0005, 0.25);
        }

        const double Seam = 1.2;   // what's kept over the end of a loop, to fade into its start

        // Rain on sand: a soft hiss, a lower patter under it, and a drop now and then that's landed on something.
        static double[] Rain(System.Random r, double seconds)
        {
            double whole = seconds + Seam;
            var x = New(whole);
            Add(x, Band(Noise(r, whole), 1500, 9000), 0.5, t => 1);
            Add(x, Band(Noise(r, whole), 250, 1100), 0.75, t => 0.85 + 0.15 * Math.Sin(Tau * t / seconds * 3));
            for (int n = 0; n < seconds * 85; n++)
            {
                double at = whole * r.NextDouble(), f = 1400 + 3600 * r.NextDouble(), fade = 160 + 260 * r.NextDouble(), a = 0.05 + 0.3 * Math.Pow(r.NextDouble(), 4);
                Grain(x, at, 0.03, t => a * Math.Sin(Tau * f * t) * Math.Exp(-t * fade));
            }
            return Looped(x, seconds, 0.6);
        }

        // Wind through rocks: noise with a voice that wanders, swelling and dropping but never quite stopping.
        static double[] Wind(System.Random r, double seconds)
        {
            double whole = seconds + Seam;
            double Gust(double t) => 0.5 + 0.28 * Math.Sin(Tau * t / seconds * 2 + 0.7) + 0.22 * Math.Sin(Tau * t / seconds * 5 + 2.1);
            var x = New(whole);
            Add(x, Band(Noise(r, whole), 70, 380), 2.6, t => 0.45 + 0.55 * Gust(t));
            Add(x, Band(Noise(r, whole), 420, 900), 1.1, t => Math.Pow(Gust(t), 2));
            Add(x, Band(Noise(r, whole), 1100, 1900), 0.55, t => Math.Pow(Gust(t), 4));
            Add(x, Band(Noise(r, whole), 2500, 8000), 0.16, t => Math.Pow(Gust(t + 0.4), 3));   // sand
            return Looped(x, seconds, 0.75);
        }

        // It breaks, breaks again, and rolls away round the canyon.
        static double[] Thunder(System.Random r, double seconds)
        {
            var x = New(seconds);
            for (int n = 0; n < 5; n++)
            {
                double at = n == 0 ? 0.0 : 0.08 + 0.5 * r.NextDouble(), a = n == 0 ? 1.5 : 0.35 + 0.7 * r.NextDouble();
                Add(x, Band(Noise(r, seconds), 180, 3600), a, t => t < at ? 0 : Math.Exp(-(t - at) * 13) * (1 - Math.Exp(-(t - at) * 900)));
            }
            double lump = 2.1 + r.NextDouble(), lump2 = 3.4 + r.NextDouble();
            Add(x, Band(Noise(r, seconds), 28, 120), 5.5, t => Smooth(t / 0.12) * Math.Exp(-t * 0.95) * (0.6 + 0.4 * Math.Sin(Tau * lump * t) * Math.Sin(Tau * lump2 * t)));
            Add(x, Band(Noise(r, seconds), 120, 420), 1.6, t => Smooth(t / 0.1) * Math.Exp(-t * 1.7) * (0.55 + 0.45 * Math.Sin(Tau * lump2 * t + 1)));
            return Finish(x, 0.001, 0.9);
        }

        // The end runs into the start: what's left over is faded across it.
        static double[] Looped(double[] x, double seconds, double loud)
        {
            int n = (int)(seconds * Rate), over = x.Length - n;
            var y = new double[n];
            double mean = 0, most = 1e-9;
            for (int i = 0; i < n; i++)
            {
                double k = over > 0 && i < over ? (double)i / over : 1;
                y[i] = k >= 1 ? x[i] : x[i] * Math.Sqrt(k) + x[n + i] * Math.Sqrt(1 - k);
                mean += y[i] / n;
            }
            for (int i = 0; i < n; i++) { y[i] -= mean; most = Math.Max(most, Math.Abs(y[i])); }
            for (int i = 0; i < n; i++) y[i] = Math.Tanh(y[i] / most * 1.2) / Math.Tanh(1.2) * loud;
            return y;
        }

        // Plate metal, struck: lots of partials nowhere near each other, gone quickly.
        static double[] Clang(System.Random r, double low, double seconds)
        {
            var x = New(seconds);
            double[] ratio = { 1.0, 1.59, 2.14, 2.65, 3.16, 3.9, 4.6, 5.93, 7.2, 8.8 };
            for (int k = 0; k < ratio.Length; k++)
            {
                double f = low * ratio[k] * (1 + 0.03 * (r.NextDouble() - 0.5)), p = r.NextDouble() * Tau, fade = 0.26 / (1 + 0.32 * k), a = 1.0 / (1 + 0.22 * k);
                for (int i = 0; i < x.Length; i++) { double t = i / (double)Rate; x[i] += a * Math.Exp(-t / fade) * Math.Sin(Tau * f * t + p); }
            }
            Add(x, Band(Noise(r, 0.06), 900, 6000), 2.2, t => Math.Exp(-t * 90));
            Thump(x, 150, 60, 0.12, 1.4);
            return Finish(x, 0.0005, 0.08);
        }

        // A spring let go: a buzz that wobbles quicker than it falls.
        static double[] Boing(System.Random r, double low, double seconds)
        {
            var x = New(seconds);
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate, wobble = Math.Sin(Tau * (17.0 * t - 5.0 * t * t)) * Math.Exp(-t * 3.2);
                double f = low * (1.0 + 1.1 * Math.Exp(-t * 14) + 0.42 * wobble);
                phase += Tau * f / Rate;
                // Its overtones open and close with the wobble, which is what makes it say "boing".
                double bright = 0.45 + 0.45 * wobble, s = 0;
                for (int k = 1; k <= 14; k++) s += Math.Sin(phase * k) / k * Math.Exp(-Math.Pow((k * f - (420 + 900 * bright)) / 520, 2) * 0.9 - 0.02 * k) * (k == 1 ? 1.5 : 1.9);
                x[i] = (s + 0.55 * Math.Sin(phase)) * Math.Exp(-t * 3.6);
            }
            Add(x, Band(Noise(r, 0.03), 500, 3000), 0.8, t => Math.Exp(-t * 160));
            return Finish(x, 0.002, 0.12);
        }

        // Something into water: a slap, a rush, and bubbles coming up after.
        static double[] Splash(System.Random r, double seconds)
        {
            var x = New(seconds);
            Add(x, Band(Noise(r, seconds), 400, 5200), 1.5, t => Math.Exp(-t * 7) * (1 - Math.Exp(-t * 300)));
            Add(x, Band(Noise(r, seconds), 150, 900), 1.6, t => Math.Exp(-t * 11));
            Bubbles(r, x, 15, 0.05, seconds * 0.75, 0.5);
            return Finish(x, 0.001, 0.15);
        }

        // A pump starting: a cough of air, then water that finds its stride.
        static double[] Gush(System.Random r, double seconds)
        {
            var x = New(seconds);
            Add(x, Band(Noise(r, seconds), 300, 3800), 0.9, t => Smooth(t / 0.7) * (0.72 + 0.28 * Math.Sin(Tau * (5 + 3 * t) * t)) * Smooth((seconds - t) / 0.6));
            Add(x, Band(Noise(r, seconds), 90, 500), 1.1, t => Smooth(t / 0.5) * Smooth((seconds - t) / 0.6));
            Bubbles(r, x, 46, 0.1, seconds * 0.9, 0.42);
            Thump(x, 120, 48, 0.2, 1.3);
            return Finish(x, 0.004, 0.3);
        }

        // Something big going along under sand.
        static double[] Rumble(System.Random r, double seconds)
        {
            var x = New(seconds);
            double churn = 9 + 4 * r.NextDouble();
            Add(x, Band(Noise(r, seconds), 35, 170), 3.2, t => Hump(t / seconds) * (0.6 + 0.4 * Math.Sin(Tau * churn * t)));
            Add(x, Band(Noise(r, seconds), 700, 2600), 0.28, t => Hump(t / seconds) * Math.Pow(0.5 + 0.5 * Math.Sin(Tau * churn * t + 1), 3));
            return Finish(x, 0.05, 0.2);
        }

        // Up through the ground: a thump, a crack, and sand pattering down.
        static double[] Erupt(System.Random r, double seconds)
        {
            var x = New(seconds);
            Thump(x, 105, 34, 0.42, 2.6);
            Add(x, Band(Noise(r, seconds), 120, 1500), 1.5, t => Math.Exp(-t * 9));
            for (int i = 0; i < 90; i++)
            {
                double at = 0.12 + Math.Pow(r.NextDouble(), 1.4) * (seconds - 0.25), f = 1500 + 3800 * r.NextDouble(), a = 0.14 * (1 - at / seconds) * r.NextDouble();
                Grain(x, at, 0.012, t => a * Math.Sin(Tau * f * t) * Math.Exp(-t * 420));
            }
            Add(x, Band(Noise(r, seconds), 2200, 7000), 0.3, t => Smooth(t / 0.15) * Math.Exp(-t * 4.5));
            return Finish(x, 0.0008, 0.2);
        }

        static double[] Drill(System.Random r, double seconds, double low)
        {
            var x = New(seconds);
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate, f = low * (1 + 1.3 * Smooth(t / 0.35)) * (1 + 0.02 * Math.Sin(Tau * 31 * t));
                phase += Tau * f / Rate;
                double s = 0;
                for (int k = 1; k <= 18; k++) s += Math.Sin(phase * k) / Math.Pow(k, 0.85);
                x[i] = s * 0.5 * (0.65 + 0.35 * Math.Sin(phase * 0.25)) * Hump(t / seconds);
            }
            Add(x, Band(Noise(r, seconds), 1200, 5000), 0.35, t => Hump(t / seconds));
            return Finish(Low(x, 4200), 0.02, 0.15);
        }

        // Air getting out of something it was tight in.
        static double[] Raspberry(System.Random r, double seconds, double low)
        {
            var x = New(seconds);
            double phase = 0, drift = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate, u = t / seconds;
                drift += (r.NextDouble() - 0.5) * 0.02 - drift * 0.002;
                double f = low * (1.25 - 0.6 * u + 0.12 * Math.Sin(Tau * 5.5 * t)) * (1 + drift);
                phase += Tau * f / Rate;
                // Flaps: mostly shut, open for a moment each time round.
                double flap = Math.Pow(0.5 + 0.5 * Math.Sin(phase), 7);
                x[i] = (flap - 0.2) * (1 - 0.35 * u) + flap * (r.NextDouble() - 0.5) * 0.9;
            }
            x = Mix(Band(x, 120, 900), 1.5, Band(x, 900, 3400), 0.8);
            for (int i = 0; i < x.Length; i++) { double u = i / (double)x.Length; x[i] *= Smooth(u / 0.03) * (1 - Math.Pow(u, 3)) * (u > 0.82 ? 0.55 + 0.45 * Math.Sign(Math.Sin(Tau * 11 * u * seconds)) : 1); }
            return Finish(x, 0.004, 0.08);
        }

        // Somebody drawing in as much as they can hold, and creaking.
        static double[] Inflate(System.Random r, double seconds)
        {
            var x = New(seconds);
            var air = Noise(r, seconds);
            double lowState = 0, bandState = 0;
            for (int i = 0; i < x.Length; i++)
            {
                // A filter that opens as it fills.
                double u = i / (double)x.Length, f = 2 * Math.Sin(Math.PI * (380 + 2300 * u * u) / Rate);
                lowState += f * bandState;
                double high = air[i] - lowState - 0.35 * bandState;
                bandState += f * high;
                x[i] = bandState * Smooth(u / 0.15) * (0.4 + 0.9 * u);
            }
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double u = i / (double)x.Length, rub = Math.Pow(Math.Max(0, Math.Sin(Tau * (3 + 9 * u) * u * seconds)), 3);
                phase += Tau * (240 + 420 * u + 60 * rub) / Rate;
                x[i] += 0.55 * rub * u * (Math.Sin(phase) + 0.5 * Math.Sin(2 * phase) + 0.3 * Math.Sin(3 * phase));
            }
            return Finish(x, 0.02, 0.03);
        }

        static double[] Poof(System.Random r, double seconds)
        {
            var x = New(seconds);
            Thump(x, 190, 58, 0.13, 2.2);
            Add(x, Band(Noise(r, seconds), 250, 2600), 1.7, t => Math.Exp(-t * 15) * (1 - Math.Exp(-t * 500)));
            for (int k = 0; k < 7; k++)
            {
                double at = 0.02 + 0.03 * k + 0.01 * r.NextDouble(), f = 1900 + 900 * r.NextDouble();
                Grain(x, at, 0.05, t => 0.22 * Math.Sin(Tau * (f - 5200 * t) * t) * Math.Exp(-t * 90));   // spines leaving
            }
            return Finish(x, 0.0008, 0.1);
        }

        // Something being whipped out of somebody's hands.
        static double[] Yoink(System.Random r, double seconds, double low)
        {
            var x = New(seconds);
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double u = i / (double)x.Length, f = low * (1 + 2.6 * u * u);
                phase += Tau * f / Rate;
                double form = 500 + 1500 * Math.Sin(Math.PI * Math.Min(1, u * 1.15)), s = 0;
                for (int k = 1; k <= 12; k++) s += Math.Sin(phase * k) / Math.Sqrt(k) * Math.Exp(-Math.Pow((k * f - form) / 600, 2));
                x[i] = (s + 0.3 * Math.Sin(phase)) * Math.Pow(Math.Sin(Math.PI * Math.Min(1, u * 1.02)), 0.6);
            }
            return Finish(x, 0.004, 0.03);
        }

        // Bringing something up that went down whole.
        static double[] Hork(System.Random r, double seconds)
        {
            var x = New(seconds);
            double phase = 0;
            var rough = Band(Noise(r, seconds), 20, 90);
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate, u = t / seconds, f = 96 + 70 * Math.Sin(Math.PI * Math.Min(1, u * 1.5)) + 40 * rough[i];
                phase += Tau * f / Rate;
                double form = 380 + 500 * u, s = 0;
                for (int k = 1; k <= 20; k++) s += Math.Sin(phase * k) / Math.Sqrt(k) * Math.Exp(-Math.Pow((k * f - form) / 420, 2));
                x[i] = s * (0.7 + 0.5 * Math.Sin(Tau * 27 * t)) * (u < 0.62 ? Smooth(u / 0.08) : 0.0);
            }
            int pop = (int)(0.62 * x.Length);
            for (int i = pop; i < x.Length; i++) { double t = (i - pop) / (double)Rate; x[i] += 1.9 * Math.Sin(Tau * (170 + 900 * t) * t) * Math.Exp(-t * 34); }
            return Finish(x, 0.006, 0.05);
        }

        // Somebody low and pleased with himself.
        static double[] Chuckle(System.Random r, int times, double low)
        {
            const double each = 0.155;
            var x = New(times * each + 0.18);
            for (int n = 0; n < times; n++)
            {
                double at = n * each, f0 = low * (1.08 - 0.055 * n) * (n % 2 == 0 ? 1 : 0.94), phase = 0, loud = 1 - 0.09 * n;
                int from = (int)(at * Rate), long_ = (int)(0.125 * Rate);
                for (int i = 0; i < long_ && from + i < x.Length; i++)
                {
                    double u = i / (double)long_, f = f0 * (1.12 - 0.25 * u);
                    phase += Tau * f / Rate;
                    double s = 0;
                    for (int k = 1; k <= 16; k++)
                    {
                        // "Heh": two humps in the voice, near 520 and 1500.
                        double h = k * f;
                        s += Math.Sin(phase * k) / Math.Sqrt(k) * (Math.Exp(-Math.Pow((h - 520) / 190, 2)) + 0.5 * Math.Exp(-Math.Pow((h - 1500) / 260, 2)));
                    }
                    double breath = (r.NextDouble() - 0.5) * (u < 0.3 ? 0.55 : 0.12);
                    x[from + i] += loud * (s + breath) * Math.Pow(Math.Sin(Math.PI * u), 0.55);
                }
            }
            return Finish(x, 0.004, 0.06);
        }

        static double[] Wood(System.Random r, double seconds, double low)
        {
            var x = New(seconds);
            double[] ratio = { 1, 2.57, 4.1, 6.6 };
            for (int k = 0; k < ratio.Length; k++)
            {
                double f = low * ratio[k], fade = 0.05 / (1 + 0.6 * k), a = 1.0 / (1 + k);
                for (int i = 0; i < x.Length; i++) { double t = i / (double)Rate; x[i] += a * Math.Exp(-t / fade) * Math.Sin(Tau * f * t); }
            }
            Add(x, Band(Noise(r, 0.05), 600, 3500), 1.1, t => Math.Exp(-t * 140));
            return Finish(x, 0.0005, 0.05);
        }

        static double[] Spit(System.Random r, double seconds)
        {
            var x = New(seconds);
            Add(x, Band(Noise(r, seconds), 700, 4200), 1.4, t => Math.Exp(-Math.Pow((t - 0.035) / 0.03, 2)));
            for (int i = 0; i < x.Length; i++) { double t = i / (double)Rate; x[i] += 1.5 * Math.Sin(Tau * (150 + 340 * Math.Exp(-t * 20)) * t) * Math.Exp(-t * 26); }
            return Finish(x, 0.002, 0.05);
        }

        static double[] Splat(System.Random r, double seconds)
        {
            var x = New(seconds);
            Thump(x, 210, 80, 0.07, 1.8);
            Add(x, Band(Noise(r, seconds), 300, 2400), 1.9, t => Math.Exp(-t * 24));
            Bubbles(r, x, 9, 0.03, seconds * 0.7, 0.6);
            return Finish(x, 0.0008, 0.08);
        }

        // ---------- what they're made of ----------

        static double[] New(double seconds) => new double[(int)(seconds * Rate)];

        static double[] Noise(System.Random r, double seconds)
        {
            var x = New(seconds);
            for (int i = 0; i < x.Length; i++) x[i] = r.NextDouble() * 2 - 1;
            return x;
        }

        static double Smooth(double u) { u = Math.Max(0, Math.Min(1, u)); return u * u * (3 - 2 * u); }
        static double Hump(double u) => Math.Pow(Math.Sin(Math.PI * Math.Max(0, Math.Min(1, u))), 0.7);

        static void Add(double[] x, double[] y, double loud, Func<double, double> shape)
        {
            for (int i = 0; i < x.Length && i < y.Length; i++) x[i] += y[i] * loud * shape(i / (double)Rate);
        }

        static double[] Mix(double[] a, double la, double[] b, double lb)
        {
            var x = new double[a.Length];
            for (int i = 0; i < x.Length; i++) x[i] = a[i] * la + b[i] * lb;
            return x;
        }

        static void Grain(double[] x, double at, double seconds, Func<double, double> shape)
        {
            int from = (int)(at * Rate), n = (int)(seconds * Rate);
            for (int i = 0; i < n && from + i < x.Length; i++) x[from + i] += shape(i / (double)Rate);
        }

        // A drum: a tone that drops as it fades.
        static void Thump(double[] x, double from, double to, double fade, double loud)
        {
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate;
                phase += Tau * (to + (from - to) * Math.Exp(-t * 18)) / Rate;
                x[i] += loud * Math.Sin(phase) * Math.Exp(-t / fade) * (1 - Math.Exp(-t * 900));
            }
        }

        // Each bubble's a little tone that goes up as it nears the top.
        static void Bubbles(System.Random r, double[] x, int many, double from, double to, double loud)
        {
            for (int n = 0; n < many; n++)
            {
                double at = from + (to - from) * r.NextDouble(), f = 380 + 1300 * Math.Pow(r.NextDouble(), 1.6), fade = 24 + 50 * r.NextDouble(), a = loud * (0.35 + 0.65 * r.NextDouble());
                Grain(x, at, 0.14, t => a * Math.Sin(Tau * f * (1 + 3.2 * t) * t) * Math.Exp(-t * fade) * (1 - Math.Exp(-t * 700)));
            }
        }

        static double[] Low(double[] x, double cut)
        {
            // Second order, Butterworth.
            double w = Math.Tan(Math.PI * cut / Rate), n = 1 / (1 + Math.Sqrt(2) * w + w * w), b0 = w * w * n, a1 = 2 * (w * w - 1) * n, a2 = (1 - Math.Sqrt(2) * w + w * w) * n;
            var y = new double[x.Length];
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double v = b0 * x[i] + 2 * b0 * x1 + b0 * x2 - a1 * y1 - a2 * y2;
                (x2, x1, y2, y1) = (x1, x[i], y1, v);
                y[i] = v;
            }
            return y;
        }

        static double[] High(double[] x, double cut)
        {
            double w = Math.Tan(Math.PI * cut / Rate), n = 1 / (1 + Math.Sqrt(2) * w + w * w), a1 = 2 * (w * w - 1) * n, a2 = (1 - Math.Sqrt(2) * w + w * w) * n;
            var y = new double[x.Length];
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double v = n * x[i] - 2 * n * x1 + n * x2 - a1 * y1 - a2 * y2;
                (x2, x1, y2, y1) = (x1, x[i], y1, v);
                y[i] = v;
            }
            return y;
        }

        static double[] Band(double[] x, double from, double to) => Low(High(x, from), to);

        // Rounded off if it's too much, faded at both ends, and as loud as it can be.
        static double[] Finish(double[] x, double fadeIn, double fadeOut)
        {
            double mean = 0, most = 1e-9;
            foreach (double v in x) mean += v;
            mean /= x.Length;
            for (int i = 0; i < x.Length; i++) { x[i] -= mean; most = Math.Max(most, Math.Abs(x[i])); }
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate, end = (x.Length - 1 - i) / (double)Rate;
                x[i] = Math.Tanh(x[i] / most * 1.35) / Math.Tanh(1.35) * 0.89 * Math.Min(1, t / fadeIn) * Smooth(end / fadeOut);
            }
            return x;
        }

        static void Write(string path, double[] x)
        {
            using var file = new BinaryWriter(File.Create(path));
            int bytes = x.Length * 2;
            file.Write(new[] { 'R', 'I', 'F', 'F' }); file.Write(36 + bytes); file.Write(new[] { 'W', 'A', 'V', 'E' });
            file.Write(new[] { 'f', 'm', 't', ' ' }); file.Write(16); file.Write((short)1); file.Write((short)1);
            file.Write(Rate); file.Write(Rate * 2); file.Write((short)2); file.Write((short)16);
            file.Write(new[] { 'd', 'a', 't', 'a' }); file.Write(bytes);
            foreach (double v in x) file.Write((short)Math.Round(Math.Max(-1, Math.Min(1, v)) * 32767));
        }
    }
}
