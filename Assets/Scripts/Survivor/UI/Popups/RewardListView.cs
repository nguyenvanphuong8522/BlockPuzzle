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
                item.transform.Find("Amount").GetComponent<TextMeshProUGUI>().text =
                    format != null ? format(rewards[i].Amount) : "x" + rewards[i].Amount;
            }
        }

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
