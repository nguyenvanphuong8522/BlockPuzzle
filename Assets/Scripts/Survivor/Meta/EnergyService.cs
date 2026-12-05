using System;
using UnityEngine;

namespace Survivor
{
    // Energy for runs (HomeSettings): Max 60, a run costs 5, +1 every Regen Seconds while below the max, counted
    // from real time so it also refills while the game is closed. Kept in the player's save (PlayerSaveData.Energy).
    public sealed class EnergyService
    {
        readonly HomeSettings settings;
        readonly SaveService save;
        readonly AnalyticsService analytics;

        public EnergyService(HomeSettings settings, SaveService save, AnalyticsService analytics)
        {
            this.settings = settings;
            this.save = save;
            this.analytics = analytics;
            Update();
        }

        static long Now => DateTime.UtcNow.Ticks;

        EnergySave State => save.Data.Energy;

        public int Max => settings.MaxEnergy;

        public int Current
        {
            get
            {
                Update();
                return State.Value;
            }
        }

        public bool IsFull => Current >= Max;

        // Seconds until the next +1 (0 when full).
        public float SecondsToNext
        {
            get
            {
                Update();
                if (State.Value >= Max) return 0f;
                var elapsed = (float)TimeSpan.FromTicks(Now - State.SinceTicks).TotalSeconds;
                return Mathf.Max(0f, settings.RegenSeconds - elapsed);
            }
        }

        public bool CanPay(int cost) => Current >= cost;

        public bool TryConsume(int cost, string reason = "run")
        {
            Update();
            var s = State;
            if (s.Value < cost) return false;
            if (s.Value >= Max) s.SinceTicks = Now; // the refill clock starts when it drops below the max
            s.Value -= cost;
            Log("resource_spend", cost, reason);
            save.Commit();
            return true;
        }

        // Debug / rewards: may go above the max (like gifts in other games); refilling waits until below it again.
        public void Add(int amount, string reason = "grant")
        {
            Update();
            State.Value = Mathf.Max(0, State.Value + amount);
            if (amount != 0) Log(amount > 0 ? "resource_earn" : "resource_spend", Mathf.Abs(amount), reason);
            save.Commit();
        }

        public void Refill()
        {
            State.Value = Mathf.Max(State.Value, Max);
            State.SinceTicks = Now;
            save.Commit();
        }

        void Log(string name, int amount, string reason) =>
            analytics?.Event(name).Add("currency", "energy").Add("amount", amount).Add("reason", reason)
                .Add("balance", State.Value).Send();

        // Adds the energy earned since the last +1. Only writes the save when energy was gained.
        void Update()
        {
            var s = State;
            if (s.Value >= Max)
            {
                s.SinceTicks = Now; // in memory only: saved with the next real change
                return;
            }
            var step = TimeSpan.FromSeconds(Mathf.Max(1f, settings.RegenSeconds)).Ticks;
            var gained = (Now - s.SinceTicks) / step;
            if (gained <= 0) return;
            s.Value = (int)Math.Min(Max, s.Value + gained);
            s.SinceTicks = s.Value >= Max ? Now : s.SinceTicks + gained * step;
            save.Commit();
        }
    }
}
