using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace Survivor
{
    // Runs the game loop in a fixed, explicit order every frame (no per-enemy Update calls).
    public sealed class GameController : IStartable, ITickable, ILateTickable
    {
        enum State { Loading, Playing, Dying, Choosing, Paused, DebugPaused, Ended }

        readonly GameConfig config;
        readonly InputService input;
        readonly Player player;
        readonly EnemySystem enemies;
        readonly EnemySpawner spawner;
        readonly ProjectileSystem projectiles;
        readonly GemSystem gems;
        readonly PickupSystem pickups;
        readonly EffectSystem effects;
        readonly DamageNumberSystem damageNumbers;
        readonly BloodSystem blood;
        readonly ChapterService chapters;   // the chapter being played (picked on the Home screen)
        readonly EnergyService energy;
        readonly RewardService rewards;
        readonly ChallengeService challenges; // Boss Rush: set when this run is a challenge (Home > Thử thách)
        readonly HomeSettings home;      // scene change timing (Chuyển cảnh)
        readonly AnalyticsService analytics; // run_start / run_end (Analytics/AnalyticsEvents.md)
        ScreenFader fader;
        bool leaving;                     // going back to Home / restarting: the scene is about to reload
        readonly FloatingTextSystem floatingText;
        readonly BossSkillSystem bossSkills;
        readonly EnemyBulletSystem enemyBullets;
        readonly PoisonPoolSystem poison;
        readonly EliteSystem elites;
        readonly TimelineSystem timeline;
        readonly SpawnTelegraphSystem telegraph; // on-screen spawns: blinking red X, then the enemy
        readonly BossRoster bossRoster;
        readonly PlayerTuning tuning;
        readonly WeaponSystem weapons;
        readonly CompanionSystem companions;
        readonly BoomerangSystem boomerangs;
        readonly UpgradeService upgrades;
        readonly PlayerProgress progress;
        readonly GameStats stats;
        readonly HudView hud;
        readonly DebugPanel debugPanel;
        readonly PopupController popups;
        readonly DebugSettings debug;
        readonly InstancedRenderer renderer;
        readonly AudioService audio;
        readonly DecorationSystem decorations;
        readonly SpriteCatalog sprites;
        readonly CameraShake shake;
        readonly HapticsService haptics;
        readonly BossArenaSystem arena;
        readonly MapArea map;

        State state;
        State pausedFrom;               // Playing or Dying: what Resume goes back to
        float deathTimer;               // seconds since the hero died (scaled, so it stops while paused)
        bool choosingForChest;
        ChoiceKind choiceKind;
        int selectedCard;
        float menuOpenedAt;             // ignore stick / buttons briefly after a menu opens, so a held input does not pick by accident
        const float MenuInputDelay = 0.35f;
        List<UpgradeOption> options;
        Camera camera;
        public const int TargetFps = 60;
        float fpsTimer;
        int fpsFrames;
        float simulationMs;
        float renderMs;

        public float SimulationMs => simulationMs;
        public float RenderMs => renderMs;

        public bool IsChoosing => state == State.Choosing;
        public bool IsEnded => state == State.Ended;
        public bool IsDying => state == State.Dying;

        public GameController(GameConfig config, InputService input, Player player, EnemySystem enemies,
            EnemySpawner spawner, ProjectileSystem projectiles, GemSystem gems, PickupSystem pickups,
            EffectSystem effects, DamageNumberSystem damageNumbers, WeaponSystem weapons, CompanionSystem companions,
            BoomerangSystem boomerangs, UpgradeService upgrades,
            PlayerProgress progress, GameStats stats, HudView hud, DebugPanel debugPanel, PopupController popups, DebugSettings debug,
            InstancedRenderer renderer, AudioService audio, DecorationSystem decorations, SpriteCatalog sprites, CameraShake shake, HapticsService haptics,
            BossArenaSystem arena, FloatingTextSystem floatingText, BossSkillSystem bossSkills,
            EnemyBulletSystem enemyBullets, PoisonPoolSystem poison, EliteSystem elites, TimelineSystem timeline, BossRoster bossRoster, PlayerTuning tuning, BloodSystem blood,
            ChapterService chapters, EnergyService energy, HomeSettings home, RewardService rewards, MapArea map,
            ChallengeService challenges, SpawnTelegraphSystem telegraph, AnalyticsService analytics)
        {
            this.analytics = analytics;
            this.telegraph = telegraph;
            this.challenges = challenges;
            this.map = map;
            this.arena = arena;
            this.floatingText = floatingText;
            this.bossSkills = bossSkills;
            this.enemyBullets = enemyBullets;
            this.poison = poison;
            this.elites = elites;
            this.timeline = timeline;
            this.bossRoster = bossRoster;
            this.tuning = tuning;
            this.config = config;
            this.input = input;
            this.player = player;
            this.enemies = enemies;
            this.spawner = spawner;
            this.projectiles = projectiles;
            this.gems = gems;
            this.pickups = pickups;
            this.effects = effects;
            this.damageNumbers = damageNumbers;
            this.blood = blood;
            this.chapters = chapters;
            this.energy = energy;
            this.rewards = rewards;
            this.home = home;
            this.weapons = weapons;
            this.companions = companions;
            this.boomerangs = boomerangs;
            this.upgrades = upgrades;
            this.progress = progress;
            this.stats = stats;
            this.hud = hud;
            this.debugPanel = debugPanel;
            this.popups = popups;
            this.debug = debug;
            this.renderer = renderer;
            this.audio = audio;
            this.decorations = decorations;
            this.sprites = sprites;
            this.shake = shake;
            this.haptics = haptics;
        }

        // First-time tutorials: signals at the start of a run, on the first move and on the first level-up.
        TutorialService tutorial;
        bool movedSignalled;

        [VContainer.Inject]
        public void ConstructTutorial(TutorialService tutorialService) => tutorial = tutorialService;

        // Crowd zoom: the camera eases out when many enemies are around the hero (PlayerTuning > Camera).
        CameraZoom zoom;

        [VContainer.Inject]
        public void ConstructZoom(CameraZoom cameraZoom) => zoom = cameraZoom;

        GemService gemWallet;
        AdService ads;
        int revivesUsed;      // this run (PlayerTuning "Hồi sinh": Max Revives Per Run)
        bool reviveOffered;   // the revive popup was shown for this death

        [VContainer.Inject]
        public void ConstructRevive(GemService gemService, AdService adService)
        {
            gemWallet = gemService;
            ads = adService;
        }

        public void Start()
        {
            // Lock to 60 FPS everywhere. VSync must be off: while it is on, Unity ignores targetFrameRate and follows the
            // monitor (75/120/144 Hz...), so the frame rate jumps above 60 and back down.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFps;
            Time.timeScale = debug.GameSpeed;
            camera = Camera.main;
            camera.orthographic = true;
            camera.orthographicSize = config.CameraSizeFor(camera.aspect);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.1f, 0.08f);

            var chapter = chapters.Current; // its own ground (ChapterData > Bối cảnh), else the beach sand
            if (chapter != null && chapter.GroundTile != null) renderer.SetGroundTexture(chapter.GroundTile, chapter.GroundTileSize);
            else renderer.SetGroundTexture(sprites.GroundTile, sprites.GroundTileSize);
            debugPanel.Build();
            hud.PauseClicked += Pause;
            debugPanel.Toggled += OnDebugToggled;
            // The run's popups only (Home / Settings belong to Home.unity).
            LoadingScreen.Track("popups", popups.PreloadAsync(name => name != nameof(HomePopup) && name != nameof(SettingsPopup)));
            audio.PlayMusic();

            // Scene change curtain: it covered the screen while this scene loaded; fade it out.
            fader = ScreenFader.Get(home.TransitionColor);
            fader.Reveal(home.TransitionReveal);
            BeginRun(); // this scene is only loaded to play (Home.unity paid the energy and picked the chapter)
            LoadingScreen.Complete(LoadingScreen.RunStep); // the loading screen (Play / Restart) may go once popups are in
        }

        void BeginRun()
        {
            upgrades.GiveStartingWeapon();
            lifecycle = RunLifecycleHook.Create(SaveRunNow); // app backgrounded / quitting: save the run first
            var resumed = runSave.Restore(); // Home said "continue": everything comes from the snapshot
            if (resumed != null)
            {
                if (resumed.Choosing && resumed.ChoiceIds.Count > 0)
                {
                    resumeChoiceIds = new List<string>(resumed.ChoiceIds); // the same cards come back
                    resumeChoiceForChest = resumed.ChoosingForChest;
                }
                state = State.Playing;
                // Not straight into the action: the card screen that was open, else the pause menu. Both before the
                // first frame is simulated, so nothing moves or hits in between.
                if (resumeChoiceIds != null) OpenChoice(resumeChoiceForChest);
                else Pause();
                return;
            }
            runSave.Clear(); // a new run: any older unfinished one is gone
            upgrades.GiveStartingCompanions(); // "Đệ tử khởi đầu" in PlayerTuning
            if (challenges.Active != null) progress.PendingLevelUps += challenges.Active.StartLevelUps; // Boss Rush head start
            state = State.Playing;
            tutorial?.Signal(TutorialSignals.RunStarted);
            analytics.Event("run_start").Add("chapter", RunChapter).Send();
        }

        // ---- Unfinished run snapshot (RunSaveService) ----

        RunSaveService runSave;
        RunLifecycleHook lifecycle;
        float autoSaveAt;
        List<string> resumeChoiceIds; // cards of the screen that was open when the resumed run was saved
        bool resumeChoiceForChest;

        [VContainer.Inject]
        public void ConstructRunSave(RunSaveService service) => runSave = service;

        // Saves the run if it can be continued: playing, choosing a card or paused. Not while dying, after the end or
        // while leaving (those clear the snapshot instead).
        void SaveRunNow()
        {
            if (leaving || runSave == null) return;
            if (state != State.Playing && state != State.Choosing && state != State.Paused && state != State.DebugPaused) return;
            if (state == State.Paused && pausedFrom != State.Playing) return;
            List<string> ids = null;
            if (state == State.Choosing && options != null)
            {
                ids = new List<string>(options.Count);
                foreach (var o in options) ids.Add(o.Id);
            }
            runSave.Save(ids, choosingForChest);
            autoSaveAt = Time.unscaledTime + RunSaveService.AutoSaveInterval;
        }

        // The run is over: nothing to continue.
        void ClearRunSave()
        {
            runSave?.Clear();
            if (lifecycle != null) lifecycle.Leaving -= SaveRunNow;
        }

        // Back to the Home screen (the run is thrown away): cover the screen, then load Home.unity.
        void GoHome()
        {
            if (leaving) return;
            leaving = true;
            ClearRunSave(); // quit to Home: the run is given up
            fader.Cover(home.TransitionCover, () => SceneFlow.LoadHome(home));
        }

        // Pause menu "Quit": asks first.
        void AskQuit()
        {
            popups.Show<ConfirmPopup>(new ConfirmData { Message = Loc.Get("confirm.quit"), OnYes = GoHome });
            menuOpenedAt = Time.unscaledTime;
        }

        public void Tick()
        {
            if (LoadingScreen.Covering) return; // Play / Restart loading screen still up: the run starts when it goes
            if (input.DebugTogglePressed) debugPanel.Toggle(); // OnDebugToggled pauses / resumes
            if (debug.ToolsAvailable && input.WasPressed(Key.F4)) gems.SpawnTestRing(20); // test the gem pickup animation
            if (Time.unscaledTime >= autoSaveAt && state != State.Loading) SaveRunNow(); // every few seconds

            // Holding RT on a gamepad speeds the run up (times the normal / x2-button speed); menus run at normal speed.
            var hold = state == State.Playing && input.FastForwardHeld ? tuning.HoldFastSpeed : 1f;
            Time.timeScale = debug.GameSpeed * hold * EditorTimeScale.Multiplier; // x Editor toolbar slider (1 in builds)

            switch (state)
            {
                case State.Choosing:
                    HandleChoiceInput();
                    return;
                case State.DebugPaused:
                    if (input.PausePressed) debugPanel.Toggle(); // Esc / Start also closes the debug panel
                    else debugPanel.HandleNavigation(input.NavigateVertical(), input.NavigateHorizontal(), input.SubmitPressed,
                        input.CancelPressed); // gamepad / keyboard: move, press, change values, B closes
                    return;
                case State.Paused:
                    if (popups.IsOpen<ConfirmPopup>()) // "Quit to Home?" on top: Submit = yes, Esc / B = no
                    {
                        if (MenuReady) popups.Get<ConfirmPopup>().HandleInput(input.SubmitPressed, input.PausePressed || input.CancelPressed);
                    }
                    else if (popups.IsOpen<DpsPopup>()) // DPS table on top: Submit / Esc / B = back to the pause menu
                    {
                        if (MenuReady) popups.Get<DpsPopup>().HandleInput(input.SubmitPressed, input.PausePressed || input.CancelPressed);
                    }
                    else if (input.PausePressed || input.CancelPressed) // the options first, then the menu itself
                    {
                        if (popups.Get<PausePopup>() is not { } menu || !menu.CloseOptions()) Resume();
                    }
                    else popups.Get<PausePopup>()?.HandleNavigation(input.NavigateVertical(), input.NavigateHorizontal(), input.SubmitPressed);
                    return;
                case State.Ended:
                    if (input.WasPressed(Key.R) || (MenuReady && input.SubmitPressed)) GoHome();
                    return;
                case State.Dying:
                    TickDying();
                    return;
            }

            if (input.PausePressed)
            {
                Pause();
                return;
            }
            if (tutorial != null)
            {
                if (tutorial.HoldsGame) return; // a tutorial step that stops the run is on screen
                if (!movedSignalled && input.Move.sqrMagnitude > 0.04f)
                {
                    movedSignalled = true;
                    tutorial.Signal(TutorialSignals.PlayerMoved);
                }
            }

            var start = Time.realtimeSinceStartup;
            // Cap the step after a hitch (scaled, so the x2 / x4 debug speed still works).
            var dt = Mathf.Min(Time.deltaTime, Mathf.Max(1f, Time.timeScale) / 20f);
            if (enemies.BossIndex < 0) stats.Elapsed += dt; // the clock stops during a boss fight
            stats.RunSeconds += dt;

            player.Tick(input.Move, dt);
            spawner.Tick(dt);
            elites.Tick(dt);         // elite enemies: big tough copies now and then
            timeline.Tick(dt);       // scripted moments (SpawnTimeline.asset): circles, walls, groups at set seconds
            telegraph.Tick(dt);      // on-screen spawns whose red X has finished blinking
            enemies.Tick(dt);
            bossSkills.Tick(dt);     // boss dash / bullet burst (before the arena, so the wall stops a dash)
            enemyBullets.Tick(dt);   // ranged enemies (ink squid): windup, shots, blobs hitting the hero
            arena.Tick(dt);          // boss arena: wall, keeps hero and boss inside
            weapons.Tick(dt);
            companions.Tick(dt);
            boomerangs.Tick(dt);
            projectiles.Tick(dt);
            enemies.RemoveDead(); // publishes EnemyKilledEvent -> gems / drops spawn, kill counter goes up
            poison.Tick(dt);         // poison pools left by poison spiders: hurt the hero standing in them
            gems.Tick(dt);
            pickups.Tick(dt);
            effects.Tick(dt);
            blood.Tick(dt);
            damageNumbers.Tick(dt);
            floatingText.Tick(dt);
            simulationMs = (Time.realtimeSinceStartup - start) * 1000f;

            hud.SetTime(stats.Elapsed);

            if (player.IsDead) BeginDying();
            else if (stats.Elapsed >= chapters.Current.SurviveSeconds && !BossPending()) End(true);
            else if (progress.PendingChests > 0) OpenChoice(forChest: true);
            else if (progress.PendingLevelUps > 0) OpenChoice(forChest: false);
        }

        // HP reached 0: the hero plays its death animation (PlayerTuning "Hero chết"), then Game Over shows after a delay.
        // From here no input moves the hero (the joystick is switched off, Player.Tick is no longer called).
        void BeginDying()
        {
            state = State.Dying;
            ClearRunSave(); // the hero is dead: no coming back by restarting the app
            deathTimer = 0f;
            reviveOffered = false;
            haptics.Stop();
            input.Joystick = Vector2.zero;
            hud.LockJoystick();
            audio.StopMusic();
        }

        // While dying, the world goes on around the body, but nothing new happens to the hero: no spawns, no new
        // weapon or companion attacks (shots already flying finish), no gem / pickup collection (so no level-up or
        // chest), the clock stops. Enemies still move and may die from shots in flight; Player.TryHurt / Heal ignore
        // a dead hero, so nothing can hit or revive it. The pause button still works and Resume comes back here.
        void TickDying()
        {
            // The revive popup is up: the world waits for the answer (Submit = gems, Esc / B = give up).
            if (popups.IsOpen<RevivePopup>())
            {
                if (MenuReady) popups.Get<RevivePopup>().HandleInput(input.SubmitPressed, input.CancelPressed || input.PausePressed);
                return;
            }
            if (input.PausePressed)
            {
                Pause();
                return;
            }
            var dt = Mathf.Min(Time.deltaTime, Mathf.Max(1f, Time.timeScale) / 20f);
            player.TickDeath(dt);
            enemies.Tick(dt);
            bossSkills.Tick(dt);
            enemyBullets.Tick(dt);
            arena.Tick(dt);
            boomerangs.Tick(dt);
            projectiles.Tick(dt);
            enemies.RemoveDead();
            poison.Tick(dt);
            effects.Tick(dt);
            blood.Tick(dt);
            damageNumbers.Tick(dt);
            floatingText.Tick(dt);

            deathTimer += dt;
            if (!reviveOffered && CanRevive() && deathTimer >= tuning.DeathDuration)
            {
                reviveOffered = true;
                OfferRevive();
                return;
            }
            if (!reviveOffered && deathTimer >= tuning.DeathDuration + tuning.GameOverDelay) End(false);
        }

        bool CanRevive() => tuning.ReviveEnabled && revivesUsed < tuning.MaxRevivesPerRun && gemWallet != null;

        // After the death animation: revive for gems, for a rewarded ad (AdService), or give up (Game Over).
        void OfferRevive()
        {
            menuOpenedAt = Time.unscaledTime;
            hud.ReleaseJoystick();
            ShowRevive(new ReviveData
            {
                GemCost = tuning.ReviveGemCost,
                Gems = () => gemWallet.Current,
                AdAvailable = tuning.ReviveByAd && ads != null && ads.IsRewardedReady("revive"),
                OnGem = () =>
                {
                    if (!gemWallet.TrySpend(tuning.ReviveGemCost, "revive")) return false;
                    Revive("gem");
                    return true;
                },
                OnAd = done => ads.ShowRewarded("revive", watched =>
                {
                    if (watched && state == State.Dying) Revive("ad");
                    done(watched);
                }),
                AdRemaining = () => ads != null ? ads.Remaining : 0f,
                OnGiveUp = () => End(false),
            });
        }

        // No revive prefab in PopupCatalog (menu "Survivor/Add revive popup" not run yet): straight to Game Over.
        async void ShowRevive(ReviveData data)
        {
            var popup = await popups.ShowAsync<RevivePopup>(data);
            if (popup == null && state == State.Dying) End(false);
        }

        void Revive(string how)
        {
            if (state != State.Dying) return;
            revivesUsed++;
            UnityEngine.Debug.Log($"[Run] Revived ({how}), {revivesUsed}/{tuning.MaxRevivesPerRun} this run.");
            player.Revive(tuning.ReviveHpFraction, tuning.ReviveInvulnerableSeconds);
            enemies.PushAway(player.Position, tuning.RevivePushRadius, tuning.RevivePushSpeed);
            if (tuning.RevivePushRadius > 0f) enemyBullets.Clear();
            hud.UnlockJoystick();
            audio.PlayMusic();
            state = State.Playing;
        }

        public void LateTick()
        {
            if (state == State.Loading) return; // not started yet
            var start = Time.realtimeSinceStartup;
            haptics.Update();
            zoom?.Tick(Time.deltaTime); // before the view: HalfView / camera size use the zoomed width
            var offset = shake.Tick(Time.unscaledDeltaTime);
            var view = map.CameraCenter(player.Position); // follows the hero, not past the map walls
            camera.transform.position = new Vector3(view.x + offset.x, view.y + offset.y, -10f);
            camera.orthographicSize = config.CameraSizeFor(camera.aspect); // follows window resizes
            renderer.SetView(camera);

            var look = chapters.Current;
            if (look != null && look.OwnGroundLook) renderer.SetGroundLook(look.GroundTint, look.GroundSaturation);
            else renderer.SetGroundLook(tuning.GroundTint, tuning.GroundSaturation);
            renderer.DrawGround(camera);
            decorations.Draw(renderer, camera);
            map.Draw(renderer, view); // dark ground beyond the walls + wall lines
            poison.Draw(renderer);   // on the ground, under gems and enemies
            telegraph.Draw(renderer); // red X where an enemy is about to appear (ground)
            gems.Draw(renderer);
            pickups.Draw(renderer);
            enemies.Draw(renderer);
            arena.Draw(renderer);
            bossSkills.Draw(renderer);
            enemyBullets.Draw(renderer);
            elites.Draw(renderer);
            projectiles.Draw(renderer);
            weapons.Draw(renderer);
            companions.Draw(renderer);
            boomerangs.Draw(renderer);
            player.Draw(renderer);
            blood.Draw(renderer);
            effects.Draw(renderer);
            damageNumbers.Draw(renderer);
            renderer.Flush();
            floatingText.Draw(camera);
            renderMs = (Time.realtimeSinceStartup - start) * 1000f;

            bossRoster.SetAlive(enemies.BossIndex >= 0 ? enemies.TypeOf(enemies.BossIndex) : -1);
            hud.SetBoss(enemies.BossName, enemies.BossIndex >= 0 ? enemies.BossHpRatio : -1f);
            // Countdown to the next boss under the XP bar (+ warning banner), hidden during the fight.
            var nextBoss = spawner.NextBossTime;
            hud.SetBossCountdown(enemies.BossIndex >= 0 || nextBoss < 0f ? -1f : nextBoss - stats.Elapsed);
            hud.SetSwarmWarning(timeline.WarningActive, timeline.WarningDirection, timeline.WarningProgress);
            UpdateDebugText();
        }

        // Level-ups and chests use the same card screen.
        void OpenChoice(bool forChest)
        {
            state = State.Choosing;
            choosingForChest = forChest;
            // Level-ups alternate between companions and items (every Nth one, PlayerTuning "Lên cấp: đệ tử / đồ").
            var levelUpNumber = progress.LevelUpsChosen + 1;
            var items = !forChest && upgrades.IsItemLevelUp(levelUpNumber);
            options = resumeChoiceIds != null && resumeChoiceForChest == forChest ? upgrades.Rebuild(resumeChoiceIds) : null; // resumed run: same cards
            resumeChoiceIds = null;
            if (options != null && !forChest) items = options.Count > 0 && options[0].Id.StartsWith("item:");
            options ??= forChest ? upgrades.Roll(3) : upgrades.RollLevelUp(levelUpNumber, 3);
            if (!forChest) audio.Play(Sfx.LevelUp, 1f, 0f);
            hud.ReleaseJoystick();
            popups.Show<LevelUpPopup>(new LevelUpData
            {
                Title = Loc.Get(forChest ? "levelup.title_chest" : items ? "levelup.title_items" : "levelup.title_companions"),
                Kind = choiceKind = forChest ? ChoiceKind.Chest : items ? ChoiceKind.Item : ChoiceKind.Companion,
                Options = options, OnPick = ChooseUpgrade,
                OwnedCompanions = upgrades.OwnedCompanions(), OwnedItems = upgrades.OwnedItems()
            });
            if (!forChest) tutorial?.Signal(TutorialSignals.LevelUpShown);
            selectedCard = 0;
            menuOpenedAt = Time.unscaledTime;
        }

        // The game loop simply stops ticking while paused (music keeps playing, quieter settings apply live).
        public void Pause()
        {
            if (state != State.Playing && state != State.Dying) return;
            pausedFrom = state;
            state = State.Paused;
            haptics.Stop();
            input.Joystick = Vector2.zero;
            hud.ReleaseJoystick();
            popups.Show<PausePopup>(new PauseData
            {
                OnResume = Resume, OnQuit = AskQuit, OwnedCompanions = upgrades.OwnedCompanions(), OwnedItems = upgrades.OwnedItems(),
                Hp = player.Hp.Value, MaxHp = player.Stats.MaxHp, Kills = stats.Kills.Value, Seconds = stats.Elapsed
            });
            SaveRunNow(); // paused: a good moment to keep the run
        }

        // The game stops while the debug panel is open, so you can change settings calmly.
        // Opened on top of another menu (level-up, pause, result), it leaves that menu in charge.
        void OnDebugToggled(bool open)
        {
            if (open && state == State.Playing)
            {
                state = State.DebugPaused;
                input.Joystick = Vector2.zero;
                hud.ReleaseJoystick();
                haptics.Stop();
            }
            else if (!open && state == State.DebugPaused)
            {
                state = State.Playing;
            }
        }

        public void Resume()
        {
            if (state != State.Paused) return;
            popups.Dismiss<PausePopup>();
            state = pausedFrom;
        }

        bool MenuReady => Time.unscaledTime - menuOpenedAt > MenuInputDelay;

        // Keys 1/2/3 pick directly; stick / d-pad / arrows move the highlight and Submit (gamepad A, Enter) confirms.
        void HandleChoiceInput()
        {
            // The fusion window is over the cards: any of these keys only closes it.
            if (popups.Get<LevelUpPopup>() is { DetailOpen: true } cards)
            {
                if (input.SubmitPressed || input.CancelPressed || input.PausePressed) cards.CloseDetail();
                return;
            }
            var key = input.UpgradeKeyPressed();
            if (key >= 0 && key < options.Count)
            {
                ChooseUpgrade(key);
                return;
            }
            if (!MenuReady) return;

            // Cards are stacked vertically: down = next card, up = previous (left/right work too).
            var step = input.NavigateHorizontal();
            if (step == 0) step = -input.NavigateVertical();
            if (step != 0)
            {
                selectedCard = (selectedCard + step + options.Count) % options.Count;
                popups.Get<LevelUpPopup>()?.Highlight(selectedCard);
                audio.Play(Sfx.Click, 0.5f, 0f, 0f);
            }
            if (input.SubmitPressed) ChooseUpgrade(selectedCard);
        }

        public void ChooseUpgrade(int index)
        {
            if (state != State.Choosing || index < 0 || index >= options.Count) return;
            options[index].Apply();
            audio.Play(Sfx.Click, 1f, 0f, 0f);
            if (choosingForChest) progress.PendingChests--;
            else
            {
                progress.PendingLevelUps--;
                progress.LevelUpsChosen++;
            }
            popups.Dismiss<LevelUpPopup>();
            state = State.Playing; // anything else pending reopens the panel next frame
        }

        // A boss is alive, or one is due by now (e.g. scheduled right at the end time): the run is only won once it
        // is beaten, so a boss scheduled at Survive Seconds becomes the final boss instead of ending the run at once.
        bool BossPending()
        {
            if (enemies.BossIndex >= 0) return true;
            var next = bossRoster.NextTime;
            return next >= 0f && next <= stats.Elapsed;
        }

        // Analytics: the chapter (or Boss Rush challenge) asset name of this run.
        string RunChapter => challenges.Active != null ? challenges.Active.name
            : chapters.Current != null ? chapters.Current.name : "";

        void End(bool survived)
        {
            state = State.Ended;
            ClearRunSave();
            List<RewardItem> runRewards;
            string note = null;
            var seconds = stats.Elapsed;
            if (challenges.Active != null)
            {
                // Boss Rush: records + rewards by bosses beaten (ChallengeData > Phần thưởng); time = real run time.
                var o = challenges.Finish(survived, stats.BossKills, stats.RunSeconds, stats.Elapsed);
                runRewards = o.Rewards;
                seconds = stats.RunSeconds;
                note = Loc.Format("challenge.result_bosses", o.Bosses, o.BossCount) +
                       (o.FirstClear ? "\n" + Loc.Get("challenge.first_clear") : o.NewRecord ? "\n" + Loc.Get("challenge.new_record") : "");
            }
            else
            {
                chapters.RecordResult(survived, stats.Elapsed); // best time; survived = cleared (opens the next chapter)
                // End-of-run reward (ChapterData > Thưởng cuối trận): won or lost, by how long the run lasted.
                runRewards = rewards.RunRewards(chapters.Current, stats.Elapsed, survived);
                rewards.Grant(runRewards, "run_end");
            }
            analytics.Event("run_end").Add("chapter", RunChapter).Add("result", survived ? "win" : "lose")
                .Add("seconds", stats.Elapsed).Send();
            haptics.Stop();
            menuOpenedAt = Time.unscaledTime;
            audio.StopMusic();
            audio.Play(survived ? Sfx.Victory : Sfx.GameOver, 1f, 0f, 0f);
            hud.ReleaseJoystick();
            popups.Show<ResultPopup>(new ResultData
            {
                Survived = survived, Seconds = seconds, Kills = stats.Kills.Value, Level = progress.Level.Value,
                Rewards = runRewards, Note = note,
                OnRestart = GoHome
            });
        }

        void UpdateDebugText()
        {
            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer < 0.5f) return;
            var fps = fpsFrames / fpsTimer;
            // FPS only, if switched on in Settings (time and kills have their own HUD labels).
            // Editor and Development builds: the full stats line instead, when on in the debug panel.
            var fpsOnly = DisplaySettings.ShowFps ? $"FPS {fps:0}" : "";
            if (!Debug.isDebugBuild)
                hud.SetDebug(fpsOnly);
            else
                hud.SetDebug(debug.ShowStats
                    ? $"FPS {fps:0}  ·  Quái {enemies.Count}  ·  Ngọc {gems.Count}/{gems.Max}  ·  Logic {simulationMs:0.0}ms  ·  Vẽ {renderMs:0.0}ms  ·  Draw call {renderer.LastFrameDrawCalls}" +
                      $"\nTầm hút {player.Stats.MagnetRadius:0.00}  ·  Giai đoạn: {spawner.CurrentPhase?.Note ?? "không có"}"
                    : fpsOnly);
            fpsFrames = 0;
            fpsTimer = 0f;
        }
    }
}
