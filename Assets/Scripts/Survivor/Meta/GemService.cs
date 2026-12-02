using System;
using UnityEngine;

namespace Survivor
{
    // A currency saved in PlayerPrefs (gems, gold). Start value from HomeSettings.
    public abstract class CurrencyService
    {
        readonly string key;
        int value;

        public event Action Changed;

        protected CurrencyService(string key, int start)
        {
            this.key = key;
            value = PlayerPrefs.GetInt(key, start);
        }

        public int Current => value;

        public bool CanPay(int cost) => value >= cost;

        public bool TrySpend(int cost)
        {
            if (cost < 0 || value < cost) return false;
            value -= cost;
            Save();
            return true;
        }

        // Rewards / debug.
        public void Add(int amount)
        {
            value = Mathf.Max(0, value + amount);
            Save();
        }

        void Save()
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    // Gems: the premium currency (HomeSettings > Gem), spent on energy packs when energy runs out.
    // Not the XP gems dropped in a run (GemSystem).
    public sealed class GemService : CurrencyService
    {
        readonly HomeSettings settings;

        public GemService(HomeSettings settings) : base("gems.value", settings.StartGems) => this.settings = settings;

        // Energy pack: pays its gems and adds its energy (may go above the max). False = not enough gems.
        public bool TryBuyEnergy(EnergyService energy)
        {
            if (!TrySpend(settings.EnergyPackGems)) return false;
            energy.Add(settings.EnergyPackAmount);
            return true;
        }
    }

    // Gold: the common currency, earned at the end of every run (ChapterData > Thưởng cuối trận) and from chapter
    // rewards.
    public sealed class GoldService : CurrencyService
    {
        public GoldService(HomeSettings settings) : base("gold.value", settings.StartGold) { }
    }
}
