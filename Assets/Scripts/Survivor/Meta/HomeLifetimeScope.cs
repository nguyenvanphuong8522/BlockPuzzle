using MessagePipe;
using VContainer;
using VContainer.Unity;

namespace Survivor
{
    // Composition root of Home.unity (the start scene): only what the Home screen needs - sound, energy, chapters,
    // the Home / Settings popups. The run's systems live in Main.unity (GameLifetimeScope), loaded on Play.
    public class HomeLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            var options = builder.RegisterMessagePipe();
            builder.RegisterMessageBroker<EnemyKilledEvent>(options); // AudioService listens for it (never sent here)

            builder.RegisterInstance(AudioCatalog.LoadOrEmpty());
            builder.Register<AudioService>(Lifetime.Singleton);
            builder.RegisterInstance(HomeSettings.LoadOrDefault());
            builder.RegisterInstance(PlayerTuning.LoadOrDefault()); // hero stats on the Home hero page
            builder.Register<ChapterService>(Lifetime.Singleton);
            builder.Register<EnergyService>(Lifetime.Singleton);
            builder.Register<GemService>(Lifetime.Singleton);
            builder.Register<GoldService>(Lifetime.Singleton);
            builder.Register<PlayerProfileService>(Lifetime.Singleton);
            builder.RegisterInstance(TalentSettings.LoadOrDefault());
            builder.Register<TalentService>(Lifetime.Singleton); // Home > Cường hóa
            builder.Register<RewardService>(Lifetime.Singleton);
            builder.Register<ChapterRewardService>(Lifetime.Singleton);
            builder.Register<PatrolService>(Lifetime.Singleton);
            builder.RegisterInstance(PopupCatalog.LoadOrEmpty());
            builder.Register<PopupController>(Lifetime.Singleton);
            builder.RegisterEntryPoint<HomeController>();
        }
    }
}
