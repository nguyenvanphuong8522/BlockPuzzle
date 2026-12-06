using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Saves the run being played into the player save (PlayerSaveData.Run), so a run left by closing, killing or
    // backgrounding the app can be continued exactly where it was: clocks, hero, companions, items, Run stats, spawn
    // and boss schedule progress, enemies, gems and pickups on the ground. GameController writes it on pause, when the
    // app loses focus / is paused / quits and every few seconds, and clears it when the run ends (win, death, quit,
    // restart). Home asks "Continue?" (HomeController) and sets ResumeRequested; the run scene then restores it in
    // GameController.BeginRun, without paying energy again.
    //
    // Older game versions: a snapshot carries Format. A snapshot written with another Format (run systems changed in a
    // way that cannot be read back) is thrown away on Home, no question asked. Within one Format, things that no longer
    // exist (a renamed companion, item or enemy type) are skipped one by one.
    public sealed class RunSaveService
    {
        // Bump when the meaning of RunSave fields changes: older snapshots are then discarded instead of restored.
        public const int Format = 2; // 2: enemies and gems packed as binary

        // Seconds between automatic snapshots while playing.
        public const float AutoSaveInterval = 10f; // backgrounding / quitting save at once; this is for crashes

        // Home said "continue": the next run scene restores the snapshot instead of starting fresh. Static, so it
        // crosses the scene change (like ChapterService.Challenge).
        public static bool ResumeRequested { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ResumeRequested = false;

        readonly SaveService save;
        readonly ChapterService chapters;
        readonly Player player;
        readonly PlayerProgress progress;
        readonly GameStats stats;
        readonly UpgradeService upgrades;
        readonly EnemySystem enemies;
        readonly EnemySpawner spawner;
        readonly BossRoster roster;
        readonly EliteSystem elites;
        readonly TimelineSystem timeline;
        readonly BossArenaSystem arena;
        readonly GemSystem gems;
        readonly PickupSystem pickups;

        public RunSaveService(SaveService save, ChapterService chapters, Player player, PlayerProgress progress,
            GameStats stats, UpgradeService upgrades, EnemySystem enemies, EnemySpawner spawner, BossRoster roster,
            EliteSystem elites, TimelineSystem timeline, BossArenaSystem arena, GemSystem gems, PickupSystem pickups)
        {
            this.save = save;
            this.chapters = chapters;
            this.player = player;
            this.progress = progress;
            this.stats = stats;
            this.upgrades = upgrades;
            this.enemies = enemies;
            this.spawner = spawner;
            this.roster = roster;
            this.elites = elites;
            this.timeline = timeline;
            this.arena = arena;
            this.gems = gems;
            this.pickups = pickups;
        }

        // ---- Home side (static: Home.unity has none of the run systems) ----

        // The run waiting to be continued, or null. A snapshot from another Format, or whose chapter / challenge is
        // gone, is thrown away here.
        public static RunSave Pending(SaveService save, HomeSettings home, ChallengeSettings challenges)
        {
            var r = save.Data.Run;
            if (r == null || !r.Active) return null;
            if (r.Format != Format || ChapterIndex(home, r.Chapter) < 0 && FindChallenge(challenges, r.Challenge) == null)
            {
                Debug.Log($"[RunSave] Discarded an unfinished run saved by version {r.GameVersion} (format {r.Format}).");
                Discard(save);
                return null;
            }
            return r;
        }

        // "Continue": the chapter / challenge of the snapshot becomes the one loaded, and the run scene restores it.
        public static void PrepareResume(SaveService save, HomeSettings home, ChallengeSettings challenges)
        {
            var r = save.Data.Run;
            var challenge = FindChallenge(challenges, r.Challenge);
            ChapterService.Challenge = challenge;
            if (challenge == null)
            {
                save.Data.SelectedChapter = Mathf.Max(0, ChapterIndex(home, r.Chapter));
                save.Commit();
            }
            ResumeRequested = true;
        }

        // "No, thanks" on Home (or a snapshot that cannot be used): the run is lost.
        public static void Discard(SaveService save)
        {
            save.Data.Run = new RunSave();
            save.Commit();
        }

        static int ChapterIndex(HomeSettings home, string id)
        {
            if (home.Chapters == null || string.IsNullOrEmpty(id)) return -1;
            return Array.FindIndex(home.Chapters, c => c != null && c.name == id);
        }

        static ChallengeData FindChallenge(ChallengeSettings settings, string id)
        {
            if (settings == null || settings.Challenges == null || string.IsNullOrEmpty(id)) return null;
            return Array.Find(settings.Challenges, c => c != null && c.name == id);
        }

        // ---- Run side ----

        public bool HasSnapshot => save.Data.Run != null && save.Data.Run.Active;

        // Writes the whole run state. choiceIds = the cards of the level-up / chest screen open now (null = none).
        public void Save(IList<string> choiceIds, bool forChest)
        {
            var r = save.Data.Run ?? new RunSave();
            r.Active = true;
            r.Format = Format;
            r.GameVersion = Application.version;
            r.SavedAtUtcTicks = DateTime.UtcNow.Ticks;
            r.Challenge = ChapterService.Challenge != null ? ChapterService.Challenge.name : "";
            r.Chapter = ChapterService.Challenge != null ? "" : chapters.Current.name;

            r.Elapsed = stats.Elapsed;
            r.RunSeconds = stats.RunSeconds;
            r.Kills = stats.Kills.Value;
            r.BossKills = stats.BossKills;

            r.HeroX = player.Position.x;
            r.HeroY = player.Position.y;
            r.FacingX = player.Facing.x;
            r.FacingY = player.Facing.y;
            r.Hp = player.Hp.Value;
            r.Level = progress.Level.Value;
            r.Xp = progress.Xp.Value;
            r.PendingLevelUps = progress.PendingLevelUps;
            r.LevelUpsChosen = progress.LevelUpsChosen;
            r.PendingChests = progress.PendingChests;
            player.Stats.CaptureRun(r.RunStatAdd, r.RunStatMul);
            r.DamageReductionCap = player.Stats.DamageReductionCap;

            r.Choosing = choiceIds != null;
            r.ChoosingForChest = forChest;
            r.ChoiceIds.Clear();
            if (choiceIds != null) r.ChoiceIds.AddRange(choiceIds);

            upgrades.Capture(r);

            spawner.Capture(r);
            r.BossScheduleNext = roster.ScheduleNext;
            r.NextElite = elites.NextTime;
            r.ArenaActive = arena.Active;
            r.ArenaX = arena.Center.x;
            r.ArenaY = arena.Center.y;
            timeline.Capture(r);

            enemies.Capture(r);
            gems.Capture(r);
            pickups.Capture(r.Pickups);

            save.Data.Run = r;
            save.Commit();
        }

        // The run is over (won, lost, quit, restarted): nothing to continue.
        public void Clear()
        {
            if (!HasSnapshot) return;
            Discard(save);
        }

        // Puts the saved run back. Call once, right after the starting weapon is given and before the first frame.
        // Returns the snapshot, or null when there is nothing to restore (the caller starts a fresh run).
        public RunSave Restore()
        {
            var requested = ResumeRequested;
            ResumeRequested = false;
            var r = save.Data.Run;
            if (!requested || r == null || !r.Active || r.Format != Format) return null;
            var playing = ChapterService.Challenge != null ? ChapterService.Challenge.name : "";
            if (playing != (r.Challenge ?? "") || playing == "" && chapters.Current.name != r.Chapter) return null;

            upgrades.Restore(r);                                   // companions + item picks (no bonus applied again)
            player.Stats.RestoreRun(r.RunStatAdd, r.RunStatMul);   // items, cards and companion buffs as they were
            player.Stats.DamageReductionCap = r.DamageReductionCap;
            player.Restore(new Vector2(r.HeroX, r.HeroY), new Vector2(r.FacingX, r.FacingY), r.Hp);
            progress.Restore(r.Level, r.Xp, r.PendingLevelUps, r.LevelUpsChosen, r.PendingChests);

            stats.Elapsed = r.Elapsed;
            stats.RunSeconds = r.RunSeconds;
            stats.Kills.Value = r.Kills;
            stats.BossKills = r.BossKills;

            roster.ScheduleNext = r.BossScheduleNext;
            spawner.Restore(r);
            elites.NextTime = r.NextElite;
            timeline.Restore(r);

            enemies.Restore(r);
            gems.Restore(r);
            pickups.Restore(r.Pickups);
            if (r.ArenaActive && enemies.BossIndex >= 0) arena.Resume(new Vector2(r.ArenaX, r.ArenaY));
            Debug.Log($"[RunSave] Continued a run at {r.Elapsed:0.0}s: level {r.Level}, {r.Companions.Count} companions, " +
                      $"{r.EnemyCount} enemies, {r.GemCount} gems.");
            return r;
        }
    }
}
