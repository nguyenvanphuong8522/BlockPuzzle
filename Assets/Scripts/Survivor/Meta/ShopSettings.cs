using System;
using UnityEngine;

namespace Survivor
{
    // A gem pack sold for real money (Home > Cửa hàng > Ngọc). The store is behind IStorePurchaser.
    [Serializable]
    public sealed class GemPack
    {
        [Tooltip("Saves whether the first purchase was made (player save: ShopSave.BoughtPacks). Never change it once released.")]
        public string Id = "gems_1";
        [Tooltip("Gems the pack gives.")]
        [Min(1)] public int Gems = 80;
        [Tooltip("First purchase of this pack gives double gems (the orange badge).")]
        public bool FirstBuyDouble = true;
        [Tooltip("Price shown on the card until the store gives a localized one, e.g. \"0.99 $\".")]
        public string Price = "0.99 $";
        [Tooltip("Product id in the app stores (Unity IAP later).")]
        public string ProductId = "com.palrush.gems_1";
        [Tooltip("Localization key of the pack name (Localization.csv).")]
        public string NameKey = "shop.gems.1";
    }

    // Gold from patrol income: the player's current patrol gold rate (PatrolService) x Hours, for gems or free.
    [Serializable]
    public sealed class GoldOffer
    {
        [Tooltip("Saves the last claim time (player save: ShopSave.OfferClaims). Never change it once released.")]
        public string Id = "gold_2h";
        [Tooltip("Hours of patrol income this offer pays at once.")]
        [Min(0.1f)] public float Hours = 2f;
        [Tooltip("Gems it costs. 0 = free.")]
        [Min(0)] public int GemCost;
        [Tooltip("Hours before it can be taken again (0 = any time). The free offer uses this as its daily limit.")]
        [Min(0f)] public float CooldownHours = 24f;
    }

    // Home > Cửa hàng: Assets/Resources/ShopSettings.asset (live-tunable). Card pictures are on the ShopPage prefab
    // (not here: a Resources asset would pull the UI atlas into the build twice).
    [CreateAssetMenu(menuName = "Survivor/Shop Settings", fileName = "ShopSettings")]
    public sealed class ShopSettings : ScriptableObject
    {
        [Header("Ngọc (tiền thật)")]
        public GemPack[] GemPacks =
        {
            Pack(1, 80, "0.99 $"),
            Pack(2, 500, "4.99 $"),
            Pack(3, 1200, "9.99 $"),
            Pack(4, 2500, "19.99 $"),
            Pack(5, 6500, "49.99 $"),
            Pack(6, 14000, "99.99 $"),
        };

        [Header("Vàng (thu nhập tuần tra)")]
        public GoldOffer[] GoldOffers =
        {
            new GoldOffer { Id = "gold_2h", Hours = 2f, GemCost = 0, CooldownHours = 24f },
            new GoldOffer { Id = "gold_6h", Hours = 6f, GemCost = 90, CooldownHours = 0f },
            new GoldOffer { Id = "gold_24h", Hours = 24f, GemCost = 288, CooldownHours = 0f },
        };

        static GemPack Pack(int n, int gems, string price) => new GemPack
        {
            Id = "gems_" + n, Gems = gems, Price = price, ProductId = "com.palrush.gems_" + n, NameKey = "shop.gems." + n,
        };

        public static ShopSettings LoadOrDefault()
        {
            var settings = Resources.Load<ShopSettings>("ShopSettings");
            return settings != null ? settings : CreateInstance<ShopSettings>();
        }
    }
}
