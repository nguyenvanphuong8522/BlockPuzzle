using TMPro;
using UnityEngine;
using VContainer;

namespace Survivor
{
    // Home > Trang bị: the current hero in the middle, ATK and HP above it, an info button on the right that opens the
    // detail panel (every stat). Stats = PlayerTuning + talents (TalentService).
    public sealed class HeroPage : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI atkText;
        [SerializeField] TextMeshProUGUI hpText;
        [SerializeField] TextMeshProUGUI heroName;
        [SerializeField] TapButton infoButton;

        [Header("Chi tiết")]
        [SerializeField] GameObject detailPanel;
        [Tooltip("Full-screen dark area behind the panel: tap = close.")]
        [SerializeField] TapButton detailBlocker;
        [SerializeField] TapButton detailClose;
        [Tooltip("Stat names, one per line.")]
        [SerializeField] TextMeshProUGUI detailNames;
        [Tooltip("Stat values, one per line (same order as the names).")]
        [SerializeField] TextMeshProUGUI detailValues;

        TalentService talents;
        readonly System.Text.StringBuilder names = new System.Text.StringBuilder(), values = new System.Text.StringBuilder();

        [Inject]
        public void Construct(TalentService talentService)
        {
            talents = talentService;
            talents.Changed += Refresh;
            Loc.Changed += Refresh;
            if (infoButton != null) infoButton.OnPressed = () => ShowDetails(!detailPanel.activeSelf);
            if (detailBlocker != null) detailBlocker.OnPressed = () => ShowDetails(false);
            if (detailClose != null) detailClose.OnPressed = () => ShowDetails(false);
        }

        void OnEnable()
        {
            if (detailPanel != null) detailPanel.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            if (talents != null) talents.Changed -= Refresh;
            Loc.Changed -= Refresh;
        }

        void ShowDetails(bool show)
        {
            if (detailPanel == null) return;
            detailPanel.SetActive(show);
            if (show) Refresh();
        }

        void Refresh()
        {
            if (talents == null) return;
            atkText.text = Mathf.RoundToInt(talents.HeroAtk).ToString();
            hpText.text = Mathf.RoundToInt(talents.HeroMaxHp).ToString();
            if (heroName != null) heroName.text = Loc.Get("hero.name");
            if (detailNames == null || detailValues == null || !detailPanel.activeSelf) return;
            // Rows in HeroStats.DetailOrder; names and formats come from HeroStats.
            names.Clear();
            values.Clear();
            foreach (var stat in HeroStats.DetailOrder)
            {
                if (names.Length > 0)
                {
                    names.Append('\n');
                    values.Append('\n');
                }
                names.Append(HeroStats.Name(stat));
                values.Append(HeroStats.Format(stat, talents.Hero(stat)));
            }
            detailNames.text = names.ToString();
            detailValues.text = values.ToString();
        }
    }
}
