using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One card of Home > Cửa hàng (a gem pack or a gold offer): amount on top, optional first-buy badge, picture,
    // name, price. Filled by ShopPage.
    public sealed class ShopCardView : MonoBehaviour
    {
        public TapButton Button;
        public Image Background;
        public TextMeshProUGUI Amount;
        [Tooltip("Orange first-purchase badge (gem packs).")]
        public GameObject Badge;
        public TextMeshProUGUI BadgeBonus;
        public Image Icon;
        public TextMeshProUGUI Name;
        public TextMeshProUGUI Price;
        [Tooltip("Gem icon left of the price (gold offers paid with gems).")]
        public Image PriceIcon;
        [Tooltip("Red dot: a free offer is ready.")]
        public GameObject Dot;
    }
}
