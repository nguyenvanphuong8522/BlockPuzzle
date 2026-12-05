using System;
using UnityEngine;

namespace Survivor
{
    // The player's account (Home, top left): name (tap to rename), account level and EXP. EXP comes from rewards
    // (RewardKind.Exp): the end of every run (HomeSettings > Cấp người chơi), patrol income or chapter rewards when set.
    // Not the in-run level (PlayerProgress). Kept in the player's save (PlayerSaveData.Profile).
    public sealed class PlayerProfileService
    {
        public const int MaxNameLength = 16;

        readonly HomeSettings settings;
        readonly SaveService save;

        public event Action Changed;

        public PlayerProfileService(HomeSettings settings, SaveService save, AnalyticsService analytics)
        {
            this.analytics = analytics;
            this.settings = settings;
            this.save = save;
            if (State.Id <= 0)
            {
                State.Id = UnityEngine.Random.Range(1000, 10000); // default name "Player 4821" until renamed
                save.Commit();
            }
            analytics?.SetUserProperty("player_level", level.ToString());
        }

        readonly AnalyticsService analytics;

        ProfileSave State => save.Data.Profile;

        string name
        {
            get => State.Name ?? "";
            set => State.Name = value;
        }

        int id => State.Id;

        int level
        {
            get => Mathf.Clamp(State.Level, 1, MaxLevel);
            set => State.Level = value;
        }

        int exp
        {
            get => Mathf.Max(0, State.Exp);
            set => State.Exp = value;
        }

        // The chosen name, or "" when never renamed.
        public string Name => name;

        // What is shown: the chosen name, else the translated default ("Người chơi 4821").
        public string DisplayName => name.Length > 0 ? name : Loc.Format("profile.default_name", id);

        public int Level => level;
        public int MaxLevel => Mathf.Max(1, settings.ProfileMaxLevel);
        public bool IsMaxLevel => level >= MaxLevel;

        // EXP inside the current level, and what this level needs.
        public int Exp => exp;
        public int ExpToNext => ExpFor(level);

        // 0..1 along the bar (full at the max level).
        public float Progress => IsMaxLevel ? 1f : Mathf.Clamp01(exp / (float)ExpToNext);

        // EXP needed to go from `lvl` to lvl + 1: first level x growth^(lvl-1).
        public int ExpFor(int lvl) =>
            Mathf.Max(1, Mathf.RoundToInt(settings.ProfileFirstLevelExp * Mathf.Pow(Mathf.Max(1f, settings.ProfileExpGrowth), lvl - 1)));

        // Trimmed, 1..MaxNameLength characters, no line breaks. Returns the cleaned name or null when not valid.
        public static string Clean(string value)
        {
            if (value == null) return null;
            value = value.Replace("\n", " ").Replace("\r", " ").Replace("\t", " ").Trim();
            while (value.Contains("  ")) value = value.Replace("  ", " ");
            return value.Length >= 1 && value.Length <= MaxNameLength ? value : null;
        }

        // False = not a valid name (empty or too long).
        public bool SetName(string value)
        {
            var clean = Clean(value);
            if (clean == null) return false;
            name = clean;
            Save();
            return true;
        }

        // Adds EXP; levels up as many times as it covers. Returns the levels gained.
        public int AddExp(int amount)
        {
            if (amount <= 0 || IsMaxLevel) return 0;
            var start = level;
            exp += amount;
            while (!IsMaxLevel && exp >= ExpToNext)
            {
                exp -= ExpToNext;
                level++;
            }
            if (IsMaxLevel) exp = 0;
            Save();
            if (level > start)
            {
                analytics?.Event("player_level_up").Add("player_level", level).Send();
                analytics?.SetUserProperty("player_level", level.ToString());
            }
            return level - start;
        }

        // End-of-run EXP: Exp Per Minute x minutes (game time) + the win bonus.
        public int RunExp(float seconds, bool survived) =>
            Mathf.FloorToInt(Mathf.Max(0f, seconds) / 60f * settings.ProfileExpPerMinute) +
            (survived ? settings.ProfileExpWinBonus : 0);

        // Debug: back to level 1, 0 EXP (the name is kept).
        public void ResetLevel()
        {
            level = 1;
            exp = 0;
            Save();
        }

        void Save()
        {
            save.Commit();
            Changed?.Invoke();
        }
    }
}
