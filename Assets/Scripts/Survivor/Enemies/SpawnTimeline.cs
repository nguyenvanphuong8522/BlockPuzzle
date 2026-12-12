using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Survivor
{
    // Enemy type by name, same order as GameConfig.Enemies (the number is the index there).
    public enum TimelineEnemy
    {
        [InspectorName("Tự chọn (loại cận chiến mới nhất của giai đoạn hiện tại)")] Auto = -1,
        [InspectorName("Cua Con")] CuaCon = 0,
        [InspectorName("Cá Bay")] CaBay = 1,
        [InspectorName("Sứa Độc")] SuaDoc = 2,
        [InspectorName("Sao Biển Gai")] SaoBienGai = 3,
        [InspectorName("Bạch Tuộc")] BachTuoc = 4,
        [InspectorName("Ốc Mượn Hồn")] OcMuonHon = 5,
        [InspectorName("Mực Phun Mực (bắn xa)")] MucPhunMuc = 7,
        [InspectorName("Hải Âu (đàn bay ngang)")] HaiAu = 10,
        [InspectorName("Nhện Độc (để lại vùng độc)")] NhenDoc = 11,
        [InspectorName("Bọ Ngựa")] BoNgua = 12,
        [InspectorName("Cây Ăn Thịt Con (bắn xa)")] CayAnThitCon = 15,
        [InspectorName("Nấm Con (bắn xa)")] NamCon = 16,
        [InspectorName("Cá Kiếm (bắn đạn dài)")] CaKiem = 17,
    }

    public enum TimelinePattern
    {
        [InspectorName("Rải rác quanh màn hình")] Scatter,
        [InspectorName("Vòng vây (vòng tròn khép lại)")] Encircle,
        [InspectorName("Bức tường (hàng ngang)")] Wall,
        [InspectorName("Cụm đông một hướng")] Cluster,
        [InspectorName("Đàn bay ngang qua (xuyên màn hình)")] Swarm,
    }

    // Where enemies appear: just outside the screen (they walk in), or right on the screen at a spot marked by a
    // blinking red X first (SpawnTelegraphSystem; distance and timing: EnemySettings "Xuất hiện trong màn hình").
    public enum SpawnArea
    {
        [InspectorName("Ngoài màn hình")] OffScreen,
        [InspectorName("Trong màn hình (có dấu X báo trước)")] OnScreen,
    }

    public enum TimelineSide
    {
        [InspectorName("Ngẫu nhiên")] Random,
        [InspectorName("Trên")] Top,
        [InspectorName("Dưới")] Bottom,
        [InspectorName("Trái")] Left,
        [InspectorName("Phải")] Right,
        [InspectorName("Trái hoặc phải")] LeftOrRight,
        [InspectorName("Trên hoặc dưới")] TopOrBottom,
        [InspectorName("Góc trên trái (chéo)")] TopLeft,
        [InspectorName("Góc trên phải (chéo)")] TopRight,
        [InspectorName("Góc dưới trái (chéo)")] BottomLeft,
        [InspectorName("Góc dưới phải (chéo)")] BottomRight,
        [InspectorName("Một góc chéo ngẫu nhiên")] AnyCorner,
    }

    // One scripted moment: "at second 90, a wall of octopus from the left".
    [Serializable]
    public sealed class TimelineEvent
    {
        [Tooltip("Name shown in the list (only for you).")]
        public string Note = "Sự kiện";
        [Tooltip("Game time (seconds) it happens. The clock stops during boss fights, so these are 'play time' seconds.")]
        [Min(0f)] public float Time = 30f;
        public TimelinePattern Pattern = TimelinePattern.Cluster;
        public TimelineEnemy Enemy = TimelineEnemy.CuaCon;
        [Tooltip("How many enemies (for a wall: per row).")]
        [Min(1)] public int Count = 20;
        [Tooltip("Where they come from (wall / cluster / swarm). Ignored by Encircle and Scatter.")]
        [ShowIf(nameof(HasSide))]
        public TimelineSide Side = TimelineSide.Random;
        [Tooltip("Distance from the hero where they appear. 0 = just outside the screen.")]
        [HideIf(nameof(IsSwarm))]
        [Min(0f)] public float Distance = 0f;
        [Tooltip("On screen: each enemy appears inside the view (not too close to the hero) after a red X blinks at its spot. " +
                 "Only for patterns that do not march across the screen (Swarm and marching wall / cluster stay off screen).")]
        [ShowIf(nameof(CanBeOnScreen))]
        public SpawnArea Area = SpawnArea.OffScreen;

        // Shown only for Wall / Cluster (the only patterns that use them), under a title naming the pattern.
        [Tooltip("Gap between two enemies (wall) / how tight the group is (cluster).")]
        [Title("$" + nameof(ShapeTitle)), ShowIf(nameof(IsWallOrCluster))]
        [Min(0.2f)] public float Spacing = 0.8f;
        [Tooltip("Wall: how many rows deep.")]
        [ShowIf(nameof(IsWall))]
        [Min(1)] public int Rows = 1;
        [Tooltip("Wall / cluster: march straight across the screen (like the flying swarm) instead of chasing the hero.")]
        [ShowIf(nameof(IsWallOrCluster))]
        public bool March;
        [Tooltip("Marching speed (world units / second).")]
        [ShowIf(nameof(ShowMarchSpeed))]
        [Min(0.2f)] public float MarchSpeed = 2.2f;
        [Tooltip("Health multiplier on top of the normal growth over time.")]
        [Min(0.05f)] public float HpMultiplier = 1f;
        [Tooltip("Spawn them as elites (big, tough, drop a chest). Not with March.")]
        public bool Elite;
        [Tooltip("Spread the spawning over this many seconds (0 = all at once).")]
        [Min(0f)] public float SpawnOverSeconds = 0f;
        [Tooltip("Repeat every N seconds after the first time (0 = once).")]
        [Min(0f)] public float RepeatEvery = 0f;
        [Tooltip("How many extra times it repeats (0 = until the run ends, when Repeat Every > 0).")]
        [Min(0)] public int RepeatTimes = 0;
        [Tooltip("Warning before it starts (seconds): the text below + an arrow on the side it comes from.")]
        [Min(0f)] public float WarningTime = 2f;
        [Tooltip("Show the warning on screen (the text below + the arrow on the screen edge). Off = no warning UI for this event.")]
        public bool ShowWarningUI = true;
        [Tooltip("Play the warning sound.")]
        public bool WarningSound = true;
        [Tooltip("Text shown at the warning: a key from Localization.csv (announce.*) or plain text. Empty = no text.")]
        public string Announce = "";
        public Color AnnounceColor = new Color(1f, 0.55f, 0.3f);

        // Inspector only (Odin ShowIf / Title): which fields the chosen Pattern uses.
        bool IsWall => Pattern == TimelinePattern.Wall;
        bool IsSwarm => Pattern == TimelinePattern.Swarm;
        bool IsWallOrCluster => Pattern == TimelinePattern.Wall || Pattern == TimelinePattern.Cluster;
        bool HasSide => Pattern != TimelinePattern.Encircle && Pattern != TimelinePattern.Scatter;
        bool ShowMarchSpeed => IsWallOrCluster && March;
        bool CanBeOnScreen => !IsSwarm && !(IsWallOrCluster && March);
        // This event really spawns on screen (its pattern allows it).
        public bool SpawnsOnScreen => Area == SpawnArea.OnScreen && CanBeOnScreen;
        string ShapeTitle => IsWall ? "Bức tường" : "Cụm đông một hướng";
    }

    // One enemy type of a phase and how often it comes compared to the others of that phase.
    [Serializable]
    public sealed class PhaseEnemy
    {
        [Tooltip("Enemy type. 'Auto' is not allowed here (ignored): pick a real type.")]
        public TimelineEnemy Enemy = TimelineEnemy.CuaCon;
        [Tooltip("Relative chance among the types of this phase (2 = twice as often as a type with 1).")]
        [Min(0f)] public float Weight = 1f;
    }

    // A stretch of the run for the normal trickle of enemies: "from 0:00 to 2:00, crabs and flying fish, 2 -> 6 a second".
    [Serializable]
    public sealed class SpawnPhase
    {
        [Tooltip("Name shown in the list (only for you).")]
        public string Note = "Giai đoạn";
        [Tooltip("Start (game seconds, the clock stops during boss fights).")]
        [Min(0f)] public float From;
        [Tooltip("End (game seconds): no more normal enemies from this phase after it. 0 = never ends (until the run ends).")]
        [Min(0f)] public float To = 60f;
        [Tooltip("Enemy types that come in this phase. Empty = no normal enemies during this phase.")]
        public List<PhaseEnemy> Enemies = new List<PhaseEnemy> { new PhaseEnemy() };
        [Tooltip("Enemies per second at the start of the phase (times the chapter's Spawn Rate Scale). " +
                 "With To = 0 (never ends) it is the rate for the whole phase.")]
        [Min(0f)] public float RateStart = 2f;
        [Tooltip("Enemies per second at the end of the phase (it goes smoothly from start to end).")]
        [HideIf(nameof(Endless))]
        [Min(0f)] public float RateEnd = 4f;
        [Tooltip("No new normal enemies while this many are alive (0 = no limit). Events / swarms / bosses ignore it.")]
        [Min(0)] public int MaxAlive;
        [Tooltip("Most normal enemies this phase spawns in total (0 = no limit). Once reached, no more normal enemies " +
                 "from it, even before To. Events / swarms / bosses are not counted.")]
        [Min(0)] public int MaxTotal;
        [Tooltip("On screen: the normal enemies of this phase appear inside the view (not too close to the hero) after a red X " +
                 "blinks at their spot. Off screen: just outside it.")]
        public SpawnArea Area = SpawnArea.OffScreen;
        [Tooltip("Health multiplier on top of the normal growth over time.")]
        [Min(0.05f)] public float HpMultiplier = 1f;

        // To = 0: the phase never ends.
        public bool Endless => To <= 0f;
        public bool Covers(float t) => t >= From && (Endless || t < To);
        public float RateAt(float t) =>
            Endless ? RateStart : Mathf.Lerp(RateStart, RateEnd, To > From ? Mathf.Clamp01((t - From) / (To - From)) : 0f);
    }

    // The scripted enemy timeline: Assets/Resources/SpawnTimeline.asset (a chapter can use its own, ChapterData.Timeline).
    // Phases = the normal trickle of enemies over time; Events = scripted moments on top of it.
    [CreateAssetMenu(menuName = "Survivor/Spawn Timeline", fileName = "SpawnTimeline")]
    public sealed class SpawnTimeline : ScriptableObject
    {
        [Tooltip("Turn the scripted events on / off. The phases (normal enemies) always run.")]
        public bool Enabled = true;

        [Header("Quái thường theo giai đoạn")]
        [Tooltip("The only source of normal enemies: which types come and how many per second, by time. " +
                 "A phase stops at its To (To = 0: never stops); no phase at that time = no normal enemies. " +
                 "Right-click the asset > 'Kiểm tra giai đoạn' lists gaps / empty phases.")]
        public List<SpawnPhase> Phases = DefaultPhases();

        [Header("Sự kiện")]
        [Tooltip("Turn off the automatic horde (circle of enemies every minute) - the timeline takes over.")]
        public bool ReplaceAutoHordes = true;
        [Tooltip("Master switch for the warning UI (text + edge arrow) of every event. Off = no event shows a warning, whatever its own setting.")]
        public bool ShowWarnings = true;

        public List<TimelineEvent> Events = new List<TimelineEvent>
        {
            new TimelineEvent
            {
                Note = "0:30 đàn cua", Time = 30f, Pattern = TimelinePattern.Cluster, Enemy = TimelineEnemy.CuaCon,
                Count = 28, Spacing = 0.7f, Announce = "announce.crab_swarm"
            },
            new TimelineEvent
            {
                Note = "1:00 vòng vây sứa", Time = 60f, Pattern = TimelinePattern.Encircle, Enemy = TimelineEnemy.SuaDoc,
                Count = 36, Announce = "announce.jelly_ring", AnnounceColor = new Color(0.8f, 0.5f, 1f)
            },
            new TimelineEvent
            {
                Note = "1:30 tường bạch tuộc", Time = 90f, Pattern = TimelinePattern.Wall, Enemy = TimelineEnemy.BachTuoc,
                Count = 14, Rows = 2, Spacing = 1f, Side = TimelineSide.LeftOrRight, March = true, MarchSpeed = 1.8f,
                Announce = "announce.octopus_wall", AnnounceColor = new Color(1f, 0.4f, 0.6f)
            },
            new TimelineEvent
            {
                Note = "2:00 tường sao biển", Time = 120f, Pattern = TimelinePattern.Wall, Enemy = TimelineEnemy.SaoBienGai,
                Count = 16, Spacing = 0.8f, Side = TimelineSide.TopOrBottom, Announce = "announce.starfish"
            },
            new TimelineEvent
            {
                Note = "2:30 vòng vây cá bay", Time = 150f, Pattern = TimelinePattern.Encircle, Enemy = TimelineEnemy.CaBay,
                Count = 48, Announce = "announce.surrounded"
            },
            new TimelineEvent
            {
                Note = "3:30 ốc tinh anh", Time = 210f, Pattern = TimelinePattern.Cluster, Enemy = TimelineEnemy.OcMuonHon,
                Count = 2, Spacing = 1.6f, Elite = true, Announce = "announce.giant_hermit"
            },
            new TimelineEvent
            {
                Note = "4:00 mực bao quanh", Time = 240f, Pattern = TimelinePattern.Scatter, Enemy = TimelineEnemy.MucPhunMuc,
                Count = 10, Announce = "announce.squid"
            },
            new TimelineEvent
            {
                Note = "từ 4:30 vòng vây mỗi 60s", Time = 270f, Pattern = TimelinePattern.Encircle, Enemy = TimelineEnemy.Auto,
                Count = 50, RepeatEvery = 60f, Announce = "announce.surrounded"
            },
        };

        // The phase that spawns normal enemies at second t: the first in the list that covers t (From <= t < To,
        // or To = 0). Null in a gap, before the first phase and after the last one ends: no normal enemies then.
        public SpawnPhase PhaseAt(float t)
        {
            if (Phases == null) return null;
            foreach (var p in Phases)
                if (p != null && p.Covers(t)) return p;
            return null;
        }

        // The phase whose enemy TYPES are used at second t (elites, 'Auto' events, hordes): the one in force, or in
        // a gap / after the end the latest one started, or before the first phase the first one. So those still
        // pick fitting types while no normal enemies come. Null only when there are no phases at all.
        SpawnPhase TypesPhaseAt(float t)
        {
            if (Phases == null) return null;
            SpawnPhase started = null, first = null;
            for (var i = 0; i < Phases.Count; i++)
            {
                var p = Phases[i];
                if (p == null) continue;
                if (p.Covers(t)) return p;
                if (p.From <= t && (started == null || p.From >= started.From)) started = p;
                if (first == null || p.From < first.From) first = p;
            }
            return started ?? first;
        }

        // A phase entry that can really spawn: a normal (non-boss) type with weight > 0.
        public static bool CanSpawn(PhaseEnemy e, GameConfig config) =>
            e != null && e.Weight > 0f && e.Enemy != TimelineEnemy.Auto &&
            (int)e.Enemy >= 0 && (int)e.Enemy < config.Enemies.Length && !config.Enemies[(int)e.Enemy].IsBoss;

        // A random type of the phase at second t, by weight. -1 = this phase has none.
        public int PickType(float t, GameConfig config)
        {
            var phase = TypesPhaseAt(t);
            if (phase == null || phase.Enemies == null) return -1;
            var total = 0f;
            foreach (var e in phase.Enemies)
                if (CanSpawn(e, config)) total += e.Weight;
            if (total <= 0f) return -1;
            var roll = UnityEngine.Random.Range(0f, total);
            var last = -1;
            foreach (var e in phase.Enemies)
            {
                if (!CanSpawn(e, config)) continue;
                last = (int)e.Enemy;
                roll -= e.Weight;
                if (roll <= 0f) return last;
            }
            return last;
        }

        // The types of the phase at second t (no duplicates), in the order of its list (the last one = the newest).
        public void TypesAt(float t, GameConfig config, List<int> into)
        {
            into.Clear();
            var phase = TypesPhaseAt(t);
            if (phase == null || phase.Enemies == null) return;
            foreach (var e in phase.Enemies)
                if (CanSpawn(e, config) && !into.Contains((int)e.Enemy)) into.Add((int)e.Enemy);
        }

        // 'Auto' for events / hordes: the last melee type listed in the phase at second t (falls back to its last
        // type, then to type 0).
        public int NewestMelee(float t, GameConfig config)
        {
            var phase = TypesPhaseAt(t);
            int melee = -1, any = -1;
            if (phase != null && phase.Enemies != null)
                foreach (var e in phase.Enemies)
                {
                    if (!CanSpawn(e, config)) continue;
                    var i = (int)e.Enemy;
                    any = i;
                    if (!config.Enemies[i].IsRanged) melee = i;
                }
            return melee >= 0 ? melee : any >= 0 ? any : 0;
        }

        // Mistakes: overlaps, To before From, empty phases, 'Auto' entries. With `withRests` also the stretches with
        // no normal enemies (gaps, before the first phase, after the last one ends, compared to `surviveSeconds`):
        // those can be on purpose, so the run start does not warn about them, only 'Kiểm tra giai đoạn' lists them.
        public List<string> Problems(float surviveSeconds, bool withRests = false)
        {
            var list = new List<string>();
            if (Phases == null || Phases.Count == 0)
            {
                list.Add("No phases: no normal enemies will spawn.");
                return list;
            }
            var sorted = new List<SpawnPhase>();
            foreach (var p in Phases) if (p != null) sorted.Add(p);
            if (sorted.Count == 0)
            {
                list.Add("No phases: no normal enemies will spawn.");
                return list;
            }
            sorted.Sort((a, b) => a.From.CompareTo(b.From));
            if (withRests && sorted[0].From > 0f) list.Add($"No normal enemies 0s - {sorted[0].From}s (before '{sorted[0].Note}').");
            var end = 0f; // where the phases stop covering the run (infinity once one never ends)
            for (var i = 0; i < sorted.Count; i++)
            {
                var p = sorted[i];
                var pEnd = p.Endless ? float.PositiveInfinity : p.To;
                end = Mathf.Max(end, pEnd);
                if (!p.Endless && p.To <= p.From) list.Add($"'{p.Note}': To ({p.To}) is not after From ({p.From}): it never spawns.");
                var valid = 0;
                if (p.Enemies != null)
                    foreach (var e in p.Enemies)
                    {
                        if (e != null && e.Enemy == TimelineEnemy.Auto) list.Add($"'{p.Note}': 'Auto' is not allowed in phases (ignored).");
                        else if (e != null && e.Weight > 0f && Enum.IsDefined(typeof(TimelineEnemy), e.Enemy)) valid++;
                    }
                if (valid == 0) list.Add($"'{p.Note}': no enemy type (or all weights 0): no normal enemies during it.");
                if (i + 1 < sorted.Count)
                {
                    var next = sorted[i + 1];
                    // Against everything covered so far (`end`), so a long or endless phase also catches later ones.
                    if (next.From < end)
                        list.Add($"'{p.Note}' and '{next.Note}' overlap (from {next.From}s): the first in the list wins.");
                    else if (withRests && next.From > end)
                        list.Add($"No normal enemies {end}s - {next.From}s (gap before '{next.Note}').");
                }
            }
            if (withRests && surviveSeconds > 0f && end < surviveSeconds)
                list.Add($"Phases end at {end}s but the chapter lasts {surviveSeconds}s: no normal enemies after that.");
            return list;
        }

        // Code default (used only when no timeline asset is found).
        static List<SpawnPhase> DefaultPhases()
        {
            return new List<SpawnPhase>
            {
                new SpawnPhase
                {
                    Note = "0:00 - 2:00", From = 0f, To = 120f, RateStart = 2f, RateEnd = 11.6f,
                    Enemies = new List<PhaseEnemy>
                    {
                        new PhaseEnemy { Enemy = TimelineEnemy.CuaCon, Weight = 10f },
                        new PhaseEnemy { Enemy = TimelineEnemy.CaBay, Weight = 6f },
                    }
                },
                new SpawnPhase
                {
                    Note = "2:00 - 5:00", From = 120f, To = 300f, RateStart = 11.6f, RateEnd = 26f,
                    Enemies = new List<PhaseEnemy>
                    {
                        new PhaseEnemy { Enemy = TimelineEnemy.CuaCon, Weight = 10f },
                        new PhaseEnemy { Enemy = TimelineEnemy.CaBay, Weight = 6f },
                        new PhaseEnemy { Enemy = TimelineEnemy.SuaDoc, Weight = 6f },
                        new PhaseEnemy { Enemy = TimelineEnemy.MucPhunMuc, Weight = 3f },
                        new PhaseEnemy { Enemy = TimelineEnemy.SaoBienGai, Weight = 5f },
                    }
                },
                new SpawnPhase
                {
                    Note = "5:00 - 10:00", From = 300f, To = 600f, RateStart = 26f, RateEnd = 50f,
                    Enemies = new List<PhaseEnemy>
                    {
                        new PhaseEnemy { Enemy = TimelineEnemy.CuaCon, Weight = 10f },
                        new PhaseEnemy { Enemy = TimelineEnemy.CaBay, Weight = 6f },
                        new PhaseEnemy { Enemy = TimelineEnemy.SuaDoc, Weight = 6f },
                        new PhaseEnemy { Enemy = TimelineEnemy.MucPhunMuc, Weight = 3f },
                        new PhaseEnemy { Enemy = TimelineEnemy.SaoBienGai, Weight = 5f },
                        new PhaseEnemy { Enemy = TimelineEnemy.BachTuoc, Weight = 4f },
                        new PhaseEnemy { Enemy = TimelineEnemy.OcMuonHon, Weight = 2f },
                    }
                },
            };
        }

        // The timeline a run plays: the chapter's own, or Resources/SpawnTimeline.asset.
        public static SpawnTimeline For(ChapterData chapter) =>
            chapter != null && chapter.Timeline != null ? chapter.Timeline : LoadOrDefault();

#if UNITY_EDITOR
        // Lists gaps / overlaps / empty phases in the Console (checked against 600 s, the usual chapter length).
        [ContextMenu("Kiểm tra giai đoạn")]
        void CheckPhases()
        {
            var problems = Problems(600f, withRests: true);
            if (problems.Count == 0) Debug.Log($"{name}: phases OK (0 - 600 s covered).", this);
            else Debug.LogWarning($"{name}: {problems.Count} problem(s)\n- " + string.Join("\n- ", problems), this);
        }
#endif

        public static SpawnTimeline LoadOrDefault()
        {
            var timeline = Resources.Load<SpawnTimeline>("SpawnTimeline");
            return timeline != null ? timeline : CreateInstance<SpawnTimeline>();
        }
    }
}
