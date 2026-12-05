using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // One time, when there is no PlayerSaveData yet: builds it from the PlayerPrefs keys the services used before
    // (gems.value, energy.*, chapter.<asset>.*, profile.*, talent.*, patrol.since, shop.*). A new player gets the
    // HomeSettings start values. The old keys are left in place (harmless, and a way back if ever needed).
    public static class LegacySaveMigration
    {
        public static PlayerSaveData FromPlayerPrefs(HomeSettings settings, ShopSettings shop)
        {
            var now = DateTime.UtcNow.Ticks;
            var data = new PlayerSaveData
            {
                Gems = PlayerPrefs.GetInt("gems.value", settings.StartGems),
                Gold = PlayerPrefs.GetInt("gold.value", settings.StartGold),
                Energy = new EnergySave
                {
                    Value = PlayerPrefs.GetInt("energy.value", settings.StartEnergy),
                    SinceTicks = Ticks("energy.time", now),
                },
                Profile = new ProfileSave
                {
                    Name = PlayerPrefs.GetString("profile.name", ""),
                    Id = PlayerPrefs.GetInt("profile.id", 0),
                    Level = Mathf.Max(1, PlayerPrefs.GetInt("profile.level", 1)),
                    Exp = Mathf.Max(0, PlayerPrefs.GetInt("profile.exp", 0)),
                },
                SelectedChapter = Mathf.Max(0, PlayerPrefs.GetInt("chapter.selected", 0)),
                PatrolSinceTicks = Ticks("patrol.since", now),
                Talents = new TalentSave { Nodes = Mathf.Max(0, PlayerPrefs.GetInt("talent.nodes", 0)) },
            };
            if (data.Profile.Id <= 0) data.Profile.Id = UnityEngine.Random.Range(1000, 10000);

            foreach (var part in PlayerPrefs.GetString("talent.milestones", "").Split(','))
                if (int.TryParse(part, out var level) && !data.Talents.Milestones.Contains(level))
                    data.Talents.Milestones.Add(level);

            foreach (var chapter in ChapterNames(settings))
            {
                var c = new ChapterSave
                {
                    Id = chapter.name,
                    Cleared = PlayerPrefs.GetInt($"chapter.{chapter.name}.cleared", 0) == 1,
                    BestSeconds = PlayerPrefs.GetFloat($"chapter.{chapter.name}.best", 0f),
                };
                if (chapter.data?.Milestones != null)
                    foreach (var m in chapter.data.Milestones)
                    {
                        if (m == null) continue;
                        var id = ChapterRewardService.MilestoneId(m);
                        if (PlayerPrefs.GetInt($"chapter.{chapter.name}.reward.{id}", 0) == 1 && !c.ClaimedRewards.Contains(id))
                            c.ClaimedRewards.Add(id);
                    }
                if (c.Cleared || c.BestSeconds > 0f || c.ClaimedRewards.Count > 0) data.Chapters.Add(c);
            }

            if (shop.GemPacks != null)
                foreach (var p in shop.GemPacks)
                    if (p != null && PlayerPrefs.GetInt("shop.gems." + p.Id, 0) == 1) data.Shop.BoughtPacks.Add(p.Id);
            if (shop.GoldOffers != null)
                foreach (var o in shop.GoldOffers)
                    if (o != null && long.TryParse(PlayerPrefs.GetString("shop.gold." + o.Id, ""), out var t))
                        data.Shop.OfferClaims.Add(new OfferClaim { Id = o.Id, Ticks = t });

            return data;
        }

        // A brand-new player: HomeSettings start values, without reading any old key.
        public static PlayerSaveData NewPlayer(HomeSettings settings)
        {
            var now = DateTime.UtcNow.Ticks;
            return new PlayerSaveData
            {
                Gems = settings.StartGems,
                Gold = settings.StartGold,
                Energy = new EnergySave { Value = settings.StartEnergy, SinceTicks = now },
                Profile = new ProfileSave { Id = UnityEngine.Random.Range(1000, 10000) },
                PatrolSinceTicks = now,
            };
        }

        static long Ticks(string key, long fallback) =>
            long.TryParse(PlayerPrefs.GetString(key, ""), out var t) ? t : fallback;

        static IEnumerable<(string name, ChapterData data)> ChapterNames(HomeSettings settings)
        {
            var any = false;
            if (settings.Chapters != null)
                foreach (var c in settings.Chapters)
                    if (c != null)
                    {
                        any = true;
                        yield return (c.name, c);
                    }
            if (!any) yield return ("Chapter1", null); // ChapterService's fallback chapter
        }
    }
}
