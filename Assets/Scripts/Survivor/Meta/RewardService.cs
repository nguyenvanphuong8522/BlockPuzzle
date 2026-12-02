using System.Collections.Generic;

namespace Survivor
{
    // Gives rewards (gems, gold, energy) and works out the end-of-run reward of a chapter.
    public sealed class RewardService
    {
        readonly GemService gems;
        readonly GoldService gold;
        readonly EnergyService energy;
        readonly PlayerProfileService profile;

        public RewardService(GemService gems, GoldService gold, EnergyService energy, PlayerProfileService profile)
        {
            this.gems = gems;
            this.gold = gold;
            this.energy = energy;
            this.profile = profile;
        }

        public void Grant(RewardItem reward)
        {
            if (reward == null || reward.Amount <= 0) return;
            switch (reward.Kind)
            {
                case RewardKind.Gem: gems.Add(reward.Amount); break;
                case RewardKind.Energy: energy.Add(reward.Amount); break;
                case RewardKind.Gold: gold.Add(reward.Amount); break;
                case RewardKind.Exp: profile.AddExp(reward.Amount); break;
            }
        }

        public void Grant(IEnumerable<RewardItem> rewards)
        {
            if (rewards == null) return;
            foreach (var r in rewards) Grant(r);
        }

        // End of a run: every RunRewards step reached by `seconds`, plus WinRewards when survived, plus account EXP. Same kinds are added
        // together (one gold line, one gem line...), in RewardKind order.
        public List<RewardItem> RunRewards(ChapterData chapter, float seconds, bool survived)
        {
            var totals = new SortedDictionary<RewardKind, int>();
            if (chapter.RunRewards != null)
                foreach (var tier in chapter.RunRewards)
                    if (tier != null && seconds >= tier.Seconds - 0.01f) Add(totals, tier.Rewards);
            if (survived) Add(totals, chapter.WinRewards);
            var exp = profile.RunExp(seconds, survived); // account EXP (HomeSettings > Cấp người chơi)
            if (exp > 0) Add(totals, new[] { new RewardItem(RewardKind.Exp, exp) });

            var list = new List<RewardItem>();
            foreach (var pair in totals)
                if (pair.Value > 0) list.Add(new RewardItem(pair.Key, pair.Value));
            return list;
        }

        static void Add(SortedDictionary<RewardKind, int> totals, RewardItem[] rewards)
        {
            if (rewards == null) return;
            foreach (var r in rewards)
            {
                if (r == null) continue;
                totals.TryGetValue(r.Kind, out var sum);
                totals[r.Kind] = sum + r.Amount;
            }
        }
    }
}
