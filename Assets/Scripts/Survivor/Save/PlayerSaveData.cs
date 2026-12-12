using System;
using System.Collections.Generic;

namespace Survivor
{
    // Everything about the player's progress, in one object: what a cloud save (Unity Cloud Save or our own REST
    // server) will upload / download. Device settings (sound, language, display, haptics, debug) are NOT here: they
    // stay in PlayerPrefs on each device. JsonUtility-friendly: plain fields, lists, no dictionaries.
    // Rules: only add fields (old saves read them as their default); a change of meaning = bump CurrentVersion and
    // convert in SaveService.Upgrade.
    [Serializable]
    public sealed class PlayerSaveData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public int Revision;          // +1 on every change: lets a future cloud sync tell which copy is newer
        public long SavedAtUtcTicks;  // when it last changed (device clock, UTC)

        public int Gems;
        public int Gold;
        public EnergySave Energy = new EnergySave();
        public ProfileSave Profile = new ProfileSave();
        public int SelectedChapter;
        public List<ChapterSave> Chapters = new List<ChapterSave>();
        public long PatrolSinceTicks; // UTC ticks of the last patrol claim
        public int QuickPatrolDay;    // UTC day (days since 0001-01-01) of QuickPatrolUsed
        public int QuickPatrolUsed;   // Quick Patrols used that day
        public TalentSave Talents = new TalentSave();
        public ShopSave Shop = new ShopSave();
        public EquipmentSave Equipment = new EquipmentSave();
        public List<ChallengeSave> Challenges = new List<ChallengeSave>(); // Home > Thử thách (ChallengeService)
        public TutorialSave Tutorial = new TutorialSave(); // finished tutorial sequences (TutorialService)
        public RunSave Run = new RunSave(); // the unfinished run to continue, Active = false when none (RunSaveService)

        // The form stored locally and in the cloud (UGS Cloud Save: one key with this string).
        public string ToJson() => UnityEngine.JsonUtility.ToJson(this);
        public static PlayerSaveData FromJson(string json) => UnityEngine.JsonUtility.FromJson<PlayerSaveData>(json);
        public PlayerSaveData Clone() => FromJson(ToJson());

        // Progress of one chapter, by its asset name (ChapterData.name), or null.
        public ChapterSave FindChapter(string id)
        {
            foreach (var c in Chapters)
                if (c.Id == id) return c;
            return null;
        }

        // Progress of one challenge, by its asset name (ChallengeData.name), or null.
        public ChallengeSave FindChallenge(string id)
        {
            if (Challenges == null) return null;
            foreach (var c in Challenges)
                if (c.Id == id) return c;
            return null;
        }

        public ChallengeSave Challenge(string id)
        {
            var c = FindChallenge(id);
            if (c == null)
            {
                c = new ChallengeSave { Id = id };
                Challenges ??= new List<ChallengeSave>();
                Challenges.Add(c);
            }
            return c;
        }

        public ChapterSave Chapter(string id)
        {
            var c = FindChapter(id);
            if (c == null)
            {
                c = new ChapterSave { Id = id };
                Chapters.Add(c);
            }
            return c;
        }
    }

    [Serializable]
    public sealed class EnergySave
    {
        public int Value;
        public long SinceTicks; // UTC ticks of the last +1 (or of when it dropped below the max)
    }

    [Serializable]
    public sealed class ProfileSave
    {
        public string Name = ""; // "" = never renamed
        public int Id;           // default name "Player 4821"
        public int Level = 1;
        public int Exp;
    }

    [Serializable]
    public sealed class ChapterSave
    {
        public string Id;          // ChapterData asset name: never rename a released chapter asset
        public bool Cleared;
        public float BestSeconds;
        public List<string> ClaimedRewards = new List<string>(); // ChapterRewardService.MilestoneId: "clear", "t180"
    }

    // One Boss Rush challenge, by its asset name (ChallengeData.name).
    [Serializable]
    public sealed class ChallengeSave
    {
        public string Id;
        public bool Cleared;
        public bool FirstClearClaimed;
        public int BestBosses;          // most bosses beaten in one run
        public float BestClearSeconds;  // fastest clear (real run time), 0 = never cleared
        public int Day;                 // local date yyyymmdd of AttemptsToday
        public int AttemptsToday;
    }

    [Serializable]
    public sealed class TalentSave
    {
        public int Nodes;                               // nodes bought, in order
        public List<int> Milestones = new List<int>();  // bought milestone levels
    }

    [Serializable]
    public sealed class ShopSave
    {
        public List<string> BoughtPacks = new List<string>();          // GemPack.Id bought at least once
        public List<OfferClaim> OfferClaims = new List<OfferClaim>();  // last claim of each GoldOffer.Id

        public OfferClaim FindClaim(string id)
        {
            foreach (var c in OfferClaims)
                if (c.Id == id) return c;
            return null;
        }
    }

    // Home > Trang bị (EquipmentService). Lists indexed by EquipSlot are filled up to EquipSlots.Count when read.
    [Serializable]
    public sealed class EquipmentSave
    {
        public List<OwnedEquipment> Items = new List<OwnedEquipment>();
        public List<int> Equipped = new List<int>();   // per slot: Uid of the piece worn, 0 = empty
        public List<int> SlotLevels = new List<int>(); // per slot, starts at 1
        public List<int> Materials = new List<int>();  // per slot: upgrade materials owned
        public int NextUid = 1;
        public bool StarterGiven;
    }

    [Serializable]
    public sealed class OwnedEquipment
    {
        public int Uid;    // unique in this save
        public string Id;  // EquipmentData asset name
        public int Rarity; // Rarity enum value
    }

    [Serializable]
    public sealed class OfferClaim
    {
        public string Id;
        public long Ticks; // UTC
    }

    [Serializable]
    public sealed class TutorialSave
    {
        public List<string> Done = new List<string>(); // TutorialSequence ids already finished
    }

    // Snapshot of an unfinished run (RunSaveService), so a run left by closing / killing the app can be continued
    // exactly. Active = false: no run to continue. Format = RunSaveService.Format when written: a snapshot written in
    // another format (an older game version whose run systems differ) is thrown away instead of being continued.
    [Serializable]
    public sealed class RunSave
    {
        public bool Active;
        public int Format;
        public string GameVersion;       // Application.version that wrote it (information only)
        public long SavedAtUtcTicks;

        public string Chapter;           // ChapterData asset name played
        public string Challenge;         // ChallengeData asset name, "" = a normal chapter run

        // Clocks and counters
        public float Elapsed, RunSeconds;
        public int Kills, BossKills;

        // Hero
        public float HeroX, HeroY, FacingX = 1f, FacingY;
        public float Hp;
        public int Level = 1, Xp, PendingLevelUps, LevelUpsChosen, PendingChests;
        public List<float> RunStatAdd = new List<float>();  // PlayerStats Run layer, by HeroStat
        public List<float> RunStatMul = new List<float>();
        public float DamageReductionCap;

        // Level-up / chest screen open when saved (its cards, so quitting does not reroll them)
        public bool Choosing, ChoosingForChest;
        public List<string> ChoiceIds = new List<string>();

        public List<RunCompanionSave> Companions = new List<RunCompanionSave>(); // in slot order
        public List<RunItemSave> Items = new List<RunItemSave>();

        // Spawning
        public float SpawnAccumulator, NextHorde, NextElite;
        public int BossesSpawned, BossScheduleNext;
        public List<int> PhaseSpawned = new List<int>(); // normal enemies spawned per SpawnTimeline phase (by index)
        public bool ArenaActive;
        public float ArenaX, ArenaY;     // boss arena center when a boss is alive
        public List<RunTimelineEventSave> TimelineEvents = new List<RunTimelineEventSave>();
        public List<RunTimelineStreamSave> TimelineStreams = new List<RunTimelineStreamSave>();

        // World. Enemies and gems can number in the thousands, so they are packed as binary in Base64 (exact floats,
        // about a quarter of the size of JSON objects: the save is encrypted on every write and that cost grows with it).
        public int EnemyCount, GemCount;
        public List<string> EnemyTypes = new List<string>(); // enemy type ids used in EnemiesPacked (GameConfig ids)
        public string EnemiesPacked = "";                     // EnemySystem.Capture
        public string GemsPacked = "";                        // GemSystem.Capture
        public List<RunPickupSave> Pickups = new List<RunPickupSave>();
    }

    [Serializable]
    public sealed class RunCompanionSave
    {
        public string Id;   // CompanionData asset name
        public int Level;
    }

    [Serializable]
    public sealed class RunItemSave
    {
        public string Id;   // ItemData asset name
        public int Picks;
    }

    [Serializable]
    public sealed class RunPickupSave
    {
        public int Kind;        // PickupKind
        public float X, Y, Age, Timer, StartX, StartY, AwayX, AwayY;
        public byte State;
    }

    [Serializable]
    public sealed class RunTimelineEventSave
    {
        public float NextTime;
        public int Fired;
        public bool Done, Warned;
        public float SideX, SideY;
    }

    [Serializable]
    public sealed class RunTimelineStreamSave
    {
        public int Event;       // index in SpawnTimeline.Events
        public string Type;
        public float Hp, VelX, VelY, Life, Timer, Interval;
        public int Next;
        public List<float> Offsets = new List<float>(); // x, y pairs
    }
}
