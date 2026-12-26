using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    public enum ChoiceKind { Companion, Item, Chest }

    public sealed class LevelUpData
    {
        public string Title;
        public ChoiceKind Kind;
        public IReadOnlyList<UpgradeOption> Options;
        public Action<int> OnPick;
        public IReadOnlyList<OwnedPick> OwnedCompanions; // picked so far, shown in the trays above the cards
        public IReadOnlyList<OwnedPick> OwnedItems;
    }

    // Level-up and chest reward screen: up to 3 upgrade cards. Each kind of screen (companions, items, chest)
    // has its own title color and hint. Cards: every companion card looks the same, only fusion cards have the chest
    // theme's card colors; item cards have their own. Edit "Themes" on the prefab.
    public sealed class LevelUpPopup : BasePopup
    {
        [Serializable]
        public struct Theme
        {
            public Color TitleColor;
            [Tooltip("Full-screen darkening behind the cards.")]
            public Color DimColor;
            public Color CardColor;
            [Tooltip("Bar at the top of each card, behind the name.")]
            public Color HeaderColor;
            [Tooltip("Tag at the top right corner of a card (NEW! / FUSION!); the text on it is white.")]
            public Color TagColor;
            [TextArea] public string Hint;
        }

        [SerializeField] TextMeshProUGUI title;
        [SerializeField] UpgradeCardView[] cards;
        [Tooltip("Offset between cards. (0, -340) stacks them vertically (portrait); (480, 0) puts them side by side.")]
        [SerializeField] Vector2 cardStep = new Vector2(0f, -340f);
        [Tooltip("Position of the middle of the card group.")]
        [SerializeField] Vector2 cardsCenter = new Vector2(0f, -80f);
        [SerializeField] Image dim;
        [SerializeField] TextMeshProUGUI hint;
        [Tooltip("Trays above the cards: companions and items picked so far.")]
        [SerializeField] OwnedTrayView companionTray;
        [SerializeField] OwnedTrayView itemTray;
        [Tooltip("Window about one fusion, opened by tapping a recipe under a card. Made by \"Survivor/Setup Fusion Detail\".")]
        [SerializeField] FusionDetailView fusionDetail;

        [Header("Themes")]
        [SerializeField] Theme companionTheme = new Theme
        {
            TitleColor = new Color(0.45f, 0.9f, 1f),
            DimColor = new Color(0.02f, 0.08f, 0.18f, 0.82f),
            CardColor = new Color(0.1f, 0.14f, 0.23f, 0.97f),
            HeaderColor = new Color(0.16f, 0.32f, 0.54f),
            TagColor = new Color(0.67f, 0.19f, 0.22f),
            Hint = "Chiêu mộ đệ tử mới hoặc nâng cấp đệ tử đang có"
        };
        [SerializeField] Theme itemTheme = new Theme
        {
            TitleColor = new Color(1f, 0.78f, 0.25f),
            DimColor = new Color(0.16f, 0.07f, 0.0f, 0.84f),
            CardColor = new Color(0.28f, 0.18f, 0.1f, 0.97f),
            HeaderColor = new Color(0.61f, 0.37f, 0.11f),
            TagColor = new Color(0.67f, 0.19f, 0.22f),
            Hint = "Chọn 1 món đồ: tăng chỉ số vĩnh viễn cho hero"
        };
        [Tooltip("Chest screen (title, darkening) and the card colors of every fusion card, on any screen.")]
        [SerializeField] Theme chestTheme = new Theme
        {
            TitleColor = new Color(1f, 0.85f, 0.3f),
            DimColor = new Color(0.12f, 0.02f, 0.16f, 0.82f),
            CardColor = new Color(0.19f, 0.12f, 0.24f, 0.97f),
            HeaderColor = new Color(0.42f, 0.24f, 0.55f),
            TagColor = new Color(0.78f, 0.43f, 0.08f),
            Hint = "Quà từ rương báu: chọn 1 đệ tử"
        };

        protected override void OnShow(object data)
        {
            CloseDetail();
            var d = (LevelUpData)data;
            var theme = d.Kind == ChoiceKind.Item ? itemTheme : d.Kind == ChoiceKind.Chest ? chestTheme : companionTheme;
            title.text = d.Title;
            title.color = theme.TitleColor;
            if (dim != null) dim.color = theme.DimColor;
            // Hint text per screen: Localization.csv (levelup.hint_*); Theme.Hint is no longer used.
            if (hint != null)
                hint.text = Loc.Get(d.Kind == ChoiceKind.Item ? "levelup.hint_items"
                    : d.Kind == ChoiceKind.Chest ? "levelup.hint_chest" : "levelup.hint_companions");

            if (companionTray != null) companionTray.Bind(d.OwnedCompanions);
            if (itemTray != null) itemTray.Bind(d.OwnedItems);

            var count = Mathf.Min(d.Options.Count, cards.Length);
            var start = cardsCenter - cardStep * ((count - 1) / 2f);
            for (var i = 0; i < cards.Length; i++)
            {
                var visible = i < count;
                cards[i].gameObject.SetActive(visible);
                TutorialTarget.Mark(cards[i].gameObject, TutorialTargets.LevelUpCard(i));
                if (!visible) continue;
                var index = i;
                var card = cards[i];
                cards[i].Bind(d.Options[i], i, () => d.OnPick(index), recipe => ShowDetail(card, recipe));
                var look = d.Options[i].IsFusion ? chestTheme : d.Kind == ChoiceKind.Item ? itemTheme : companionTheme;
                cards[i].ApplyTheme(look.CardColor, look.HeaderColor, look.TagColor);
                ((RectTransform)cards[i].transform).anchoredPosition = start + cardStep * i;
            }
            // Phones and tablets: cards are tapped, so none looks selected (a gamepad still highlights one when it moves).
            Highlight(Application.isMobilePlatform ? -1 : 0);
        }

        public bool DetailOpen => fusionDetail != null && fusionDetail.IsOpen;

        public void CloseDetail()
        {
            if (fusionDetail != null) fusionDetail.Hide();
        }

        void ShowDetail(UpgradeCardView card, FusionRecipe recipe)
        {
            // A tutorial is showing this card above its dark mask: the window would open under the mask.
            if (card.TryGetComponent<Canvas>(out var lifted) && lifted.overrideSorting) return;
            if (fusionDetail != null) fusionDetail.Show(recipe);
        }

        // Gamepad / arrow-key selection (-1 = none).
        public void Highlight(int index)
        {
            for (var i = 0; i < cards.Length; i++) cards[i].SetHighlighted(i == index);
        }
    }
}
