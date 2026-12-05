using System;
using UnityEngine;

namespace Survivor
{
    // A currency kept in the player's save (gems, gold). Start value from HomeSettings (set when the save is created).
    // Every change goes through TrySpend / Add (nothing else writes PlayerSaveData.Gems / Gold), each with a reason:
    // the one place to hand over to UGS Economy / Cloud Code later (server-checked spends and grants).
    public abstract class CurrencyService
    {
        protected readonly SaveService save;
        readonly AnalyticsService analytics;

        public event Action Changed;

        // Every change: amount (+ gained, - spent) and why ("talent_node", "reward", "iap:gems_1"...).
        public event Action<int, string> Transaction;

        protected CurrencyService(SaveService save, AnalyticsService analytics)
        {
            this.save = save;
            this.analytics = analytics;
        }

        // Name in analytics events ("gem", "gold").
        protected abstract string Id { get; }

        // The field of PlayerSaveData holding this currency.
        protected abstract int Stored { get; set; }

        public int Current => Stored;

        public bool CanPay(int cost) => Stored >= cost;

        // Pays `cost`. False = not enough (nothing changes).
        public bool TrySpend(int cost, string reason = "spend")
        {
            if (cost < 0 || Stored < cost) return false;
            Apply(-cost, reason);
            return true;
        }

        // Rewards, purchases, debug.
        public void Add(int amount, string reason = "grant")
        {
            Apply(Mathf.Max(-Stored, amount), reason);
        }

        void Apply(int delta, string reason)
        {
            Stored += delta;
            save.Commit();
            if (delta != 0)
                analytics?.Event(delta > 0 ? "resource_earn" : "resource_spend").Add("currency", Id)
                    .Add("amount", Mathf.Abs(delta)).Add("reason", reason).Add("balance", Stored).Send();
            Transaction?.Invoke(delta, reason);
            Changed?.Invoke();
        }
    }

    // Gems: the premium currency (HomeSettings > Gem), spent on energy packs when energy runs out.
    // Not the XP gems dropped in a run (GemSystem).
    public sealed class GemService : CurrencyService
    {
        readonly HomeSettings settings;

        public GemService(HomeSettings settings, SaveService save, AnalyticsService analytics) : base(save, analytics) =>
            this.settings = settings;

        protected override string Id => "gem";

        protected override int Stored
        {
            get => save.Data.Gems;
            set => save.Data.Gems = value;
        }

        // Energy pack: pays its gems and adds its energy (may go above the max). False = not enough gems.
        public bool TryBuyEnergy(EnergyService energy)
        {
            if (!TrySpend(settings.EnergyPackGems, "energy_pack")) return false;
            energy.Add(settings.EnergyPackAmount, "energy_pack");
            return true;
        }
    }

    // Gold: the common currency, earned at the end of every run (ChapterData > Thưởng cuối trận) and from chapter
    // rewards.
    public sealed class GoldService : CurrencyService
    {
        public GoldService(SaveService save, AnalyticsService analytics) : base(save, analytics) { }

        protected override string Id => "gold";

        protected override int Stored
        {
            get => save.Data.Gold;
            set => save.Data.Gold = value;
        }
    }
}
