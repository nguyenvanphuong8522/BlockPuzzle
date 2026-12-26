using UnityEngine;

namespace Survivor
{
    // Fusion of the mace pig and the monk: taps the wooden fish like the monk (the fields inherited from MonkData:
    // golden rings from the hero, with the pig's hard knockback), plus the ultimate "Ngũ Chỉ Sơn": a giant golden
    // palm falls from the sky onto the thickest crowd and slams it.
    [CreateAssetMenu(menuName = "Survivor/Companion/Phật Tổ Như Lai (hợp thể)", fileName = "Buddha")]
    public sealed class BuddhaData : MonkData
    {
        [Header("Tuyệt chiêu: Ngũ Chỉ Sơn")]
        [Tooltip("Seconds between two palms.")]
        [Min(1f)] public float UltCooldown = 18f;
        [Tooltip("Seconds after it joins before the first palm.")]
        [Min(0f)] public float UltFirstDelay = 5f;
        [Tooltip("The palm looks for the thickest crowd within this distance of the hero.")]
        [Min(1f)] public float UltRange = 9f;
        [Tooltip("Radius of the slam (world units): every enemy inside is hit.")]
        [Min(0.3f)] public float PalmRadius = 2.6f;
        [Tooltip("Warning time: the palm's shadow darkens on the ground for this long before it falls (seconds).")]
        [Min(0f)] public float WarnTime = 1f;
        [Tooltip("Time the palm takes to fall from the sky (seconds).")]
        [Min(0.05f)] public float DropTime = 0.22f;
        [Tooltip("How long the palm stays pressed on the ground after the slam before it fades (seconds).")]
        [Min(0f)] public float HoldTime = 0.6f;
        [Tooltip("Damage of the slam to every enemy under it.")]
        [Min(0f)] public float SlamDamage = 2200f;
        [Tooltip("Pushback away from the center.")]
        [Min(0f)] public float SlamKnockback = 6f;
        [Tooltip("Screen shake when it lands: how far the camera jolts (world units, 0 = none).")]
        [Min(0f)] public float ScreenShake = 0.6f;
        [Tooltip("How long the shake lasts, fading out (seconds).")]
        [Min(0f)] public float ShakeDuration = 0.6f;

        [Header("Tuyệt chiêu: nứt đất")]
        [Tooltip("Cracks spread on the ground from where the palm lands.")]
        public bool GroundCrack = true;
        [Tooltip("Number of main cracks around the center.")]
        [Range(3, 16)] public int CrackBranches = 9;
        [Tooltip("Length of a main crack, times Palm Radius.")]
        [Min(0.2f)] public float CrackLength = 1.25f;
        [Tooltip("Width of a crack at the center (world units); it thins toward the tip.")]
        [Min(0.01f)] public float CrackWidth = 0.26f;
        [Tooltip("Chance (0-1) that a segment splits off a side crack.")]
        [Range(0f, 1f)] public float CrackForkChance = 0.45f;
        [Tooltip("Time the cracks take to spread to full length (seconds).")]
        [Min(0.01f)] public float CrackSpreadTime = 0.18f;
        [Tooltip("How long the cracks stay on the ground after the slam, fading out at the end (seconds).")]
        [Min(0.1f)] public float CrackDuration = 3f;
        [Tooltip("Height / width of the cracked area (the ground is seen at an angle, like the shadow).")]
        [Range(0.3f, 1f)] public float CrackSquash = 0.65f;
        public Color CrackColor = new Color(0.1f, 0.06f, 0.03f, 1f);
        [Tooltip("Golden light shining from inside the cracks right after the slam.")]
        public Color CrackGlowColor = new Color(1f, 0.85f, 0.35f, 0.9f);
        [Tooltip("How long the golden light lasts (seconds).")]
        [Min(0f)] public float CrackGlowTime = 0.8f;
        [Tooltip("Dark dent under the palm (size times Palm Radius, 0 = none).")]
        [Min(0f)] public float CraterSize = 0.5f;
        public Color CraterColor = new Color(0.18f, 0.11f, 0.05f, 0.55f);

        [Header("Tuyệt chiêu: hình")]
        [Tooltip("On = the palm picture is sized so the hand covers the hit circle (Palm Radius) exactly. Off = use Palm Size.")]
        public bool PalmFitsRadius = true;
        [Tooltip("Height of the palm picture (world units) when Palm Fits Radius is off.")]
        [Min(0.5f)] public float PalmSize = 5f;
        [Tooltip("How high above the target the palm starts its fall (world units).")]
        [Min(0f)] public float DropHeight = 7f;
        public Color ShadowColor = new Color(0f, 0f, 0f, 0.45f);
        [Tooltip("Golden ring around the target while it warns.")]
        public Color WarnRingColor = new Color(1f, 0.82f, 0.3f, 0.9f);
        [Tooltip("Golden shockwave when it lands.")]
        public Color SlamColor = new Color(1f, 0.85f, 0.35f, 1f);

        [Header("Thanh hồi chiêu tuyệt chiêu")]
        [Tooltip("Countdown bar under it, like the Monkey King's (world units). Width 0 = hidden.")]
        [Min(0f)] public float BarWidth = 0.8f;
        [Min(0.02f)] public float BarHeight = 0.09f;
        [Tooltip("Height of the bar relative to its feet (negative = below the feet).")]
        public float BarOffsetY = -0.12f;
        [Min(0f)] public float BarOutline = 0.02f;
        public Color BarColor = new Color(1f, 0.8f, 0.25f);
        public Color BarBackground = new Color(0.15f, 0.15f, 0.15f, 0.85f);
        [Tooltip("Bar color while the palm is ready / falling (blinks).")]
        public Color BarReadyColor = new Color(1f, 0.97f, 0.7f);

        public override CompanionKind Kind => CompanionKind.Buddha;
        public override Companion Create() => new BuddhaCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return base.AttackPerSecond(level) + SlamDamage / UltCooldown;
        }
    }
}
