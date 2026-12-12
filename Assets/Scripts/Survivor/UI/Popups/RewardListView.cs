using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // A row of rewards (icon + "x20" each), e.g. in the chapter rewards and the end-of-run screen. Put it on the
    // container (a HorizontalLayoutGroup); Template is an inactive child with an Image "Icon" and a TMP "Amount".
    public sealed class RewardListView : MonoBehaviour
    {
        [SerializeField] GameObject template;
        [SerializeField] Sprite gemIcon;
        [SerializeField] Sprite energyIcon;
        [SerializeField] Sprite goldIcon;
        [SerializeField] Sprite expIcon;
        [SerializeField] Sprite equipmentIcon;
        [Tooltip("Tint each item's own Image (its cell) by the reward kind, with the colours below.")]
        [SerializeField] bool tintByKind;
        [SerializeField] Color gemTint = new Color(0.55f, 0.78f, 1f);
        [SerializeField] Color energyTint = new Color(0.8f, 0.62f, 1f);
        [SerializeField] Color goldTint = new Color(1f, 0.82f, 0.45f);
        [SerializeField] Color expTint = new Color(0.55f, 0.95f, 0.85f);
        [SerializeField] Color equipmentTint = new Color(0.62f, 0.95f, 0.5f);

        readonly List<GameObject> items = new List<GameObject>();

        public void Set(IReadOnlyList<RewardItem> rewards) => Set(rewards, null);

        // format: the text under each icon from its amount (null = "x20"), e.g. "6600/h" for rates.
        public void Set(IReadOnlyList<RewardItem> rewards, System.Func<int, string> format)
        {
            template.SetActive(false);
            var count = rewards != null ? rewards.Count : 0;
            while (items.Count < count) items.Add(Instantiate(template, transform));
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var show = i < count && rewards[i] != null;
                item.SetActive(show);
                if (!show) continue;
                item.transform.Find("Icon").GetComponent<Image>().sprite = IconOf(rewards[i].Kind);
                if (tintByKind && item.TryGetComponent<Image>(out var cell)) cell.color = TintOf(rewards[i].Kind);
                item.transform.Find("Amount").GetComponent<TextMeshProUGUI>().text =
                    format != null ? format(rewards[i].Amount) : "x" + rewards[i].Amount;
            }
        }

        Color TintOf(RewardKind kind) => kind switch
        {
            RewardKind.Energy => energyTint,
            RewardKind.Gold => goldTint,
            RewardKind.Exp => expTint,
            RewardKind.Equipment => equipmentTint,
            _ => gemTint,
        };

        Sprite IconOf(RewardKind kind) => kind switch
        {
            RewardKind.Energy => energyIcon,
            RewardKind.Gold => goldIcon,
            RewardKind.Exp => expIcon != null ? expIcon : gemIcon,
            RewardKind.Equipment => equipmentIcon != null ? equipmentIcon : gemIcon,
            _ => gemIcon,
        };
    }
}
