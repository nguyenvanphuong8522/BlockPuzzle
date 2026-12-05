using System;
using System.Collections.Generic;
using System.Text;
using MessagePipe;

namespace Survivor
{
    // The run's analytics events (run_start, level_up_show / level_up_choose, boss_defeat, run_end), called by
    // GameController. Every event of a run carries run_number, mode and chapter so the data can be cut by them.
    public sealed class RunAnalytics : IDisposable
    {
        readonly AnalyticsService analytics;
        readonly GameStats stats;
        readonly PlayerProgress progress;
        readonly Player player;
        readonly CompanionSystem companions;
        readonly ChapterService chapters;
        readonly ChallengeService challenges;
        readonly PlayerProfileService profile;
        readonly GameConfig config;
        readonly IDisposable subscription;
        readonly StringBuilder sb = new StringBuilder();
        int runNumber;
        bool ended;

        public RunAnalytics(AnalyticsService analytics, GameStats stats, PlayerProgress progress, Player player,
            CompanionSystem companions, ChapterService chapters, ChallengeService challenges,
            PlayerProfileService profile, GameConfig config, ISubscriber<EnemyKilledEvent> killed)
        {
            this.analytics = analytics;
            this.stats = stats;
            this.progress = progress;
            this.player = player;
            this.companions = companions;
            this.chapters = chapters;
            this.challenges = challenges;
            this.profile = profile;
            this.config = config;
            subscription = killed.Subscribe(OnKilled);
        }

        public void Dispose() => subscription.Dispose();

        string Mode => challenges.Active != null ? "challenge" : "chapter";
        string Chapter => challenges.Active != null ? challenges.Active.name : chapters.Current != null ? chapters.Current.name : "";

        AnalyticsEvent Event(string name) => analytics.Event(name)
            .Add("run_number", runNumber).Add("mode", Mode).Add("chapter", Chapter);

        public void RunStarted()
        {
            runNumber = analytics.NextRunNumber();
            Event("run_start")
                .Add("chapter_index", challenges.Active != null ? challenges.ActiveIndex : chapters.SelectedIndex)
                .Add("player_level", profile.Level)
                .Add("hero_hp", player.Stats.MaxHp)
                .Add("hero_atk", player.Stats.Might)
                .Send();
        }

        public void ChoiceShown(ChoiceKind kind, List<UpgradeOption> options)
        {
            var e = Event("level_up_show").Add("kind", KindName(kind)).Add("level", progress.Level.Value)
                .Add("seconds", stats.Elapsed);
            for (var i = 0; i < options.Count && i < 3; i++) e.Add("option_" + (i + 1), OptionName(options[i]));
            e.Send();
        }

        public void ChoiceMade(ChoiceKind kind, List<UpgradeOption> options, int index)
        {
            Event("level_up_choose").Add("kind", KindName(kind)).Add("level", progress.Level.Value)
                .Add("seconds", stats.Elapsed).Add("pick", OptionName(options[index])).Add("pick_index", index)
                .Add("options", Join(options))
                .Send();
        }

        // result: win, lose, quit (pause > Quit) or restart (pause > Restart). Sent once per run.
        public void RunEnded(string result, bool firstClear = false)
        {
            if (ended) return;
            ended = true;
            Event("run_end").Add("result", result)
                .Add("seconds", stats.Elapsed).Add("real_seconds", stats.RunSeconds)
                .Add("level", progress.Level.Value).Add("kills", stats.Kills.Value).Add("boss_kills", stats.BossKills)
                .Add("hp_left", Math.Max(0f, player.Hp.Value)).Add("first_clear", firstClear)
                .Add("companions", Companions())
                .Send();
        }

        void OnKilled(EnemyKilledEvent e)
        {
            if (!e.IsBoss) return;
            var id = e.Type >= 0 && e.Type < config.Enemies.Length ? config.Enemies[e.Type].Id : e.Type.ToString();
            Event("boss_defeat").Add("boss", id).Add("seconds", stats.Elapsed).Add("real_seconds", stats.RunSeconds)
                .Add("level", progress.Level.Value).Add("hp_left", Math.Max(0f, player.Hp.Value))
                .Send();
        }

        static string KindName(ChoiceKind kind) => kind switch
        {
            ChoiceKind.Chest => "chest",
            ChoiceKind.Item => "item",
            _ => "companion"
        };

        static string OptionName(UpgradeOption o) =>
            string.IsNullOrEmpty(o.Id) ? "unknown" : o.Stars > 0 ? o.Id + ":" + o.Stars : o.Id;

        string Join(List<UpgradeOption> options)
        {
            sb.Clear();
            foreach (var o in options) sb.Append(sb.Length > 0 ? "," : "").Append(OptionName(o));
            return sb.ToString();
        }

        // The team at the end: "Monkey:5,Otter:3".
        string Companions()
        {
            sb.Clear();
            foreach (var c in companions.Companions)
                sb.Append(sb.Length > 0 ? "," : "").Append(c.Data != null ? c.Data.name : "?").Append(':').Append(c.Level);
            return sb.ToString();
        }
    }
}
