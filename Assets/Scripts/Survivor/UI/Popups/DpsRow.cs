using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One line of the DPS table (DpsPopup): icon, name, DPS, total damage, and a bar showing the share of the best one.
    public sealed class DpsRow : MonoBehaviour
    {
        [SerializeField] Image icon;
        [SerializeField] TextMeshProUGUI nameText;
        [SerializeField] TextMeshProUGUI dpsText;
        [SerializeField] TextMeshProUGUI totalText;
        [Tooltip("Filled image behind the row: its width is this companion's damage compared with the best one.")]
        [SerializeField] Image bar;

        // retired = it left (used up by a fusion): shown dimmed. height = row height (rows shrink when there are many).
        public void Set(Sprite sprite, Color tint, string companionName, float dps, float total, float share,
            bool retired = false, float height = 100f)
        {
            var layout = GetComponent<LayoutElement>();
            if (layout != null) layout.preferredHeight = height;
            if (icon != null)
            {
                icon.sprite = sprite;
                icon.enabled = sprite != null;
                icon.color = retired ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
                icon.rectTransform.sizeDelta = Vector2.one * Mathf.Min(84f, height - 12f);
            }
            var textColor = retired ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
            nameText.color = textColor;
            totalText.color = textColor;
            dpsText.color = retired ? new Color(1f, 0.85f, 0.3f, 0.55f) : new Color(1f, 0.85f, 0.3f);
            nameText.text = companionName;
            dpsText.text = DpsFormat.Number(dps);
            totalText.text = DpsFormat.Number(total);
            if (bar != null)
            {
                var c = tint;
                c.a = 0.35f;
                bar.color = c;
                bar.fillAmount = Mathf.Clamp01(share);
            }
        }
    }

    // 1234 -> "1.2K", 2500000 -> "2.5M". The game's damage runs in the thousands, so the table stays narrow.
    public static class DpsFormat
    {
        public static string Number(float value)
        {
            if (value >= 1e9f) return (value / 1e9f).ToString("0.#") + "B";
            if (value >= 1e6f) return (value / 1e6f).ToString("0.#") + "M";
            if (value >= 1e4f) return (value / 1e3f).ToString("0.#") + "K";
            return Mathf.RoundToInt(value).ToString();
        }
    }
}
