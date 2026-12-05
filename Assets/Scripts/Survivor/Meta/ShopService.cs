using System;
using UnityEngine;

namespace Survivor
{
    // Home > Cửa hàng rules (ShopSettings): gem packs bought through IStorePurchaser (first purchase of a pack x2),
    // and gold offers that pay patrol income at once (patrol gold rate of the current chapter x hours), free or for
    // gems, with a cooldown. Kept in the player's save (PlayerSaveData.Shop): pack Ids bought once, and the UTC time
    // of each offer's last claim.
    public sealed class ShopService
    {
        public enum GoldResult { Ok, NotEnoughGems, Cooldown, NoIncome }

        readonly ShopSettings settings;
        readonly GemService gems;
        readonly RewardService rewards;
        readonly PatrolService patrol;
        readonly IStorePurchaser store;
        readonly SaveService save;
        readonly AnalyticsService analytics;
        bool buying;

        public event Action Changed;

        public ShopService(ShopSettings settings, GemService gems, RewardService rewards, PatrolService patrol,
            IStorePurchaser store, SaveService save, AnalyticsService analytics)
        {
            this.analytics = analytics;
            this.save = save;
            this.settings = settings;
            this.gems = gems;
            this.rewards = rewards;
            this.patrol = patrol;
            this.store = store;
        }

        public ShopSettings Settings => settings;
        public int PackCount => settings.GemPacks?.Length ?? 0;
        public int OfferCount => settings.GoldOffers?.Length ?? 0;
        public GemPack Pack(int i) => settings.GemPacks[i];
        public GoldOffer Offer(int i) => settings.GoldOffers[i];

        // A store purchase is waiting for its answer.
        public bool IsBuying => buying;

        // ---- Gem packs ----

        public bool IsFirstBuy(GemPack p) => p.FirstBuyDouble && !save.Data.Shop.BoughtPacks.Contains(p.Id);

        // Gems the next purchase gives (x2 the first time).
        public int GemsFor(GemPack p) => p.Gems * (IsFirstBuy(p) ? 2 : 1);

        public string PriceOf(GemPack p) => store.PriceOf(p.ProductId) ?? p.Price;

        // Asks the store; done(gems given) - 0 = failed or cancelled.
        public void BuyPack(int index, Action<int> done)
        {
            if (buying || index < 0 || index >= PackCount)
            {
                done?.Invoke(0);
                return;
            }
            var pack = Pack(index);
            buying = true;
            store.Purchase(pack.ProductId, ok =>
            {
                buying = false;
                var amount = 0;
                if (ok)
                {
                    amount = GemsFor(pack);
                    if (!save.Data.Shop.BoughtPacks.Contains(pack.Id)) save.Data.Shop.BoughtPacks.Add(pack.Id);
                    gems.Add(amount, "iap:" + pack.Id); // commits the save
                }
                analytics?.Event(ok ? "iap_purchase" : "iap_fail").Add("pack", pack.Id).Add("product", pack.ProductId)
                    .Add("price", PriceOf(pack)).Add("gems", amount).Send();
                Changed?.Invoke();
                done?.Invoke(amount);
            });
        }

        // ---- Gold offers ----

        // Gold per hour of patrol income (current chapter).
        public float GoldPerHour
        {
            get
            {
                var sum = 0f;
                var rates = patrol.Rates();
                foreach (var r in rates)
                    if (r.Kind == RewardKind.Gold) sum += r.Amount;
                return sum;
            }
        }

        public int GoldFor(GoldOffer o) => Mathf.FloorToInt(GoldPerHour * o.Hours + 0.0001f);

        // Seconds before the offer can be taken again (0 = now).
        public float CooldownLeft(GoldOffer o)
        {
            if (o.CooldownHours <= 0f) return 0f;
            var claim = save.Data.Shop.FindClaim(o.Id);
            if (claim == null) return 0f;
            var passed = TimeSpan.FromTicks(DateTime.UtcNow.Ticks - claim.Ticks).TotalSeconds;
            if (passed < 0) return 0f; // clock went back: allow it
            return Mathf.Max(0f, (float)(o.CooldownHours * 3600.0 - passed));
        }

        // A free offer is ready (red dot on the Shop tab).
        public bool AnyFreeReady
        {
            get
            {
                for (var i = 0; i < OfferCount; i++)
                    if (Offer(i).GemCost <= 0 && CooldownLeft(Offer(i)) <= 0f) return true;
                return false;
            }
        }

        // Pays the gems (if any), gives the gold, starts the cooldown.
        public GoldResult BuyGold(int index, out int gold)
        {
            gold = 0;
            if (index < 0 || index >= OfferCount) return GoldResult.NoIncome;
            var offer = Offer(index);
            if (CooldownLeft(offer) > 0f) return GoldResult.Cooldown;
            gold = GoldFor(offer);
            if (gold <= 0) return GoldResult.NoIncome;
            if (offer.GemCost > 0 && !gems.TrySpend(offer.GemCost, "gold_offer:" + offer.Id)) return GoldResult.NotEnoughGems;
            if (offer.CooldownHours > 0f)
            {
                var claim = save.Data.Shop.FindClaim(offer.Id);
                if (claim == null) save.Data.Shop.OfferClaims.Add(claim = new OfferClaim { Id = offer.Id });
                claim.Ticks = DateTime.UtcNow.Ticks;
                save.Commit();
            }
            rewards.Grant(new RewardItem(RewardKind.Gold, gold), "gold_offer");
            Changed?.Invoke();
            return GoldResult.Ok;
        }

        // Debug / tests: forget every purchase and claim.
        public void ResetAll()
        {
            save.Data.Shop.BoughtPacks.Clear();
            save.Data.Shop.OfferClaims.Clear();
            save.Commit();
            Changed?.Invoke();
        }
    }
}
