using System;
using System.Collections.Generic;
using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>Tiny persistent store (PlayerPrefs): offline, no services, no accounts.</summary>
    public static class SaveData
    {
        /// <summary>Key namespace. Tests switch it so they never touch real player data.</summary>
        public static string KeyPrefix = "crd.";

        static int GetInt(string k, int d) => PlayerPrefs.GetInt(KeyPrefix + k, d);
        static void SetInt(string k, int v) => PlayerPrefs.SetInt(KeyPrefix + k, v);

        public static int BestScore { get => GetInt("bestScore", 0); set => SetInt("bestScore", Mathf.Max(0, value)); }

        /// <summary>Coins in the wallet (everything collected, counted in coins), spent on opening stages.</summary>
        public static int TotalCoins { get => GetInt("totalCoins", 0); set => SetInt("totalCoins", Mathf.Max(0, value)); }

        /// <summary>Diamonds in the wallet, spent on opening stages.</summary>
        public static int TotalGems { get => GetInt("totalGems", 0); set => SetInt("totalGems", Mathf.Max(0, value)); }

        /// <summary>Stage bought with coins and diamonds.</summary>
        public static bool IsStageOpen(int stage) => GetInt("stageOpen" + stage, 0) == 1;
        public static void OpenStage(int stage) => SetInt("stageOpen" + stage, 1);

        public static int SelectedStage { get => GetInt("stage", 0); set => SetInt("stage", value); }
        public static bool MusicOn { get => GetInt("music", 1) == 1; set => SetInt("music", value ? 1 : 0); }
        public static bool VoiceOn { get => GetInt("voice", 1) == 1; set => SetInt("voice", value ? 1 : 0); }
        public static bool SfxOn { get => GetInt("sfx", 1) == 1; set => SetInt("sfx", value ? 1 : 0); }
        public static bool VibrationOn { get => GetInt("vibrate", 1) == 1; set => SetInt("vibrate", value ? 1 : 0); }
        public static bool TutorialSeen { get => GetInt("tutorial", 0) == 1; set => SetInt("tutorial", value ? 1 : 0); }

        public static string PlayerName
        {
            get => PlayerPrefs.GetString(KeyPrefix + "name", "Player");
            set => PlayerPrefs.SetString(KeyPrefix + "name", RankBoard.CleanName(value));
        }

        public static void Save() => PlayerPrefs.Save();

        public static void DeleteAll()
        {
            foreach (var k in new[] { "bestScore", "totalCoins", "totalGems", "stageOpen0", "stageOpen1", "stageOpen2", "stage", "music", "sfx", "vibrate", "tutorial", "name", "ranks" })
                PlayerPrefs.DeleteKey(KeyPrefix + k);
        }

        internal static string GetString(string k) => PlayerPrefs.GetString(KeyPrefix + k, "");
        internal static void SetString(string k, string v) => PlayerPrefs.SetString(KeyPrefix + k, v);
    }

    /// <summary>Local (on-device) top-10 leaderboard.</summary>
    public static class RankBoard
    {
        public const int Size = 10;

        [Serializable]
        public struct Entry
        {
            public string name;
            public int score;
            public int stage;
        }

        [Serializable]
        sealed class Table { public List<Entry> entries = new List<Entry>(); }

        public static string CleanName(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length > 14) name = name.Substring(0, 14);
            return name.Length == 0 ? "Player" : name;
        }

        public static List<Entry> Load()
        {
            var json = SaveData.GetString("ranks");
            if (string.IsNullOrEmpty(json)) return new List<Entry>();
            try { return JsonUtility.FromJson<Table>(json)?.entries ?? new List<Entry>(); }
            catch (ArgumentException) { return new List<Entry>(); }
        }

        /// <summary>Adds a score; returns its 1-based rank, or 0 if it did not make the board.</summary>
        public static int Submit(string name, int score, StageId stage)
        {
            if (score <= 0) return 0;
            var list = Load();
            var e = new Entry { name = CleanName(name), score = score, stage = (int)stage };
            int index = list.Count;
            for (int i = 0; i < list.Count; i++) if (score > list[i].score) { index = i; break; }
            if (index >= Size) return 0;
            list.Insert(index, e);
            if (list.Count > Size) list.RemoveRange(Size, list.Count - Size);
            SaveData.SetString("ranks", JsonUtility.ToJson(new Table { entries = list }));
            return index + 1;
        }

        /// <summary>Rank a score would have on the board (1-based), or 0 if off the board.</summary>
        public static int RankOf(int score)
        {
            if (score <= 0) return 0;
            var list = Load();
            for (int i = 0; i < list.Count; i++) if (score >= list[i].score) return i + 1;
            return list.Count < Size ? list.Count + 1 : 0;
        }
    }
}
