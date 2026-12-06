using System;
using R3;

namespace Survivor
{
    // Level and experience. How much experience each level needs: PlayerTuning, "Kinh nghiệm lên cấp".
    public sealed class PlayerProgress : IDisposable
    {
        readonly PlayerTuning tuning;

        public ReactiveProperty<int> Level { get; } = new ReactiveProperty<int>(1);
        public ReactiveProperty<int> Xp { get; } = new ReactiveProperty<int>(0);
        public ReactiveProperty<int> XpToNext { get; }

        // Level-ups waiting for the player to pick an upgrade.
        public int PendingLevelUps { get; set; }

        // Level-up choices already made this run (decides companion vs item screen, see UpgradeService).
        public int LevelUpsChosen { get; set; }

        // Chests picked up and waiting to be opened.
        public int PendingChests { get; set; }

        public PlayerProgress(PlayerTuning tuning)
        {
            this.tuning = tuning;
            XpToNext = new ReactiveProperty<int>(Required(1));
        }

        public void AddXp(int amount)
        {
            var xp = Xp.Value + amount;
            while (xp >= XpToNext.Value)
            {
                xp -= XpToNext.Value;
                Level.Value++;
                XpToNext.Value = Required(Level.Value);
                PendingLevelUps++;
            }
            Xp.Value = xp;
        }

        int Required(int level) => tuning.XpRequired(level);

        // Run resume (RunSaveService).
        public void Restore(int level, int xp, int pendingLevelUps, int levelUpsChosen, int pendingChests)
        {
            Level.Value = Math.Max(1, level);
            XpToNext.Value = Required(Level.Value);
            Xp.Value = Math.Max(0, xp);
            PendingLevelUps = Math.Max(0, pendingLevelUps);
            LevelUpsChosen = Math.Max(0, levelUpsChosen);
            PendingChests = Math.Max(0, pendingChests);
        }

        // Experience needed from now to gain `levels` more levels (fractions allowed: 2.5 = two levels and half of
        // the third). Used to cap the magnet.
        public int XpForLevels(float levels)
        {
            if (levels <= 0f) return 0;
            var need = (float)Math.Max(0, XpToNext.Value - Xp.Value); // finish the current level
            var left = levels - 1f;
            var level = Level.Value + 1;
            while (left > 0f)
            {
                var step = Math.Min(1f, left);
                need += Required(level) * step;
                left -= step;
                level++;
            }
            if (levels < 1f) need *= levels;
            return (int)Math.Ceiling(need);
        }

        public void Dispose()
        {
            Level.Dispose();
            Xp.Dispose();
            XpToNext.Dispose();
        }
    }
}
