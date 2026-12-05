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
        public TalentSave Talents = new TalentSave();
        public ShopSave Shop = new ShopSave();
        public EquipmentSave Equipment = new EquipmentSave();
        public List<ChallengeSave> Challenges = new List<ChallengeSave>(); // Home > Thử thách (ChallengeService)
        public TutorialSave Tutorial = new TutorialSave(); // finished tutorial sequences (TutorialService)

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
}
