using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // In-game debug tools (Editor + Development builds only). Open with F3 or the DEBUG button.
    public sealed class DebugPanel
    {
        readonly DebugSettings settings;
        readonly Player player;
        readonly EnemySystem enemies;
        readonly EnemySpawner spawner;
        readonly BossRoster bosses;
        readonly EliteSystem elites;
        readonly TimelineSystem timeline;
        readonly PlayerProgress progress;
        readonly GameStats stats;
        readonly UpgradeService upgrades;
        readonly PickupSystem pickups;
        readonly EnergyService energy;
        readonly GemService currency;
        readonly GoldService gold;
        readonly ChapterRewardService chapterRewards;
        readonly PatrolService patrol;
        readonly PlayerProfileService profile;
        readonly ChapterService chapters;
        readonly AudioService audio;
        readonly GemSystem gems;
        readonly PlayerTuning tuning;
        readonly HapticsService haptics;
        readonly List<Action> refreshers = new List<Action>();

        // Gamepad / keyboard navigation: one list of visible rows per column, the selected row is highlighted.
        sealed class NavItem
        {
            public Image Background;
            public Outline Frame;
            public Color Normal;
            public Action Submit;        // A / Enter
            public Action<int> Step;     // left / right on a − / + row (null = left / right switches column)
        }
        readonly List<NavItem>[] columns = { new List<NavItem>(), new List<NavItem>() };
        int navColumn, navRow;

        // Layout: rows stack from the top of their column. Rows inside a closed group are hidden and take no space.
        sealed class Group
        {
            public string Key;
            public bool Open;
        }

        sealed class Row
        {
            public RectTransform Rect;
            public int Column;
            public float X, YOffset, Height;
            public Group Group;  // null = always shown
            public NavItem Nav;  // null = not selectable (titles)
        }
        readonly List<Row> rows = new List<Row>();
        Group currentGroup;

        GameObject panel;
        TextMeshProUGUI help; // gamepad hint at the bottom of the panel
        float columnX; // left edge of the column rows are added to

        public bool IsOpen => panel != null && panel.activeSelf;

        // Raised with true when the panel opens, false when it closes (keyboard, gamepad or the DEBUG button).
        public event Action<bool> Toggled;

        public DebugPanel(DebugSettings settings, Player player, EnemySystem enemies, EnemySpawner spawner,
            PlayerProgress progress, GameStats stats, UpgradeService upgrades, PickupSystem pickups, AudioService audio, GemSystem gems, PlayerTuning tuning, HapticsService haptics,
            EliteSystem elites, TimelineSystem timeline, BossRoster bosses,
            EnergyService energy, ChapterService chapters, GemService currency, UiFont uiFont,
            ChapterRewardService chapterRewards, GoldService gold, PatrolService patrol, PlayerProfileService profile)
        {
            this.settings = settings;
            this.player = player;
            this.enemies = enemies;
            this.spawner = spawner;
            this.bosses = bosses;
            this.elites = elites;
            this.timeline = timeline;
            this.progress = progress;
            this.stats = stats;
            this.upgrades = upgrades;
            this.pickups = pickups;
            this.energy = energy;
            this.currency = currency;
            this.gold = gold;
            this.chapterRewards = chapterRewards;
            this.patrol = patrol;
            this.profile = profile;
            this.chapters = chapters;
            this.audio = audio;
            this.gems = gems;
            this.tuning = tuning;
            this.haptics = haptics;
            textFont = uiFont;
        }

        public void Build()
        {
            if (!settings.ToolsAvailable) return;

            // Own canvas, drawn above the HUD and the level-up screen.
            var canvasGo = new GameObject("DebugCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); // portrait
            scaler.matchWidthOrHeight = 0f;                       // scale by width
            var root = (RectTransform)canvasGo.transform;

            var toggleButton = CreateButton(root, "DEBUG", new Vector2(0f, 0f), new Vector2(90, 40), new Vector2(150, 56),
                new Color(0.3f, 0.3f, 0.3f, 0.8f));
            toggleButton.OnPressed = Toggle;

            panel = new GameObject("DebugPanel", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)panel.transform;
            rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(16, 70);
            rt.sizeDelta = new Vector2(840, 1160);
            panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);
            help = CreateText(rt, "Tay cầm: lên/xuống chọn · A bấm · trái/phải đổi số hoặc sang cột · B đóng", 22,
                new Vector2(20, -1125), new Vector2(800, 30));
            help.color = new Color(0.75f, 0.75f, 0.8f);

            // Left column: settings. Rarely used ones sit in groups that open with a tap (open state is remembered).
            columnX = 0f;
            Label(rt, "CÀI ĐẶT (F3 / Back)");
            ToggleRow(rt, "Bất tử", () => settings.GodMode, v => settings.GodMode = v);
            ToggleRow(rt, "Số sát thương", () => settings.ShowDamageNumbers, v => settings.ShowDamageNumbers = v);
            ToggleRow(rt, "Hiện FPS / thông số", () => settings.ShowStats, v => settings.ShowStats = v);
            ToggleRow(rt, "Tắt tiếng", () => audio.Muted, v => audio.Muted = v);
            SpeedRow(rt);
            StepperRow(rt, () => $"Ngôn ngữ: {(Loc.CurrentLanguage != null ? Loc.CurrentLanguage.NativeName : "-")}",
                step => Loc.CycleLanguage(step));

            BeginGroup(rt, "Hiện vùng / bán kính");
            ToggleRow(rt, "Hiện tầm hút", () => settings.ShowPickupRange, v => settings.ShowPickupRange = v);
            StepperRow(rt, () => $"Tầm hút gốc: {tuning.MagnetRadius:0.00}",
                step => tuning.MagnetRadius = Mathf.Max(0.25f, tuning.MagnetRadius + step * 0.25f));
            ToggleRow(rt, "Hiện tầm nhìn đệ tử", () => settings.ShowCompanionRange, v => settings.ShowCompanionRange = v);
            ToggleRow(rt, "Hiện bán kính quái", () => settings.ShowEnemyRadius, v => settings.ShowEnemyRadius = v);
            ToggleRow(rt, "Hiện flow field (đường đi vòng của quái)", () => settings.ShowFlowField, v => settings.ShowFlowField = v);
            ToggleRow(rt, "Hiện vùng đánh đệ tử (chém, chuối)", () => settings.ShowAttackArea, v => settings.ShowAttackArea = v);
            EndGroup();

            BeginGroup(rt, "Rung");
            ToggleRow(rt, "Rung (điện thoại / tay cầm)", () => haptics.Enabled, v => haptics.Enabled = v);
            StepperRow(rt, () => $"Độ rung: {Mathf.RoundToInt(haptics.Strength * 100)}%",
                step => { haptics.Strength += step * 0.1f; haptics.Save(); haptics.PlayHit(); });
            StepperRow(rt, () => $"Thời gian rung: {haptics.DurationMs} ms",
                step => { haptics.DurationMs += step * 20; haptics.Save(); haptics.PlayHit(); });
            ActionRow(rt, "Thử rung", haptics.PlayHit);
            EndGroup();

            BeginGroup(rt, "Năng lượng / chương");
            ActionRow(rt, "Năng lượng: hồi đầy (+60)", () => energy.Add(energy.Max, "debug"));
            ActionRow(rt, "Gem: +100", () => currency.Add(100));
            ActionRow(rt, "Gem: về 0", () => currency.Add(-currency.Current));
            ActionRow(rt, "Vàng: +1000", () => gold.Add(1000, "debug"));
            ActionRow(rt, "Năng lượng: về 0", () => energy.Add(-energy.Current, "debug"));
            ActionRow(rt, "Mở khóa mọi chương", chapters.UnlockAll);
            ActionRow(rt, "Phần thưởng chương: nhận lại từ đầu", chapterRewards.ResetClaims);
            ActionRow(rt, "Tuần tra: +10 phút", () => patrol.AddTime(600f));
            ActionRow(rt, "Tuần tra: +1 giờ", () => patrol.AddTime(3600f));
            ActionRow(rt, "Tuần tra: +24 giờ (đầy)", () => patrol.AddTime(24f * 3600f));
            ActionRow(rt, "Tuần tra: về 0", patrol.ResetTime);
            ActionRow(rt, "Cấp người chơi: +100 EXP", () => profile.AddExp(100));
            ActionRow(rt, "Cấp người chơi: +1000 EXP", () => profile.AddExp(1000));
            ActionRow(rt, "Cấp người chơi: về cấp 1", profile.ResetLevel);
            EndGroup();

            // Right column: actions. The everyday ones stay visible, the rest are grouped.
            columnX = 420f;
            Label(rt, "HÀNH ĐỘNG");
            ActionRow(rt, "Hồi đầy máu", () => player.Heal(player.Stats.MaxHp));
            ActionRow(rt, "+1 cấp", () => progress.AddXp(progress.XpToNext.Value - progress.Xp.Value));
            ActionRow(rt, "Giết hết quái", enemies.KillAll);
            ActionRow(rt, "Tua thời gian +60s", () => stats.Elapsed += 60f);

            BeginGroup(rt, $"Gọi boss ({bosses.All.Count})");
            foreach (var b in bosses.All) // one button per boss (only if no boss is alive)
            {
                var boss = b;
                ActionRow(rt, boss.Definition.Name, () => spawner.SpawnBoss(boss));
            }
            EndGroup();

            BeginGroup(rt, "Đệ tử / vũ khí");
            CompanionPickerRows(rt);
            ActionRow(rt, "Full đệ tử cấp tối đa", upgrades.GiveAllCompanionsMaxed);
            ActionRow(rt, "Full vũ khí cấp tối đa", upgrades.GiveAllWeaponsMaxed);
            EndGroup();

            BeginGroup(rt, "Quái / sự kiện");
            ActionRow(rt, "Chạy sự kiện timeline kế tiếp", () => UnityEngine.Debug.Log("[Debug] Timeline: " + timeline.TriggerNext()));
            ActionRow(rt, "Gọi quái tinh anh", elites.SpawnNow);
            ActionRow(rt, "Thả 5 Mực Phun Mực (bắn xa)", SpawnSquids);
            ActionRow(rt, "Thả 1000 quái", () => spawner.SpawnBurst(1000));
            EndGroup();

            EnemyTypeRows(rt);
            GroupEventRows(rt);

            BeginGroup(rt, "Đồ rơi");
            ActionRow(rt, "Thử anim hút ngọc (F4)", () => gems.SpawnTestRing(20));
            ActionRow(rt, "Thả rương", () => pickups.Spawn(PickupKind.Chest, player.Position + new Vector2(1.5f, 0f)));
            ActionRow(rt, "Thả rương boss (xa 15m)", () => pickups.Spawn(PickupKind.BossChest, player.Position + new Vector2(6f, 14f)));
            EndGroup();

            Relayout();
            panel.SetActive(false);
        }

        public void Toggle()
        {
            if (panel == null) return;
            panel.SetActive(!panel.activeSelf);
            Toggled?.Invoke(panel.activeSelf);
            Refresh();
            if (panel.activeSelf) Select(navColumn, navRow);
        }

        // Gamepad / keyboard while the panel is open (called by GameController every frame).
        // vertical: +1 up / -1 down; horizontal: -1 left / +1 right.
        public void HandleNavigation(int vertical, int horizontal, bool submit, bool cancel)
        {
            if (!IsOpen) return;
            if (cancel)
            {
                Toggle();
                return;
            }
            var items = columns[navColumn];
            if (items.Count == 0) return;
            var current = items[Mathf.Clamp(navRow, 0, items.Count - 1)];

            if (vertical != 0) Select(navColumn, navRow - vertical);
            if (horizontal != 0)
            {
                if (current.Step != null) current.Step(horizontal);   // − / + row: change the value
                else
                {
                    var other = navColumn == 0 ? 1 : 0;              // otherwise: jump to the other column
                    if (columns[other].Count > 0) Select(other, navRow);
                }
            }
            if (submit) current.Submit?.Invoke();
        }

        void Select(int column, int row)
        {
            var items = columns[column];
            if (items.Count == 0) return;
            navColumn = column;
            navRow = (row % items.Count + items.Count) % items.Count;   // wraps around
            var selected = items[navRow];
            foreach (var r in rows)
            {
                if (r.Nav == null) continue;
                var on = r.Nav == selected;
                r.Nav.Frame.enabled = on;
                r.Nav.Background.color = on ? Color.Lerp(r.Nav.Normal, Color.white, 0.25f) : r.Nav.Normal;
            }
        }

        // Places the visible rows top-down in each column and rebuilds the gamepad lists from them.
        void Relayout()
        {
            columns[0].Clear();
            columns[1].Clear();
            var y = new[] { -20f, -20f };
            foreach (var r in rows)
            {
                var visible = r.Group == null || r.Group.Open;
                r.Rect.gameObject.SetActive(visible);
                if (!visible) continue;
                r.Rect.anchoredPosition = new Vector2(r.X, y[r.Column] + r.YOffset);
                y[r.Column] -= r.Height;
                if (r.Nav != null) columns[r.Column].Add(r.Nav);
            }
            // The panel grows / shrinks with the open groups (it sits on the bottom edge, so it grows upward).
            var content = -Mathf.Min(y[0], y[1]) + 10f;
            ((RectTransform)panel.transform).sizeDelta = new Vector2(840, content + 50f);
            help.rectTransform.anchoredPosition = new Vector2(20, -content);
            if (IsOpen) Select(navColumn, navRow);
        }

        void AddRow(RectTransform rect, float x, float yOffset, float height, NavItem nav)
        {
            rows.Add(new Row
            {
                Rect = rect, Column = columnX > 0f ? 1 : 0, X = x, YOffset = yOffset, Height = height,
                Group = currentGroup, Nav = nav
            });
        }

        // Header row that shows / hides the rows added until EndGroup (open / closed is remembered).
        void BeginGroup(RectTransform parent, string title)
        {
            currentGroup = null; // the header itself is always shown
            var group = new Group { Key = "debug.group." + title };
            group.Open = PlayerPrefs.GetInt(group.Key, 0) == 1;
            var button = CreateButton(parent, "", new Vector2(0, 1), Vector2.zero, new Vector2(380, 44),
                new Color(0.32f, 0.24f, 0.08f));
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Left;
            text.rectTransform.sizeDelta = new Vector2(360, 44);
            void UpdateLabel() => text.text = (group.Open ? "<color=#FFD54A>[-]</color>  " : "<color=#FFD54A>[+]</color>  ") + title;
            button.OnPressed = () =>
            {
                group.Open = !group.Open;
                PlayerPrefs.SetInt(group.Key, group.Open ? 1 : 0);
                UpdateLabel();
                Relayout();
            };
            UpdateLabel();
            AddRow((RectTransform)button.transform, columnX + 210, -22, 52, Nav(button.gameObject, button.OnPressed));
            currentGroup = group;
        }

        void EndGroup() => currentGroup = null;

        // Makes a row selectable with the gamepad.
        NavItem Nav(GameObject row, Action submit, Action<int> step = null)
        {
            var image = row.GetComponent<Image>();
            var frame = row.AddComponent<Outline>();
            frame.effectColor = new Color(1f, 0.85f, 0.3f);
            frame.effectDistance = new Vector2(4f, -4f);
            frame.enabled = false;
            return new NavItem { Background = image, Frame = frame, Normal = image.color, Submit = submit, Step = step };
        }

        void Refresh()
        {
            foreach (var r in refreshers) r();
        }

        void Label(RectTransform parent, string text)
        {
            var t = CreateText(parent, text, 30, Vector2.zero, new Vector2(380, 44));
            t.color = new Color(1f, 0.85f, 0.3f);
            AddRow(t.rectTransform, columnX + 20, 0f, 54f, null);
        }

        TapButton RowButton(RectTransform parent, string label, Color color) =>
            CreateButton(parent, label, new Vector2(0, 1), Vector2.zero, new Vector2(380, 48), color);

        void ToggleRow(RectTransform parent, string label, Func<bool> get, Action<bool> set)
        {
            var button = RowButton(parent, "", new Color(0.2f, 0.2f, 0.25f));
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            void UpdateLabel()
            {
                var on = get();
                text.text = (on ? "<color=#7CFC7C>[BẬT]</color>  " : "<color=#888888>[TẮT]</color>  ") + label;
            }
            button.OnPressed = () =>
            {
                set(!get());
                UpdateLabel();
            };
            AddRow((RectTransform)button.transform, columnX + 210, -22, 56, Nav(button.gameObject, button.OnPressed));
            refreshers.Add(UpdateLabel);
            UpdateLabel();
        }

        void SpeedRow(RectTransform parent)
        {
            var button = RowButton(parent, "", new Color(0.2f, 0.2f, 0.25f));
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            void UpdateLabel() => text.text = $"Tốc độ game: x{settings.GameSpeed:0}";
            button.OnPressed = () =>
            {
                settings.GameSpeed = settings.GameSpeed >= 4f ? 1f : settings.GameSpeed * 2f;
                Time.timeScale = settings.GameSpeed;
                UpdateLabel();
            };
            AddRow((RectTransform)button.transform, columnX + 210, -22, 56, Nav(button.gameObject, button.OnPressed));
            refreshers.Add(UpdateLabel);
            UpdateLabel();
        }

        // A value with − / + buttons. step is -1 or +1.
        void StepperRow(RectTransform parent, Func<string> label, Action<int> change)
        {
            var row = RowButton(parent, "", new Color(0.2f, 0.2f, 0.25f));
            UnityEngine.Object.Destroy(row); // only the background; the two small buttons do the work
            var text = row.GetComponentInChildren<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Left;
            text.rectTransform.sizeDelta = new Vector2(360, 48);
            void UpdateLabel() => text.text = "  " + label();
            var rowRect = (RectTransform)row.transform;
            CreateButton(rowRect, "-", new Vector2(1f, 0.5f), new Vector2(-82, 0), new Vector2(52, 40), new Color(0.15f, 0.35f, 0.6f))
                .OnPressed = () => { change(-1); UpdateLabel(); };
            CreateButton(rowRect, "+", new Vector2(1f, 0.5f), new Vector2(-26, 0), new Vector2(52, 40), new Color(0.15f, 0.35f, 0.6f))
                .OnPressed = () => { change(1); UpdateLabel(); };
            // Gamepad: left / right = − / +, A = +.
            AddRow(rowRect, columnX + 210, -22, 56,
                Nav(row.gameObject, () => { change(1); UpdateLabel(); }, step => { change(step); UpdateLabel(); }));
            refreshers.Add(UpdateLabel);
            UpdateLabel();
        }

        // Pick one companion type with − / + (gamepad left / right), then "add" recruits it (or +1 level if owned).
        int pickedCompanion;
        string companionResult = "";

        void CompanionPickerRows(RectTransform parent)
        {
            var list = upgrades.AllCompanions;
            if (list.Count == 0) return;
            CompanionData Picked() => list[Mathf.Clamp(pickedCompanion, 0, list.Count - 1)];

            StepperRow(parent, () =>
            {
                var data = Picked();
                var level = upgrades.DebugOwnedLevel(data);
                var have = level > 0 ? $"<color=#7CFC7C>{level}/{data.MaxLevel}</color>" : "<color=#888888>chưa có</color>";
                if (companionResult.Length > 0) have += $" <color=#FFD54A>({companionResult})</color>";
                return $"<size=75%>{data.DisplayName} · {have}</size>";
            }, step =>
            {
                pickedCompanion = (pickedCompanion + step + list.Count) % list.Count;
                companionResult = "";
            });

            ActionRow(parent, "Thêm / +1 cấp đệ tử trên", () =>
            {
                companionResult = upgrades.DebugGiveCompanion(Picked());
                UnityEngine.Debug.Log($"[Debug] {Picked().DisplayName}: {companionResult}");
                Refresh();
            });
            ActionRow(parent, "Bỏ đệ tử mới nhất", () =>
            {
                upgrades.DebugRemoveLastCompanion();
                Refresh();
            });
        }

        static readonly int[] SpawnCounts = { 1, 5, 10, 20, 50 };
        int spawnCountIndex = 1;
        bool spawnElite;

        // Debug: one button per normal enemy type (bosses have their own group), with how many and elite or not.
        // They appear on a circle around the hero, inside the screen.
        void EnemyTypeRows(RectTransform parent)
        {
            var config = new GameConfig();
            var types = new List<int>();
            for (var t = 0; t < config.Enemies.Length; t++)
                if (!config.Enemies[t].IsBoss) types.Add(t);
            if (types.Count == 0) return;

            BeginGroup(parent, $"Gọi từng loại quái ({types.Count})");
            StepperRow(parent, () => $"Số lượng: {SpawnCounts[spawnCountIndex]}",
                step => spawnCountIndex = Mathf.Clamp(spawnCountIndex + step, 0, SpawnCounts.Length - 1));
            ToggleRow(parent, "Thả dạng tinh anh", () => spawnElite, v => spawnElite = v);
            foreach (var t in types)
            {
                var type = t;
                ActionRow(parent, $"{config.Enemies[type].Name} ({config.Enemies[type].Id})", () => SpawnType(type));
            }
            EndGroup();
        }

        void SpawnType(int type)
        {
            var count = SpawnCounts[spawnCountIndex];
            var start = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            for (var k = 0; k < count; k++)
            {
                // Rings of 10 from 5 units out, so a big batch does not spawn in one heap.
                var a = start + k * Mathf.PI * 2f / Mathf.Min(count, 10) + (k / 10) * 0.3f;
                var pos = player.Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (5f + (k / 10) * 1.2f);
                if (spawnElite) enemies.SpawnElite(type, pos, 1f);
                else enemies.Spawn(type, pos, 1f);
            }
        }

        // ---- Group events (same code as SpawnTimeline events, fired now with no warning) ----

        static readonly (TimelinePattern pattern, bool march, string name)[] GroupPatterns =
        {
            (TimelinePattern.Swarm, false, "Đàn bay ngang (xếp khối)"),
            (TimelinePattern.Wall, true, "Bức tường bay ngang"),
            (TimelinePattern.Cluster, true, "Cụm bay ngang"),
            (TimelinePattern.Wall, false, "Bức tường đuổi hero"),
            (TimelinePattern.Cluster, false, "Cụm đuổi hero"),
            (TimelinePattern.Encircle, false, "Vòng vây"),
            (TimelinePattern.Scatter, false, "Rải rác"),
        };
        static readonly (TimelineSide[] sides, string name)[] GroupSides =
        {
            (new[] { TimelineSide.TopLeft, TimelineSide.TopRight, TimelineSide.BottomLeft, TimelineSide.BottomRight }, "4 góc cùng lúc"),
            (new[] { TimelineSide.Top, TimelineSide.Bottom, TimelineSide.Left, TimelineSide.Right }, "4 cạnh cùng lúc"),
            (new[] { TimelineSide.TopLeft, TimelineSide.Top, TimelineSide.TopRight, TimelineSide.Right,
                     TimelineSide.BottomRight, TimelineSide.Bottom, TimelineSide.BottomLeft, TimelineSide.Left }, "8 hướng cùng lúc"),
            (new[] { TimelineSide.AnyCorner }, "1 góc ngẫu nhiên"),
            (new[] { TimelineSide.Random }, "1 hướng ngẫu nhiên"),
            (new[] { TimelineSide.LeftOrRight }, "Trái hoặc phải"),
            (new[] { TimelineSide.TopOrBottom }, "Trên hoặc dưới"),
        };
        static readonly int[] GroupCounts = { 6, 12, 24, 48 };
        int groupType = -1, groupPattern, groupSide, groupCountIndex = 2;

        void GroupEventRows(RectTransform parent)
        {
            var config = new GameConfig();
            var types = new List<int>();
            for (var t = 0; t < config.Enemies.Length; t++)
                if (!config.Enemies[t].IsBoss) types.Add(t);
            if (types.Count == 0) return;
            if (groupType < 0) groupType = Mathf.Max(0, types.IndexOf(config.TypeOf("CaBay")));

            BeginGroup(parent, "Gọi sự kiện đàn");
            StepperRow(parent, () => $"Quái: {config.Enemies[types[groupType]].Name}",
                step => groupType = (groupType + step + types.Count) % types.Count);
            StepperRow(parent, () => $"Kiểu: {GroupPatterns[groupPattern].name}",
                step => groupPattern = (groupPattern + step + GroupPatterns.Length) % GroupPatterns.Length);
            StepperRow(parent, () => $"Hướng: {GroupSides[groupSide].name}",
                step => groupSide = (groupSide + step + GroupSides.Length) % GroupSides.Length);
            StepperRow(parent, () => $"Mỗi đàn: {GroupCounts[groupCountIndex]} con",
                step => groupCountIndex = Mathf.Clamp(groupCountIndex + step, 0, GroupCounts.Length - 1));
            ActionRow(parent, "Gọi đàn", () => FireGroup(types[groupType]));
            ActionRow(parent, "Đàn hải âu 4 góc (như 8:42)", () =>
                FireGroup(config.TypeOf("HaiAu") >= 0 ? config.TypeOf("HaiAu") : types[groupType], 0, 0, 12));
            EndGroup();
        }

        void FireGroup(int type, int pattern = -1, int side = -1, int count = 0)
        {
            var p = GroupPatterns[pattern >= 0 ? pattern : groupPattern];
            // Encircle / scatter have no direction: one event, not one per side.
            var sides = p.pattern == TimelinePattern.Encircle || p.pattern == TimelinePattern.Scatter
                ? new[] { TimelineSide.Random }
                : GroupSides[side >= 0 ? side : groupSide].sides;
            var total = count > 0 ? count : GroupCounts[groupCountIndex];
            var wall = p.pattern == TimelinePattern.Wall; // a wall's Count is per row: two rows of half each
            foreach (var s in sides)
                timeline.FireNow(new TimelineEvent
                {
                    Note = "debug", Pattern = p.pattern, March = p.march, Enemy = (TimelineEnemy)type, Side = s,
                    Count = wall ? Mathf.Max(1, total / 2) : total, Rows = wall ? 2 : 1, Spacing = 0.8f,
                    WarningTime = 0f, ShowWarningUI = false, WarningSound = false,
                });
        }

        // Debug: 5 ranged enemies (ink squid) around the hero, just off his reach.
        void SpawnSquids()
        {
            var config = new GameConfig();
            var type = Array.FindIndex(config.Enemies, e => e.IsRanged);
            if (type < 0) return;
            for (var k = 0; k < 5; k++)
            {
                var a = k * Mathf.PI * 2f / 5f;
                enemies.Spawn(type, player.Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 7f, 1f);
            }
        }

        void ActionRow(RectTransform parent, string label, Action action)
        {
            var button = RowButton(parent, label, new Color(0.15f, 0.35f, 0.6f));
            button.OnPressed = action;
            AddRow((RectTransform)button.transform, columnX + 210, -22, 56, Nav(button.gameObject, action));
        }

        static TapButton CreateButton(RectTransform parent, string label, Vector2 anchor, Vector2 position, Vector2 size,
            Color color)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            var text = CreateText(rt, label, 26, Vector2.zero, size);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = Vector2.zero;
            text.alignment = TextAlignmentOptions.Center;
            return go.AddComponent<TapButton>();
        }

        static UiFont textFont; // the static helpers below make texts with it

        static TextMeshProUGUI CreateText(RectTransform parent, string text, float size, Vector2 position, Vector2 box)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = box;
            var tmp = textFont != null ? textFont.AddText(go) : go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
