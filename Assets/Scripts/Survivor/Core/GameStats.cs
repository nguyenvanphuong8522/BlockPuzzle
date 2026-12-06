using System;
using MessagePipe;
using R3;

namespace Survivor
{
    public sealed class GameStats : IDisposable
    {
        public float Elapsed { get; set; }
        public ReactiveProperty<int> Kills { get; } = new ReactiveProperty<int>(0);

        public int BossKills { get; set; } // set back by run resume
        public float RunSeconds { get; set; } // real run time: keeps going during boss fights (Boss Rush best time)

        readonly IDisposable subscription;

        public GameStats(ISubscriber<EnemyKilledEvent> killed)
        {
            subscription = killed.Subscribe(e =>
            {
                Kills.Value++;
                if (e.IsBoss) BossKills++;
            });
        }

        public void Dispose()
        {
            subscription.Dispose();
            Kills.Dispose();
        }
    }
}
