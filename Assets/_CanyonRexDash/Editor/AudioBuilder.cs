using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Synthesises every sound effect from code (22.05 kHz mono) and imports the music loops and
    /// Sheru's voice, which Tools/Audio/make_music.py and make_voice.ps1 generate.
    /// </summary>
    public static class AudioBuilder
    {
        const string Dir = "Assets/_CanyonRexDash/Audio";
        const int Rate = 22050;

        public struct Result
        {
            public AudioClip jump, land, coin, gem, hit, milestone, record, click, whoosh, gameOver;
            public AudioClip[] music; // by StageId
            public AudioClip homeMusic;
            public MusicLayers[] layers;
            public VoiceLine[] voices;
        }

        public static Result Build()
        {
            EnvironmentBuilder.Ensure(Dir);
            var r = new Result
            {
                jump = Save("Sfx_Jump", Jump()),
                land = Save("Sfx_Land", Land()),
                coin = Save("Sfx_Coin", Coin()),
                gem = Save("Sfx_Gem", Gem()),
                hit = Save("Sfx_Hit", Hit()),
                milestone = Save("Sfx_Milestone", Fanfare(new[] { 67, 72, 76, 79 }, 0.09f, 0.5f)),
                record = Save("Sfx_Record", Fanfare(new[] { 72, 76, 79, 84, 79, 84 }, 0.08f, 0.9f)),
                click = Save("Sfx_Click", Click()),
                whoosh = Save("Sfx_Whoosh", Whoosh()),
                gameOver = Save("Sfx_GameOver", GameOver()),
                music = new[]
                {
                    Import("Music_FernValley", true), Import("Music_RedCanyon", true), Import("Music_EmberPeaks", true),
                },
                homeMusic = Import("Music_Home", true),
                voices = Voices(),
            };
            r.layers = Array.ConvertAll(new[] { "Music_Home", "Music_FernValley", "Music_RedCanyon", "Music_EmberPeaks" }, n => new MusicLayers
            {
                groove = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/{n}.wav"), beat = Import(n + "_Beat", true), full = Import(n + "_Full", true),
            });
            return r;
        }

        // ------------------------------------------------------------------ oscillators

        static float Midi(float note) => 440f * Mathf.Pow(2f, (note - 69f) / 12f);
        static float Sq(float ph) => (ph - Mathf.Floor(ph)) < 0.5f ? 1f : -1f;
        static float Tri(float ph) { float x = ph - Mathf.Floor(ph); return 4f * Mathf.Abs(x - 0.5f) - 1f; }
        static float Saw(float ph) => 2f * (ph - Mathf.Floor(ph)) - 1f;
        static float Sin(float ph) => Mathf.Sin(ph * Mathf.PI * 2f);

        static float[] Buf(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        /// <summary>Adds a tone with a pitch sweep and an attack/decay envelope.</summary>
        static void Tone(float[] b, float start, float dur, float f0, float f1, Func<float, float> wave, float vol, float attack = 0.005f, float decayPow = 1.5f)
        {
            int s0 = (int)(start * Rate), n = (int)(dur * Rate);
            float ph = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)n;
                float f = Mathf.Lerp(f0, f1, t);
                ph += f / Rate;
                float env = Mathf.Min(1f, i / (attack * Rate + 1f)) * Mathf.Pow(1f - t, decayPow);
                b[s0 + i] += wave(ph) * vol * env;
            }
        }

        static void Noise(float[] b, float start, float dur, float vol, float lowpass, int seed, float decayPow = 2f)
        {
            var rng = new System.Random(seed);
            int s0 = (int)(start * Rate), n = (int)(dur * Rate);
            float y = 0f;
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = i / (float)n;
                float x = (float)rng.NextDouble() * 2f - 1f;
                y += (x - y) * lowpass;
                b[s0 + i] += y * vol * Mathf.Pow(1f - t, decayPow);
            }
        }

        // ------------------------------------------------------------------ sfx

        static float[] Jump()
        {
            var b = Buf(0.2f);
            Tone(b, 0f, 0.18f, 360f, 820f, ph => 0.7f * Sq(ph) * 0.4f + 0.6f * Tri(ph), 0.5f, 0.004f, 1.2f);
            return b;
        }

        static float[] Land()
        {
            var b = Buf(0.14f);
            Noise(b, 0f, 0.1f, 0.6f, 0.18f, 3);
            Tone(b, 0f, 0.12f, 140f, 60f, Sin, 0.6f, 0.002f, 2f);
            return b;
        }

        static float[] Coin()
        {
            var b = Buf(0.32f);
            Tone(b, 0f, 0.07f, Midi(83), Midi(83), ph => 0.6f * Sq(ph) + 0.4f * Tri(ph), 0.32f, 0.002f, 0.6f);
            Tone(b, 0.06f, 0.24f, Midi(88), Midi(88), ph => 0.5f * Sq(ph) + 0.5f * Tri(ph), 0.32f, 0.002f, 1.6f);
            return b;
        }

        static float[] Gem()
        {
            var b = Buf(0.5f);
            int[] notes = { 84, 88, 91, 96 };
            for (int i = 0; i < notes.Length; i++)
                Tone(b, i * 0.055f, 0.3f, Midi(notes[i]), Midi(notes[i]), ph => Tri(ph) * 0.7f + Sin(ph * 2f) * 0.3f, 0.3f, 0.002f, 1.8f);
            return b;
        }

        static float[] Hit()
        {
            var b = Buf(0.45f);
            Noise(b, 0f, 0.3f, 0.7f, 0.35f, 7, 1.6f);
            Tone(b, 0f, 0.42f, 240f, 55f, ph => 0.6f * Sin(ph) + 0.4f * Sq(ph), 0.55f, 0.002f, 1.4f);
            return b;
        }

        /// <summary>Sounds of the star and gun power-ups.</summary>
        internal static void BuildPowerUps(AudioManager am)
        {
            var b = Buf(0.75f);
            int[] up = { 72, 76, 79, 84, 88 };
            for (int i = 0; i < up.Length; i++) Tone(b, i * 0.06f, 0.4f, Midi(up[i]), Midi(up[i]), ph => Tri(ph) * 0.7f + Sin(ph * 2f) * 0.3f, 0.3f, 0.003f, 1.6f);
            Tone(b, 0f, 0.35f, 300f, 1200f, Sin, 0.14f, 0.02f, 1f);
            am.powerUp = Save("Sfx_PowerUp", b);
            b = Buf(0.45f);
            int[] down = { 79, 74, 69 };
            for (int i = 0; i < down.Length; i++) Tone(b, i * 0.08f, 0.26f, Midi(down[i]), Midi(down[i] - 1), Tri, 0.32f, 0.004f, 1.6f);
            am.powerDown = Save("Sfx_PowerDown", b);
            b = Buf(0.2f); // light and dry: it is heard often
            Noise(b, 0f, 0.09f, 0.8f, 0.5f, 21, 3f);
            Tone(b, 0f, 0.14f, 620f, 110f, Sin, 0.6f, 0.001f, 2.4f);
            am.shot = Save("Sfx_Shot", b);
            b = Buf(0.42f);
            Noise(b, 0f, 0.34f, 0.8f, 0.42f, 33, 2.2f);
            Tone(b, 0f, 0.2f, 190f, 60f, Sin, 0.6f, 0.002f, 1.8f);
            for (int i = 0; i < 5; i++) Tone(b, 0.03f + i * 0.045f, 0.09f, 900f + i * 260f % 700f, 700f, Tri, 0.12f, 0.001f, 2.5f);
            am.shatter = Save("Sfx_Shatter", b);
            b = Buf(0.8f); // a heavy crash: crack, deep thump (with a middle that phone speakers can play), wood and metal
            Noise(b, 0f, 0.05f, 1f, 0.9f, 51, 1.2f);
            Tone(b, 0f, 0.5f, 170f, 42f, ph => 0.7f * Sin(ph) + 0.3f * Sq(ph), 0.95f, 0.001f, 1.6f);
            Tone(b, 0f, 0.22f, 420f, 130f, ph => 0.6f * Tri(ph) + 0.4f * Sq(ph), 0.5f, 0.001f, 2f);
            Noise(b, 0.02f, 0.5f, 0.75f, 0.3f, 52, 2.4f);
            Tone(b, 0.01f, 0.35f, 1370f, 1290f, Tri, 0.13f, 0.001f, 2.6f);
            Noise(b, 0.12f, 0.1f, 0.4f, 0.6f, 53, 2f); Noise(b, 0.24f, 0.12f, 0.3f, 0.5f, 54, 2f);
            for (int i = 0; i < b.Length; i++) { b[i] *= 1.25f; b[i] /= Mathf.Pow(1f + b[i] * b[i] * b[i] * b[i], 0.25f); }
            am.smash = Save("Sfx_Smash", b);
            UseBlasts(am);
        }

        /// <summary>The explosion sounds are finished recordings in the Audio folder; they are only imported here.</summary>
        internal static void UseBlasts(AudioManager am)
        {
            am.blasts = new[] { Import("Sfx_Blast_0", false), Import("Sfx_Blast_1", false), Import("Sfx_Blast_2", false) };
            am.breaks = new[] { Import("Sfx_Break_0", false), Import("Sfx_Break_1", false), Import("Sfx_Break_2", false) };
            am.gunshots = new[] { Import("Sfx_Gunshot_0", false), Import("Sfx_Gunshot_1", false), Import("Sfx_Gunshot_2", false) };
        }

        [UnityEditor.MenuItem("Tools/Sheru Bhai/Use Blast Sounds")]
        public static void InstallBlasts()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ContentBuilder.ScenePath);
            var am = UnityEngine.Object.FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
            UseBlasts(am);
            EditorUtility.SetDirty(am);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        static float[] Fanfare(int[] notes, float step, float tail)
        {
            var b = Buf(notes.Length * step + tail);
            for (int i = 0; i < notes.Length; i++)
            {
                bool last = i == notes.Length - 1;
                float dur = last ? tail : step * 1.6f;
                Tone(b, i * step, dur, Midi(notes[i]), Midi(notes[i]), ph => 0.55f * Sq(ph) * 0.5f + 0.6f * Tri(ph), 0.3f, 0.003f, last ? 1.2f : 2f);
                if (last) Tone(b, i * step, dur, Midi(notes[i] - 12), Midi(notes[i] - 12), Tri, 0.2f, 0.003f, 1.2f);
            }
            return b;
        }

        static float[] Click()
        {
            var b = Buf(0.05f);
            Tone(b, 0f, 0.045f, 1400f, 900f, Tri, 0.45f, 0.001f, 2.5f);
            return b;
        }

        static float[] Whoosh()
        {
            var b = Buf(0.35f);
            var rng = new System.Random(11);
            float y = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)b.Length;
                float cutoff = Mathf.Lerp(0.03f, 0.25f, Mathf.Sin(t * Mathf.PI));
                y += ((float)rng.NextDouble() * 2f - 1f - y) * cutoff;
                b[i] = y * 0.7f * Mathf.Sin(t * Mathf.PI);
            }
            return b;
        }

        static float[] GameOver()
        {
            var b = Buf(0.9f);
            int[] notes = { 67, 64, 60 };
            for (int i = 0; i < notes.Length; i++)
                Tone(b, i * 0.18f, i == 2 ? 0.55f : 0.2f, Midi(notes[i]), Midi(notes[i] - (i == 2 ? 1 : 0)),
                    ph => 0.5f * Sq(ph) * 0.4f + 0.7f * Tri(ph), 0.32f, 0.004f, 1.3f);
            return b;
        }

        /// <summary>Audio/Voice/lines.txt: one "Cue|text" per line, spoken in Voice_01.wav, Voice_02.wav…</summary>
        static VoiceLine[] Voices()
        {
            var list = new System.Collections.Generic.List<VoiceLine>();
            foreach (var line in File.ReadAllLines(Dir + "/Voice/lines.txt"))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var part = line.Split('|');
                list.Add(new VoiceLine { cue = (VoiceCue)Enum.Parse(typeof(VoiceCue), part[0]), text = part[1].Trim(), clip = Import($"Voice/Voice_{list.Count + 1:00}", false) });
            }
            return list.ToArray();
        }

        // ------------------------------------------------------------------ files

        static AudioClip Save(string name, float[] samples)
        {
            // Soft clip and normalise to -1 dBFS.
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++) { samples[i] = (float)Math.Tanh(samples[i] * 1.1f); peak = Mathf.Max(peak, Mathf.Abs(samples[i])); }
            float gain = peak > 0f ? 0.89f / peak : 1f;

            string path = $"{Dir}/{name}.wav";
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int dataBytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + dataBytes);
                w.Write(new[] { 'W', 'A', 'V', 'E' }); w.Write(new[] { 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(dataBytes);
                foreach (var s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * gain * 32767f), -32768, 32767));
            }
            return Import(name, false);
        }

        static AudioClip Import(string name, bool music)
        {
            string path = $"{Dir}/{name}.wav";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (AudioImporter)AssetImporter.GetAtPath(path);
            imp.forceToMono = !music;
            imp.loadInBackground = false; // the layers of a tune must start together
            var settings = imp.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = music ? 0.35f : 0.7f;
            settings.preloadAudioData = true; // loading on first play stops the game for a moment
            imp.defaultSampleSettings = settings;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
