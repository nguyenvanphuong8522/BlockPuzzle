using UnityEngine;

namespace Survivor
{
    // Companion types that can be picked in the Inspector. Add a line here and in UpgradeService.Create for a new one.
    public enum CompanionKind
    {
        [InspectorName("Khỉ Ném Chuối")] Monkey,
        [InspectorName("Rái Cá Kiếm Sĩ")] SwordOtter,
        [InspectorName("Rùa Pháp Sư")] TurtleMage,
        [InspectorName("Xạ Thủ Nhí")] Gunner,
        [InspectorName("Ếch Ná Thun")] SlingFrog,
        [InspectorName("Lợn Cầm Trùy")] PigMace,
        [InspectorName("Tề Thiên (hợp thể)")] Wukong,
        [InspectorName("Gấu Súng Săn")] BearRifle,
        [InspectorName("Cao Bồi Súng Máy (hợp thể)")] Cowboy,
        [InspectorName("Sư Thầy Gõ Mõ")] Monk,
        [InspectorName("Chí Phèo")] ChiPheo,
        [InspectorName("Cung Thủ Nón Lá")] Archer,
        [InspectorName("Robin Hood (hợp thể Ếch + Cung Thủ)")] FrogArcher,
        [InspectorName("Pháo Thủ Tên Lửa (hợp thể Rùa + Chí Phèo)")] Rocketeer,
        [InspectorName("Phật Tổ Như Lai (hợp thể Lợn + Sư Thầy)")] Buddha,
        [InspectorName("Quả Cầu Sét")] LightningOrb,
        [InspectorName("Lính Laser")] LaserSoldier,
        [InspectorName("Chiến Giáp Đỏ (hợp thể Cầu Sét + Lính Laser)")] RedMech,
        [InspectorName("Chuột Túi Đấm Bốc")] KangarooBoxer,
        [InspectorName("Cú Thần Sấm")] StormOwl,
        [InspectorName("Chuột Túi Tia Chớp (hợp thể Chuột Túi + Cú Sấm)")] BoltKangaroo,
        [InspectorName("Gấu Say Phun Lửa (hợp thể Gấu Súng Săn + Chí Phèo)")] FlameBear,
    }

    [System.Serializable]
    public struct StartingCompanion
    {
        public CompanionKind Kind;
        [Range(1, Companion.MaxLevel)] public int Level;
    }

    // The player's starting stats. Edit Assets/Resources/PlayerTuning.asset in the Inspector:
    // changes apply immediately, even in Play Mode (upgrades are applied on top of these values).
    [CreateAssetMenu(menuName = "Survivor/Player Tuning", fileName = "PlayerTuning")]
    public sealed class PlayerTuning : ScriptableObject
    {
        [Min(1f)] public float MaxHp = 100f;
        [Min(0f)] public float MoveSpeed = 4.5f;
        [Tooltip("Gems inside this radius start flying to the player. Turn on \"Hiện tầm hút\" in the debug panel (F3) to see it.")]
        [Min(0f)] public float MagnetRadius = 1.6f;
        [Tooltip("Damage multiplier")]
        [Min(0f)] public float Might = 1f;
        [Tooltip("Cooldown multiplier (lower = faster)")]
        [Min(0.05f)] public float Haste = 1f;
        [Tooltip("Size multiplier for area weapons")]
        [Min(0.1f)] public float Area = 1f;

        [Header("Chí mạng")]
        [Tooltip("Chance that a hit on an enemy is critical (0.05 = 5%). Every damage source of the hero and companions can crit.")]
        [Range(0f, 1f)] public float CritChance = 0.05f;
        [Tooltip("Damage of a critical hit, times the normal damage (1.5 = 150%).")]
        [Min(1f)] public float CritDamage = 1.5f;
        [Tooltip("Color of the damage number of a critical hit.")]
        public Color CritNumberColor = new Color(1f, 0.78f, 0.15f);
        [Tooltip("Size of a critical hit's number, times the normal number.")]
        [Min(0.1f)] public float CritNumberScale = 1.45f;

        [Header("Camera")]
        [Tooltip("How much of the world is visible across the screen (world units). Bigger = camera further out, " +
                 "you see more. The height follows the screen shape. Enemies keep spawning just outside the view.")]
        [Min(4f)] public float CameraViewWidth = GameConfig.DefaultViewWidth;
        [Tooltip("When many enemies are around the hero, the camera slowly pulls back to show more, and comes back in " +
                 "when the crowd thins. Slow and eased so the player barely notices.")]
        public bool CrowdZoom = true;
        [Tooltip("Furthest zoom out, times Camera View Width (1.25 = 25% more world visible across the screen).")]
        [Range(1f, 2f)] public float CrowdZoomMax = 1.25f;
        [Tooltip("Enemies are counted inside a circle around the hero: this times the half-diagonal of the normal view " +
                 "(1 = just the screen, corners included).")]
        [Range(0.3f, 2f)] public float CrowdZoomRadius = 1f;
        [Tooltip("At or below this many enemies in the circle there is no zoom.")]
        [Min(0)] public int CrowdZoomStartCount = 40;
        [Tooltip("At this many enemies in the circle the zoom reaches Crowd Zoom Max (eased in between).")]
        [Min(1)] public int CrowdZoomFullCount = 180;
        [Tooltip("Seconds (about) to ease out when the crowd grows. Bigger = slower, harder to notice.")]
        [Min(0.05f)] public float CrowdZoomOutTime = 2.5f;
        [Tooltip("Seconds (about) to ease back in when the crowd thins. Usually slower than zooming out.")]
        [Min(0.05f)] public float CrowdZoomInTime = 4f;

        [Header("Joystick")]
        [Tooltip("How far the small knob can move from the center, times the radius of the joystick background " +
                 "(1 = up to its edge, 0.5 = half way, above 1 = past the edge). Full speed is reached at this limit.")]
        [Range(0.1f, 2f)] public float JoystickKnobLimit = 1f;
        [Tooltip("Game speed while the gamepad right trigger (RT / R2) is held, times the normal speed " +
                 "(stacks with the x2 button). 1 = off.")]
        [Range(1f, 4f)] public float HoldFastSpeed = 2f;

        [Header("Nền")]
        [Tooltip("Multiplies the ground picture: lower = darker ground, so characters, enemies and gems stand out. White = original.")]
        public Color GroundTint = new Color(0.62f, 0.6f, 0.57f);
        [Tooltip("Color strength of the ground: 0 = gray, 1 = original colors.")]
        [Range(0f, 1.5f)] public float GroundSaturation = 0.75f;

        [Header("Mũi tên hướng đi")]
        [Tooltip("While moving, an arrow circles the hero and points where it is walking.")]
        public bool MoveArrow = true;
        [Tooltip("Distance from the hero's center to the arrow (world units).")]
        [Min(0f)] public float MoveArrowDistance = 0.95f;
        [Tooltip("Height of the arrow (world units).")]
        [Min(0.05f)] public float MoveArrowSize = 0.38f;
        [Tooltip("Moves the circle's center up (+) or down (-) from the hero's position (world units).")]
        public float MoveArrowCenterY = 0f;
        public Color MoveArrowColor = new Color(1f, 1f, 1f, 0.85f);
        [Tooltip("How fast the arrow turns to the new direction. Bigger = snappier, smaller = smoother.")]
        [Min(1f)] public float MoveArrowTurnSharpness = 18f;
        [Tooltip("Seconds to fade in when starting to move / out when stopping.")]
        [Min(0.01f)] public float MoveArrowFadeTime = 0.15f;
        [Tooltip("Off = drawn on the ground (under the hero and enemies). On = drawn above everything.")]
        public bool MoveArrowOnTop;

        [Header("Thanh máu hero")]
        [Tooltip("Width of the HP bar under the hero (world units).")]
        [Min(0.1f)] public float HpBarWidth = 0.92f;
        [Tooltip("Thickness of the HP bar (world units).")]
        [Min(0.02f)] public float HpBarHeight = 0.18f;
        [Tooltip("Black outline around the bar (world units). 0 = none.")]
        [Min(0f)] public float HpBarOutline = 0.025f;
        public Color HpBarOutlineColor = Color.black;
        public Color HpBarBackground = new Color(0.15f, 0.15f, 0.15f, 0.85f);
        [Tooltip("Color when HP is above Hp Bar Mid Below.")]
        public Color HpBarHighColor = new Color(0.3f, 0.85f, 0.3f);
        [Tooltip("Color when HP is at or below this fraction (0.5 = 50%).")]
        [Range(0f, 1f)] public float HpBarMidBelow = 0.5f;
        public Color HpBarMidColor = new Color(1f, 0.6f, 0.15f);
        [Tooltip("Color when HP is at or below this fraction (0.25 = 25%).")]
        [Range(0f, 1f)] public float HpBarLowBelow = 0.25f;
        public Color HpBarLowColor = new Color(0.95f, 0.2f, 0.2f);

        [Header("Hiệu ứng hồi máu")]
        [Tooltip("How many plus signs float up each time the hero heals.")]
        [Range(0, 40)] public int HealFxCount = 12;
        [Tooltip("How long each plus sign lives (seconds).")]
        [Min(0.1f)] public float HealFxDuration = 0.9f;
        [Tooltip("How fast they rise (world units per second).")]
        public float HealFxRise = 1.6f;
        [Tooltip("Size of a plus sign (world units).")]
        [Min(0.02f)] public float HealFxSize = 0.3f;
        [Tooltip("How wide around the hero they appear (world units).")]
        [Min(0f)] public float HealFxSpread = 0.55f;
        [Tooltip("Tint (white = original green art).")]
        public Color HealFxTint = Color.white;

        [Header("Đệ tử (companions)")]
        [Tooltip("Distance from the hero to each companion. They share a circle: 1 = above the head, 2 = above + below, " +
                 "3 = every 120 degrees, and so on.")]
        [Min(0f)] public float CompanionDistance = 1.8f;
        [Tooltip("Squashes the circle vertically for a top-down look (1 = perfect circle).")]
        [Range(0.3f, 1f)] public float CompanionCircleSquash = 0.85f;
        [Tooltip("How fast companions slide to their new places when one joins (higher = snappier).")]
        [Min(0.1f)] public float CompanionRegroupSpeed = 8f;

        [Header("Đệ tử khởi đầu")]
        [Tooltip("Companions the hero has when a run starts (up to 6). Empty = start alone. " +
                 "Takes effect on the next run (press Play again / restart).")]
        public StartingCompanion[] StartingCompanions = { new StartingCompanion { Kind = CompanionKind.Gunner, Level = 1 } };

        [Header("Kinh nghiệm lên cấp")]
        [Tooltip("Experience needed for each level-up. Element 0 = level 1 -> 2, element 1 = level 2 -> 3, and so on. " +
                 "Add more elements for more levels; after the last one each level needs Xp Growth After Table more.")]
        public int[] XpToLevelUp = DefaultXpTable();
        [Tooltip("Past the end of the table, every next level needs this much more experience than the previous one.")]
        [Min(0)] public int XpGrowthAfterTable = 11;

        [Header("Lên cấp: đệ tử / đồ")]
        [Tooltip("Every Nth level-up shows ITEMS instead of companions. 3 = level-ups 1,2 companions, 3 items, " +
                 "4,5 companions, 6 items... 0 = always companions. Chests always offer companions. " +
                 "The companions and items themselves: Assets/Resources/Upgrades (one asset each).")]
        [Min(0)] public int ItemChoiceEvery = 3;

        [Header("Thẻ đệ tử: ưu tiên bạn cặp hợp thể")]
        [Tooltip("When this many companion slots (or fewer) are still free, a new companion that completes a fusion pair " +
                 "with one you own (e.g. you have the Monkey: the Otter) comes up more often. 0 = off.")]
        [Min(0)] public int PartnerBoostFreeSlots = 2;
        [Tooltip("How much more often such a partner card comes up (4 = four times as often as any other card).")]
        [Min(1f)] public float PartnerWeight = 4f;
        [Tooltip("With only ONE free slot left, only offer new companions that complete a fusion pair with one you own, " +
                 "so the last slot never goes to a companion that can never fuse.")]
        public bool LastSlotPartnersOnly = true;

        [Header("Thẻ dự phòng (không còn gì để nhận / nâng)")]
        [Tooltip("When there are fewer real cards than places on the screen, these fill the rest. HP healed by the " +
                 "Recover card.")]
        [Min(0f)] public float FallbackHeal = 30f;
        [Tooltip("Team damage card: +this % damage for the hero and every companion, for the rest of the run. 0 = no card.")]
        [Min(0f)] public float FallbackMightPercent = 5f;
        [Tooltip("Magnet card: pulls every gem on the map at once.")]
        public bool FallbackMagnet = true;

        // Default table for the first 30 levels (the original formula, scaled by XpScale).
        // 0.7 = 30% less than the original curve: since every 3rd level-up is an item, companions still come often.
        const float XpScale = 0.7f;

        static int[] DefaultXpTable()
        {
            var table = new int[30];
            for (var level = 1; level <= table.Length; level++)
                table[level - 1] = Mathf.Max(3, Mathf.RoundToInt(XpScale * (5 + (level - 1) * 6 + Mathf.Max(0, level - 20) * 10)));
            return table;
        }

        // Experience needed to go from `level` to level + 1.
        public int XpRequired(int level)
        {
            var table = XpToLevelUp;
            if (table == null || table.Length == 0) return 5 + (level - 1) * 6;
            if (level <= table.Length) return Mathf.Max(1, table[level - 1]);
            return Mathf.Max(1, table[table.Length - 1] + (level - table.Length) * XpGrowthAfterTable);
        }

        [Header("Hero chết")]
        [Tooltip("Length of the death animation (seconds): a hop and white flash, the hero falls over, blinks and fades out. " +
                 "Joystick / keys stop moving the hero from the moment of death.")]
        [Min(0.1f)] public float DeathDuration = 1.2f;
        [Tooltip("Wait after the death animation before the Game Over popup shows (seconds).")]
        [Min(0f)] public float GameOverDelay = 0.6f;

        [Header("Hồi sinh (popup khi hero chết)")]
        [Tooltip("After the death animation, offer to revive (gems or a rewarded ad) before Game Over.")]
        public bool ReviveEnabled = true;
        [Tooltip("Gems paid to revive.")]
        [Min(0)] public int ReviveGemCost = 150;
        [Tooltip("Revives allowed per run (gems and ads together). 0 = no revive.")]
        [Min(0)] public int MaxRevivesPerRun = 1;
        [Tooltip("Offer the rewarded-ad button too.")]
        public bool ReviveByAd = true;
        [Tooltip("HP after reviving, as a fraction of max HP (1 = full).")]
        [Range(0.05f, 1f)] public float ReviveHpFraction = 1f;
        [Tooltip("Seconds the hero cannot be hurt after reviving.")]
        [Min(0f)] public float ReviveInvulnerableSeconds = 2.5f;
        [Tooltip("Enemies within this distance of the hero (world units) are pushed away when he revives (not the boss). " +
                 "Enemy bullets are cleared too. 0 = nothing pushed.")]
        [Min(0f)] public float RevivePushRadius = 5f;
        [Tooltip("Speed the revive push gives them (world units / second, fades like a knockback).")]
        [Min(0f)] public float RevivePushSpeed = 14f;

        [Header("Dấu hiệu hero")]
        [Tooltip("Size of the triangle over the hero's head (world units).")]
        [Min(0f)] public float MarkerSize = 0.3f;
        [Tooltip("Height of the triangle above the hero's center (the head top is at ~0.85).")]
        public float MarkerHeight = 1.02f;
        [Tooltip("Color of the triangle over the hero's head (the art is white, so this is the exact color).")]
        public Color MarkerTint = new Color(0.18f, 0.545f, 1f); // #2E8BFF

        [Header("Chữ bay trên đầu hero")]
        [Tooltip("Font size of the texts that float up over the hero (e.g. the pig's gift). In UI pixels on a 1080-wide screen.")]
        [Min(8f)] public float FloatTextSize = 60f;
        [Tooltip("How long a text stays (seconds).")]
        [Min(0.1f)] public float FloatTextDuration = 1.4f;
        [Tooltip("How far it floats up during that time (world units).")]
        public float FloatTextRise = 1.1f;
        [Tooltip("Where it appears, above the hero's center (world units).")]
        public float FloatTextHeight = 1.3f;
        [Tooltip("Space between texts shown at the same time, in text heights (1 = one line), so they don't overlap.")]
        [Min(0f)] public float FloatTextLineSpacing = 1.05f;
        [Tooltip("Black border around the letters (0 = none, 0.3 = thick). Too high eats into the letters: raise Float Text Thickness with it.")]
        [Range(0f, 1f)] public float FloatTextOutlineWidth = 0.3f;
        public Color FloatTextOutlineColor = new Color(0.08f, 0.08f, 0.08f, 1f);
        [Tooltip("Makes the letters fatter (positive) or thinner (negative). Helps when the outline is thick.")]
        [Range(-1f, 1f)] public float FloatTextThickness = 0.15f;

        [Header("Số sát thương")]
        [Tooltip("Height of one digit at scale 1 (world units). Every scale below multiplies this.")]
        [Min(0.05f)] public float NumberBaseHeight = 0.32f;
        [Tooltip("Color of the numbers when you hit a normal enemy.")]
        public Color EnemyNumberColor = Color.white;
        [Min(0.1f)] public float EnemyNumberScale = 1f;
        [Tooltip("Color of the number shown when the hero loses HP.")]
        public Color HurtNumberColor = new Color(1f, 0.22f, 0.2f);
        [Min(0.1f)] public float HurtNumberScale = 2f;
        [Tooltip("How long a number stays on screen (seconds).")]
        [Min(0.1f)] public float NumberLifetime = 0.6f;
        [Tooltip("Numbers appear at a random point within this distance of the hit (world units), in the fan above it. 0 = always on the hit point.")]
        [Min(0f)] public float NumberSpawnRadius = 0.35f;
        [Tooltip("Width of the fan above the hit that numbers appear in and fly out along (degrees). 180 = the whole upper half, 0 = straight up.")]
        [Range(0f, 360f)] public float NumberSpreadDegrees = 180f;
        [Tooltip("Start speed of a number flying away from the hit (world units / second).")]
        [Min(0f)] public float NumberFlySpeed = 2.2f;
        [Tooltip("How fast the number slows down (higher = stops sooner). 0 = constant speed.")]
        [Min(0f)] public float NumberFlyDrag = 3f;
        [Tooltip("Lift added to every number at the start (world units up), so it starts above the enemy's center.")]
        public float NumberStartLift = 0.3f;
        [Tooltip("Numbers for damage the hero takes fly at this fraction of the speed above.")]
        [Min(0f)] public float HurtNumberSpeedScale = 0.6f;

        public static PlayerTuning LoadOrDefault()
        {
            var tuning = Resources.Load<PlayerTuning>("PlayerTuning");
            return tuning != null ? tuning : CreateInstance<PlayerTuning>();
        }
    }
}
