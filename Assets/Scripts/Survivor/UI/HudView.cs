using System;
using System.Collections.Generic;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    // In-game HUD prefab (Assets/Prefabs/UI/Hud.prefab): XP bar, level, timer, kills, debug line, boss bar,
    // pause button and the floating joystick. Created by VContainer from GameLifetimeScope's Hud Prefab.
    public sealed class HudView : MonoBehaviour
    {
        [Header("Top bar")]
        [SerializeField] Image xpFill;
        [SerializeField] TextMeshProUGUI levelText;
        [SerializeField] TextMeshProUGUI timeText;
        [Tooltip("Hide the clock during a boss fight (it is stopped then) and show it again once the boss is dead.")]
        [SerializeField] bool hideTimeDuringBoss = true;
        [SerializeField] TextMeshProUGUI killText;
        [SerializeField] TextMeshProUGUI debugText;
        [SerializeField] TapButton pauseButton;
        [Tooltip("x2 speed button (made by Survivor > Setup Hud Speed Button): toggles normal / double game speed.")]
        [SerializeField] TapButton speedButton;
        [SerializeField] Image speedBackground;
        [SerializeField] Color speedOffColor = new Color(0f, 0f, 0f, 0.55f);
        [SerializeField] Color speedOnColor = new Color(1f, 0.75f, 0.15f, 0.95f);
        [Min(1f)] [SerializeField] float fastSpeed = 2f;

        [Header("Boss")]
        [SerializeField] GameObject bossBar;
        [SerializeField] Image bossFill;
        [SerializeField] TextMeshProUGUI bossName;
        [Tooltip("Boss picture on the boss health bar (optional).")]
        [SerializeField] Image bossBarIcon;
        [Tooltip("Hidden during a boss fight (the boss health bar takes its place).")]
        [SerializeField] GameObject xpBar;
        [Tooltip("Boss icon + time left before the next boss, under the XP bar.")]
        [SerializeField] GameObject bossCountdown;
        [SerializeField] Image bossCountdownIcon;
        [SerializeField] TextMeshProUGUI bossCountdownText;
        [Tooltip("\"Boss coming\" banner, shown the last PlayerTuning > Boss Warning Seconds before a boss.")]
        [SerializeField] CanvasGroup bossWarning;
        [SerializeField] TextMeshProUGUI bossWarningText;
        [Tooltip("Boss icons on the warning banner (optional).")]
        [SerializeField] Image[] bossWarningIcons = new Image[0];
        [Tooltip("Banner blink speed.")]
        [SerializeField] float warningBlinkSpeed = 7f;
        [Tooltip("Fallback picture when a boss has no Icon in its Settings and no art. Each boss normally shows its own.")]
        [SerializeField] Sprite bossIcon;

        [Header("Cảnh báo đàn bay")]
        [Tooltip("Warning shown on the screen edge a swarm comes from (moved and turned by the code).")]
        [SerializeField] RectTransform swarmWarning;
        [Tooltip("Arrow inside it, turned to point at the swarm.")]
        [SerializeField] RectTransform swarmArrow;
        [Tooltip("Distance from the screen edges (pixels of the 1080x1920 layout): x = sides, y = bottom, z = top.")]
        [SerializeField] Vector3 swarmEdgeMargin = new Vector3(110f, 160f, 330f);
        [Tooltip("Blink speed of the warning (it blinks faster as the swarm gets close).")]
        [SerializeField] float swarmBlinkSpeed = 8f;

        [Header("Controls")]
        [SerializeField] VirtualJoystick joystick;

        [Header("Texts")]
        // Texts: Localization.csv (hud.level, hud.boss_warning_sub). Kills: a skull icon (ui_skull) + the number.
        [Tooltip("{0} = seconds left before the boss appears.")]

        readonly List<IDisposable> subscriptions = new List<IDisposable>();
        PlayerProgress progress;
        GameStats gameStats;
        int shownSeconds = -1;
        int shownBossSeconds = -1;
        float warningShownAt = -1f;
        PlayerTuning tuning;
        BossRoster bosses;
        DebugSettings debug;
        SpriteCatalog spriteCatalog;
        Sprite shownIcon;
        BossSettings boss => bosses?.Settings; // the boss alive now, or the next one

        public event Action PauseClicked;

        [Inject]
        public void Construct(InputService input, PlayerProgress playerProgress, GameStats stats, PlayerTuning playerTuning,
            SpriteCatalog sprites, GameConfig config, BossRoster bossRoster, DebugSettings debugSettings)
        {
            tuning = playerTuning;
            bosses = bossRoster;
            spriteCatalog = sprites;
            RefreshBossIcon();
            if (bossCountdown != null) bossCountdown.SetActive(false);
            if (bossWarning != null) bossWarning.gameObject.SetActive(false);
            if (swarmWarning != null) swarmWarning.gameObject.SetActive(false);
            progress = playerProgress;
            gameStats = stats;
            UiEvents.Ensure(); // one EventSystem for the whole game (survives going back to Home)
            SafeArea.WrapChildren((RectTransform)transform); // keep the HUD clear of notches and the home bar

            joystick.Input = input;
            joystick.Tuning = playerTuning;
            pauseButton.OnPressed = () => PauseClicked?.Invoke();
            debug = debugSettings;
            if (speedButton != null) speedButton.OnPressed = ToggleSpeed;
            RefreshSpeedButton();
            bossBar.SetActive(false);

            subscriptions.Add(progress.Xp.Subscribe(_ => RefreshXp()));
            subscriptions.Add(progress.XpToNext.Subscribe(_ => RefreshXp()));
            subscriptions.Add(progress.Level.Subscribe(_ => RefreshTexts()));
            subscriptions.Add(stats.Kills.Subscribe(_ => RefreshTexts()));
            Loc.Changed += RefreshTexts;
        }

        // x2 button: normal speed <-> Fast Speed (same setting as the debug panel's game speed).
        void ToggleSpeed()
        {
            debug.GameSpeed = debug.GameSpeed > 1.01f ? 1f : fastSpeed;
            Time.timeScale = debug.GameSpeed;
            RefreshSpeedButton();
        }

        void RefreshSpeedButton()
        {
            if (speedBackground != null) speedBackground.color = debug != null && debug.GameSpeed > 1.01f ? speedOnColor : speedOffColor;
        }

        // Level and kill labels (also when the language changes).
        void RefreshTexts()
        {
            if (levelText != null) levelText.text = Loc.Format("hud.level", progress.Level.Value);
            if (killText != null) killText.text = gameStats.Kills.Value.ToString(); // number only: the skull icon beside it says "kills"
        }

        void RefreshXp() =>
            xpFill.fillAmount = progress.XpToNext.Value > 0 ? (float)progress.Xp.Value / progress.XpToNext.Value : 0f;

        public void SetTime(float seconds)
        {
            var s = Mathf.FloorToInt(seconds);
            if (s == shownSeconds) return; // avoid rebuilding the text every frame
            shownSeconds = s;
            timeText.text = $"{s / 60:00}:{s % 60:00}";
        }

        public void SetDebug(string text) => debugText.text = text;

        // Shows the boss health bar while a boss is alive. ratio < 0 hides it.
        public void SetBoss(string name, float ratio)
        {
            RefreshBossIcon();
            RefreshSpeedButton(); // the debug panel can change the speed too
            var visible = ratio >= 0f;
            if (bossBar.activeSelf != visible) bossBar.SetActive(visible);
            if (xpBar != null && xpBar.activeSelf == visible) xpBar.SetActive(!visible); // boss bar replaces the XP bar
            var showTime = !(visible && hideTimeDuringBoss);
            if (timeText.gameObject.activeSelf != showTime) timeText.gameObject.SetActive(showTime);
            if (!visible) return;
            bossFill.fillAmount = ratio;
            if (bossName.text != name) bossName.text = name;
        }

        // The current boss's picture (its Settings > Icon, else the first frame of its art) on the bar, the countdown
        // and the warning banner. Changes when the next / living boss changes.
        void RefreshBossIcon()
        {
            var b = bosses?.Current;
            Sprite icon = null;
            if (b != null)
            {
                icon = b.Settings.Icon;
                if (icon == null && b.Type < spriteCatalog.Enemies.Length && spriteCatalog.Enemies[b.Type] is { IsEmpty: false } art)
                    icon = art.Frames[0];
            }
            if (icon == null) icon = bossIcon;
            if (icon == shownIcon) return;
            shownIcon = icon;
            foreach (var image in new[] { bossBarIcon, bossCountdownIcon }) SetIcon(image, icon);
            foreach (var image in bossWarningIcons) SetIcon(image, icon);
        }

        static void SetIcon(Image image, Sprite icon)
        {
            if (image == null) return;
            image.sprite = icon;
            image.enabled = icon != null;
            image.preserveAspect = true;
        }

        // Seconds left before the next boss; < 0 = hide (boss fight, or no boss left).
        // Shows the icon + mm:ss under the XP bar, and the warning banner in the last Boss Warning Seconds.
        // Swarm warning: `direction` = where the swarm comes from, seen from the hero (screen and world axes match).
        // Placed on the screen edge in that direction, arrow pointing at it; blinks faster as `progress` nears 1.
        public void SetSwarmWarning(bool active, Vector2 direction, float progress)
        {
            if (swarmWarning == null) return;
            if (swarmWarning.gameObject.activeSelf != active) swarmWarning.gameObject.SetActive(active);
            if (!active || direction.sqrMagnitude < 0.0001f) return;

            var dir = direction.normalized;
            var area = ((RectTransform)swarmWarning.parent).rect;
            // Ray from the screen center to the inset edge of the screen.
            var halfX = area.width * 0.5f - swarmEdgeMargin.x;
            var top = area.height * 0.5f - swarmEdgeMargin.z;
            var bottom = area.height * 0.5f - swarmEdgeMargin.y;
            var halfY = dir.y >= 0f ? top : bottom;
            var tx = Mathf.Abs(dir.x) > 0.0001f ? halfX / Mathf.Abs(dir.x) : float.MaxValue;
            var ty = Mathf.Abs(dir.y) > 0.0001f ? halfY / Mathf.Abs(dir.y) : float.MaxValue;
            var t = Mathf.Min(tx, ty);
            swarmWarning.anchorMin = swarmWarning.anchorMax = new Vector2(0.5f, 0.5f);
            swarmWarning.anchoredPosition = area.center + dir * t;
            if (swarmArrow != null)
                swarmArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

            var speed = swarmBlinkSpeed * (1f + progress * 1.5f);
            var k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);
            swarmWarning.localScale = Vector3.one * (0.92f + 0.16f * k);
            var group = swarmWarning.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 0.6f + 0.4f * k;
        }

        public void SetBossCountdown(float secondsLeft)
        {
            RefreshBossIcon();
            var visible = secondsLeft >= 0f;
            if (bossCountdown != null)
            {
                if (bossCountdown.activeSelf != visible) bossCountdown.SetActive(visible);
                if (visible)
                {
                    var s = Mathf.CeilToInt(secondsLeft);
                    if (s != shownBossSeconds)
                    {
                        shownBossSeconds = s;
                        bossCountdownText.text = $"{s / 60:00}:{s % 60:00}";
                    }
                }
            }

            if (bossWarning == null) return;
            var warn = visible && boss != null && secondsLeft <= boss.WarningSeconds;
            if (bossWarning.gameObject.activeSelf != warn)
            {
                bossWarning.gameObject.SetActive(warn);
                warningShownAt = Time.unscaledTime;
            }
            if (!warn) return;

            if (bossWarningText != null)
                bossWarningText.text = Loc.Format("hud.boss_warning_sub", Mathf.CeilToInt(secondsLeft));
            // Pops in, then blinks.
            var age = Time.unscaledTime - warningShownAt;
            var pop = age < 0.25f ? Mathf.Lerp(1.6f, 1f, age / 0.25f) : 1f;
            bossWarning.transform.localScale = new Vector3(1f, pop, 1f);
            bossWarning.alpha = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Cos(age * warningBlinkSpeed));
        }

        // Called when a menu opens, so a finger held on the joystick does not keep the player walking.
        public void ReleaseJoystick() => joystick.Release();

        // The hero died: the joystick lets go and stops taking touches for the rest of the run (a disabled
        // component gets no pointer events; the scene reloads for the next run).
        public void LockJoystick()
        {
            joystick.Release();
            joystick.enabled = false;
        }

        // The hero was revived: the joystick works again.
        public void UnlockJoystick() => joystick.enabled = true;

        void OnDestroy()
        {
            Loc.Changed -= RefreshTexts;
            foreach (var s in subscriptions) s.Dispose();
            subscriptions.Clear();
        }
    }
}
