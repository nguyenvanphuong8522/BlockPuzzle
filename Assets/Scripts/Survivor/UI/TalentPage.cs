using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    // Home > Cường hóa: the talent path, built at runtime from the templates (bottom = level 1, scrolls up).
    // Left column = the level's nodes (bought in order with gold), diamond in the middle = the level (green up to the
    // player's level), right = the level's milestone. Tapping a node / milestone opens the tooltip above it
    // (name, value, description, unlock button with the gold cost). Rules and numbers: TalentService / TalentSettings.
    public sealed class TalentPage : MonoBehaviour
    {
        [Header("Đường")]
        [SerializeField] ScrollRect scroll;
        [SerializeField] RectTransform content;
        [SerializeField] TalentNodeView nodeTemplate;
        [SerializeField] TalentNodeView milestoneTemplate;
        [Tooltip("Diamond with the level number (a TMP_Text child).")]
        [SerializeField] RectTransform markerTemplate;
        [Tooltip("Vertical line behind the nodes (gray) and its filled part (bought).")]
        [SerializeField] RectTransform lineBack;
        [SerializeField] RectTransform lineFill;
        [Tooltip("Horizontal line from the column to a milestone.")]
        [SerializeField] Image branchTemplate;
        [SerializeField] TextMeshProUGUI totalsText;

        [Header("Bố cục")]
        [SerializeField] float columnX = -220f;
        [SerializeField] float markerX = 0f;
        [SerializeField] float milestoneX = 250f;
        [SerializeField] float nodeSpacing = 190f;
        [Tooltip("Extra space between two levels.")]
        [SerializeField] float levelGap = 70f;
        [SerializeField] float padding = 140f;

        [Header("Màu")]
        [SerializeField] Color ownedColor = new Color(0.46f, 0.76f, 0.43f);
        [SerializeField] Color availableColor = new Color(1f, 0.72f, 0.15f);
        [SerializeField] Color lockedColor = new Color(0.43f, 0.47f, 0.57f);
        [SerializeField] Color milestoneOwnedColor = new Color(1f, 0.78f, 0.2f);
        [SerializeField] Color lockedIconColor = new Color(0.68f, 0.72f, 0.79f);
        [SerializeField] Color reachedMarkerColor = new Color(0.43f, 0.77f, 0.49f);
        [SerializeField] Color futureMarkerColor = new Color(0.49f, 0.53f, 0.62f);
        [SerializeField] Color branchOwnedColor = new Color(1f, 0.55f, 0.15f);
        [SerializeField] Color branchColor = new Color(0.43f, 0.47f, 0.57f);

        [Header("Icon")]
        [SerializeField] Sprite atkIcon;
        [SerializeField] Sprite hpIcon;
        [SerializeField] Sprite defenseIcon;
        [SerializeField, FormerlySerializedAs("regenIcon")] Sprite healIcon;
        [SerializeField] Sprite critIcon;
        [SerializeField] Sprite critDamageIcon;

        [Header("Bảng thông tin")]
        [SerializeField] RectTransform tooltip;
        [Tooltip("Transparent full-screen area behind the tooltip: tap = close.")]
        [SerializeField] TapButton tooltipBlocker;
        [SerializeField] TextMeshProUGUI tipTitle;
        [SerializeField] TextMeshProUGUI tipValue;
        [SerializeField] TextMeshProUGUI tipDesc;
        [SerializeField] TextMeshProUGUI tipStatus;
        [SerializeField] TapButton tipButton;
        [SerializeField] Image tipButtonBackground;
        [SerializeField] TextMeshProUGUI tipCost;
        [SerializeField] Color buttonColor = new Color(1f, 0.72f, 0.15f);
        [SerializeField] Color buttonDisabledColor = new Color(0.45f, 0.45f, 0.5f);

        TalentService talents;
        GoldService gold;
        readonly List<TalentNodeView> nodes = new List<TalentNodeView>();
        readonly List<RectTransform> markers = new List<RectTransform>();
        readonly Dictionary<int, TalentNodeView> milestoneViews = new Dictionary<int, TalentNodeView>();
        readonly Dictionary<int, Image> branches = new Dictionary<int, Image>();
        readonly Dictionary<int, Tween> pulses = new Dictionary<int, Tween>();
        int builtCount = -1, builtMilestones = -1;
        int selectedNode = -1, selectedMilestone = -1;
        bool ignoreScroll;

        [Inject]
        public void Construct(TalentService talentService, GoldService goldService)
        {
            talents = talentService;
            gold = goldService;
            talents.Changed += Refresh;
            gold.Changed += Refresh;
            Loc.Changed += Refresh;
            if (tooltipBlocker != null) tooltipBlocker.OnPressed = HideTooltip;
            if (tipButton != null) tipButton.OnPressed = Buy;
            if (scroll != null) scroll.onValueChanged.AddListener(_ => { if (!ignoreScroll) HideTooltip(); });
        }

        void OnEnable()
        {
            if (talents == null) return;
            HideTooltip();
            Build();
            Refresh();
            ScrollToNext();
        }

        void OnDestroy()
        {
            if (talents != null) talents.Changed -= Refresh;
            if (gold != null) gold.Changed -= Refresh;
            Loc.Changed -= Refresh;
            foreach (var t in pulses.Values) t?.Kill();
        }

        // ---- Layout ----

        float LevelHeight => talents.PerLevel * nodeSpacing + levelGap;
        float NodeY(int node) => padding + (talents.NodeLevel(node) - 1) * LevelHeight + node % talents.PerLevel * nodeSpacing;
        float LevelY(int level) => padding + (level - 1) * LevelHeight + (talents.PerLevel - 1) * nodeSpacing * 0.5f;

        void Build()
        {
            if (builtCount == talents.NodeCount && builtMilestones == talents.MilestoneCount) return;
            foreach (var n in nodes) Destroy(n.gameObject);
            foreach (var m in markers) Destroy(m.gameObject);
            foreach (var m in milestoneViews.Values) Destroy(m.gameObject);
            foreach (var b in branches.Values) Destroy(b.gameObject);
            foreach (var t in pulses.Values) t?.Kill();
            nodes.Clear();
            markers.Clear();
            milestoneViews.Clear();
            branches.Clear();
            pulses.Clear();
            builtCount = talents.NodeCount;
            builtMilestones = talents.MilestoneCount;

            nodeTemplate.gameObject.SetActive(false);
            milestoneTemplate.gameObject.SetActive(false);
            markerTemplate.gameObject.SetActive(false);
            branchTemplate.gameObject.SetActive(false);

            var height = padding * 2f + (talents.Levels - 1) * LevelHeight + (talents.PerLevel - 1) * nodeSpacing;
            content.sizeDelta = new Vector2(content.sizeDelta.x, height);
            lineBack.anchoredPosition = new Vector2(columnX, padding);
            lineBack.sizeDelta = new Vector2(lineBack.sizeDelta.x, Mathf.Max(0f, height - padding * 2f));
            lineFill.anchoredPosition = new Vector2(columnX, padding);

            for (var level = 1; level <= talents.Levels; level++)
            {
                var y = LevelY(level);
                var m = talents.MilestoneAt(level);
                if (m >= 0)
                {
                    var branch = Instantiate(branchTemplate, content);
                    var rt = branch.rectTransform;
                    rt.anchoredPosition = new Vector2((columnX + milestoneX) * 0.5f, y);
                    rt.sizeDelta = new Vector2(milestoneX - columnX, rt.sizeDelta.y);
                    branch.gameObject.SetActive(true);
                    branches[m] = branch;
                }
                var marker = Instantiate(markerTemplate, content);
                marker.anchoredPosition = new Vector2(markerX, y);
                marker.GetComponentInChildren<TMP_Text>().text = level.ToString();
                marker.gameObject.SetActive(true);
                markers.Add(marker);
                if (m >= 0)
                {
                    var view = Instantiate(milestoneTemplate, content);
                    ((RectTransform)view.transform).anchoredPosition = new Vector2(milestoneX, y);
                    view.Icon.sprite = IconOf(talents.Milestone(m).Stat);
                    var index = m;
                    view.Button.OnPressed = () => SelectMilestone(index);
                    view.gameObject.SetActive(true);
                    milestoneViews[m] = view;
                }
            }
            for (var i = 0; i < talents.NodeCount; i++)
            {
                var view = Instantiate(nodeTemplate, content);
                ((RectTransform)view.transform).anchoredPosition = new Vector2(columnX, NodeY(i));
                view.Icon.sprite = IconOf(talents.NodeStat(i));
                var index = i;
                view.Button.OnPressed = () => SelectNode(index);
                view.gameObject.SetActive(true);
                nodes.Add(view);
            }
            // Drawing order: lines, markers, milestones, nodes (nodes on top of the line).
            lineBack.SetAsFirstSibling();
            lineFill.SetSiblingIndex(1);
        }

        Sprite IconOf(HeroStat stat) => stat switch
        {
            HeroStat.Atk => atkIcon,
            HeroStat.Hp => hpIcon,
            HeroStat.Defense => defenseIcon,
            HeroStat.CritChance => critIcon,
            HeroStat.CritDamage => critDamageIcon,
            _ => healIcon,
        };

        void ScrollToNext()
        {
            if (scroll == null || talents.NodeCount == 0) return;
            Canvas.ForceUpdateCanvases();
            var target = NodeY(Mathf.Min(talents.OwnedNodes, talents.NodeCount - 1));
            var view = scroll.viewport != null ? scroll.viewport.rect.height : ((RectTransform)scroll.transform).rect.height;
            var range = content.rect.height - view;
            ignoreScroll = true;
            scroll.verticalNormalizedPosition = range <= 0f ? 0f : Mathf.Clamp01((target - view * 0.4f) / range);
            scroll.velocity = Vector2.zero;
            ignoreScroll = false;
        }

        // ---- State ----

        void Refresh()
        {
            if (talents == null || !isActiveAndEnabled) return;
            Build();
            var owned = talents.OwnedNodes;
            lineFill.sizeDelta = new Vector2(lineFill.sizeDelta.x, owned <= 0 ? 0f : NodeY(owned - 1) - padding);
            for (var i = 0; i < nodes.Count; i++)
            {
                var check = talents.CheckNode(i);
                Paint(nodes[i], check, false, i);
            }
            foreach (var pair in milestoneViews)
            {
                var check = talents.CheckMilestone(pair.Key);
                Paint(pair.Value, check, true, -1 - pair.Key);
                branches[pair.Key].color = check == TalentUnlockResult.AlreadyOwned ? branchOwnedColor : branchColor;
            }
            for (var l = 0; l < markers.Count; l++)
            {
                var level = l + 1;
                var reached = talents.PlayerLevel >= level;
                markers[l].GetComponent<Image>().color = reached ? reachedMarkerColor : futureMarkerColor;
                markers[l].localScale = Vector3.one * (level == talents.PlayerLevel ? 1.2f : 1f);
            }
            if (totalsText != null)
                totalsText.text = string.Join("   ",
                    HeroStats.FormatBonus(HeroStat.Atk, talents.Total(HeroStat.Atk)),
                    HeroStats.FormatBonus(HeroStat.Hp, talents.Total(HeroStat.Hp)),
                    HeroStats.FormatBonus(HeroStat.Defense, talents.Total(HeroStat.Defense)),
                    HeroStats.FormatBonus(HeroStat.HealBonus, talents.Total(HeroStat.HealBonus)));
            if (tooltip != null && tooltip.gameObject.activeSelf) FillTooltip();
        }

        // key: node index, or -1 - milestone index (for its pulse tween).
        void Paint(TalentNodeView view, TalentUnlockResult check, bool milestone, int key)
        {
            var owned = check == TalentUnlockResult.AlreadyOwned;
            // The next thing to buy: yellow (also when gold is missing, so the player sees what comes next).
            var next = check == TalentUnlockResult.Ok || check == TalentUnlockResult.NoGold;
            view.Background.color = owned ? (milestone ? milestoneOwnedColor : ownedColor) : next ? availableColor : lockedColor;
            view.Icon.color = owned || next ? Color.white : lockedIconColor;
            if (view.Lock != null) view.Lock.SetActive(!owned && !next);
            var canBuy = check == TalentUnlockResult.Ok;
            pulses.TryGetValue(key, out var pulse);
            if (canBuy && pulse == null)
            {
                view.transform.localScale = Vector3.one;
                pulses[key] = view.transform.DOScale(1.08f, 0.55f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine)
                    .SetUpdate(true).SetLink(view.gameObject);
            }
            else if (!canBuy && pulse != null)
            {
                pulse.Kill();
                pulses.Remove(key);
                view.transform.localScale = Vector3.one;
            }
        }

        // ---- Tooltip ----

        void SelectNode(int node)
        {
            selectedNode = node;
            selectedMilestone = -1;
            ShowTooltip((RectTransform)nodes[node].transform);
        }

        void SelectMilestone(int index)
        {
            selectedMilestone = index;
            selectedNode = -1;
            ShowTooltip((RectTransform)milestoneViews[index].transform);
        }

        void ShowTooltip(RectTransform target)
        {
            if (tooltip == null) return;
            tooltip.gameObject.SetActive(true);
            if (tooltipBlocker != null) tooltipBlocker.gameObject.SetActive(true);
            FillTooltip();
            Canvas.ForceUpdateCanvases();
            // Above the target, kept inside the page; under it when there is no room above.
            var page = (RectTransform)tooltip.parent;
            var local = (Vector2)page.InverseTransformPoint(target.position);
            var half = target.rect.height * 0.5f + 16f;
            var size = tooltip.rect.size;
            var rect = page.rect;
            var x = Mathf.Clamp(local.x, rect.xMin + size.x * 0.5f + 20f, rect.xMax - size.x * 0.5f - 20f);
            var above = local.y + half + size.y < rect.yMax - 330f;
            tooltip.pivot = new Vector2(0.5f, above ? 0f : 1f);
            tooltip.anchoredPosition = new Vector2(x, local.y + (above ? half : -half));
            tooltip.DOKill();
            tooltip.localScale = Vector3.one * 0.85f;
            tooltip.DOScale(1f, 0.15f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(tooltip.gameObject);
        }

        void HideTooltip()
        {
            selectedNode = selectedMilestone = -1;
            if (tooltip != null) tooltip.gameObject.SetActive(false);
            if (tooltipBlocker != null) tooltipBlocker.gameObject.SetActive(false);
        }

        void FillTooltip()
        {
            HeroStat stat;
            float value;
            int cost, level;
            TalentUnlockResult check;
            if (selectedNode >= 0)
            {
                stat = talents.NodeStat(selectedNode);
                value = talents.NodeValue(selectedNode);
                cost = talents.NodeCost(selectedNode);
                level = talents.NodeLevel(selectedNode);
                check = talents.CheckNode(selectedNode);
            }
            else if (selectedMilestone >= 0)
            {
                var m = talents.Milestone(selectedMilestone);
                stat = m.Stat;
                value = m.Value;
                cost = m.Cost;
                level = m.Level;
                check = talents.CheckMilestone(selectedMilestone);
            }
            else return;

            tipTitle.text = selectedMilestone >= 0
                ? Loc.Format("talent.milestone_title", Loc.Get(HeroStats.NameKey(stat)))
                : Loc.Get(HeroStats.NameKey(stat));
            tipValue.text = HeroStats.FormatBonus(stat, value);
            tipDesc.text = Loc.Get(HeroStats.DescKey(stat));
            var showButton = check == TalentUnlockResult.Ok || check == TalentUnlockResult.NoGold;
            tipButton.gameObject.SetActive(showButton);
            tipCost.text = "x " + cost;
            tipCost.color = gold.CanPay(cost) ? Color.white : new Color(0.88f, 0.47f, 0.43f);
            tipButtonBackground.color = check == TalentUnlockResult.Ok ? buttonColor : buttonDisabledColor;
            tipStatus.gameObject.SetActive(!showButton);
            tipStatus.text = check switch
            {
                TalentUnlockResult.AlreadyOwned => Loc.Get("talent.owned"),
                TalentUnlockResult.LevelTooLow => Loc.Format("talent.need_level", level),
                TalentUnlockResult.RowNotDone => Loc.Format("talent.need_row", level),
                TalentUnlockResult.NotNext => Loc.Get("talent.need_previous"),
                _ => "",
            };
        }

        void Buy()
        {
            TalentNodeView view = null;
            TalentUnlockResult result;
            if (selectedNode >= 0)
            {
                view = nodes[selectedNode];
                result = talents.TryBuyNode(selectedNode);
            }
            else if (selectedMilestone >= 0)
            {
                view = milestoneViews[selectedMilestone];
                result = talents.TryBuyMilestone(selectedMilestone);
            }
            else return;

            if (result == TalentUnlockResult.NoGold)
            {
                tipCost.transform.DOKill(true);
                tipCost.transform.DOShakePosition(0.3f, new Vector3(12f, 0f, 0f), 20).SetUpdate(true).SetLink(tipCost.gameObject);
                return;
            }
            if (result != TalentUnlockResult.Ok) return;
            HideTooltip();
            view.transform.DOKill(true);
            view.transform.localScale = Vector3.one;
            view.transform.DOPunchScale(Vector3.one * 0.35f, 0.35f, 8).SetUpdate(true).SetLink(view.gameObject);
        }
    }
}
