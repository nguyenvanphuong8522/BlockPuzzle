using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One gear square (Home > Trang bị): a slot around the hero or a piece in the inventory. Frame tinted by rarity,
    // the piece's picture, a small text (slot level "Lv 3" / rarity), a check mark when worn, a red dot when it can merge.
    public sealed class EquipItemView : MonoBehaviour
    {
        public TapButton Button;
        public Image Frame;
        public Image Icon;
        public TextMeshProUGUI Label;
        public GameObject WornMark;
        public GameObject MergeDot;

        public void Show(Sprite icon, Color frame, string label, bool worn, bool mergeable, bool empty = false)
        {
            Frame.color = frame;
            Icon.sprite = icon;
            Icon.enabled = icon != null;
            Icon.color = empty ? new Color(1f, 1f, 1f, 0.25f) : Color.white; // empty slot: faint picture of what goes there
            if (Label != null)
            {
                Label.text = label ?? "";
                Label.gameObject.SetActive(!string.IsNullOrEmpty(label));
            }
            if (WornMark != null) WornMark.SetActive(worn);
            if (MergeDot != null) MergeDot.SetActive(mergeable);
        }
    }
}
