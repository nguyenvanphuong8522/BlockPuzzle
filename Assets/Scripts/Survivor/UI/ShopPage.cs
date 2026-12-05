using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    // Home > Cửa hàng: a scrolling page with the "Ngọc" section (gem packs, real money through IStorePurchaser, x2
    // badge on the first purchase) and the "Vàng" section (patrol gold paid at once: free with a cooldown, or for
    // gems). Cards are copied from the two templates at runtime, one per ShopSettings entry. Rules: ShopService.
    public sealed class ShopPage : MonoBehaviour
    {
        [SerializeField] ScrollRect scroll;
        [Tooltip("Grid the gem pack cards go in.")]
        [SerializeField] RectTransform gemGrid;
        [Tooltip("Grid the gold offer cards go in.")]
        [SerializeField] RectTransform goldGrid;
        [SerializeField] ShopCardView gemTemplate;
        [SerializeField] ShopCardView goldTemplate;
        [Tooltip("Short line at the bottom after a purchase (fades out).")]
        [SerializeField] TextMeshProUGUI message;
        [SerializeField, Min(0.1f)] float messageTime = 2f;

        [Header("Hình")]
        [Tooltip("Picture of each gem pack, in ShopSettings order (the last one is reused when there are more packs).")]
        [SerializeField] Sprite[] gemIcons = new Sprite[0];
        [Tooltip("Picture of each gold offer, in ShopSettings order.")]
        [SerializeField] Sprite[] goldIcons = new Sprite[0];

        [Header("Màu")]
        [SerializeField] Color priceColor = Color.white;
        [SerializeField] Color cooldownColor = new Color(1f, 1f, 1f, 0.7f);
        [Tooltip("Multiplies the gold card color while the offer is on cooldown.")]
        [SerializeField] Color waitingCardTint = new Color(0.6f, 0.6f, 0.65f);

        ShopService shop;
        GemService gems;
        PopupController popups;
        readonly List<ShopCardView> gemCards = new List<ShopCardView>();
        readonly List<ShopCardView> goldCards = new List<ShopCardView>();
        Color goldCardColor = Color.white;
        float refreshTimer, messageTimer;

        [Inject]
        public void Construct(ShopService shopService, GemService gemService, PopupController popupController)
        {
            shop = shopService;
            gems = gemService;
            popups = popupController;
            shop.Changed += Refresh;
            Loc.Changed += Refresh;
        }

        void OnEnable()
        {
            if (shop == null) return;
            Build();
            Refresh();
            if (message != null) message.text = "";
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        void OnDestroy()
        {
            if (shop != null) shop.Changed -= Refresh;
            Loc.Changed -= Refresh;
        }

        void Update()
        {
            if (shop == null) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.5f;
                RefreshGold(); // cooldown clocks, patrol rate
            }
            if (messageTimer > 0f && message != null)
            {
                messageTimer -= Time.unscaledDeltaTime;
                message.alpha = Mathf.Clamp01(messageTimer / 0.4f);
            }
        }

        void Build()
        {
            if (gemCards.Count == shop.PackCount && goldCards.Count == shop.OfferCount) return;
            foreach (var c in gemCards) Destroy(c.gameObject);
            foreach (var c in goldCards) Destroy(c.gameObject);
            gemCards.Clear();
            goldCards.Clear();
            gemTemplate.gameObject.SetActive(false);
            goldTemplate.gameObject.SetActive(false);
            goldCardColor = goldTemplate.Background.color;
            for (var i = 0; i < shop.PackCount; i++)
            {
                var index = i;
                var card = Copy(gemTemplate, gemGrid, "Pack" + (i + 1));
                card.Icon.sprite = Pick(gemIcons, i);
                card.Button.OnPressed = () => BuyPack(index);
                gemCards.Add(card);
            }
            for (var i = 0; i < shop.OfferCount; i++)
            {
                var index = i;
                var card = Copy(goldTemplate, goldGrid, "Gold" + (i + 1));
                card.Icon.sprite = Pick(goldIcons, i);
                card.Button.OnPressed = () => BuyGold(index);
                goldCards.Add(card);
            }
        }

        static ShopCardView Copy(ShopCardView template, RectTransform parent, string name)
        {
            var card = Instantiate(template, parent);
            card.name = name;
            card.gameObject.SetActive(true);
            return card;
        }

        static Sprite Pick(Sprite[] sprites, int i) =>
            sprites == null || sprites.Length == 0 ? null : sprites[Mathf.Min(i, sprites.Length - 1)];

        void Refresh()
        {
            if (shop == null || gemCards.Count == 0) return;
            for (var i = 0; i < gemCards.Count && i < shop.PackCount; i++)
            {
                var pack = shop.Pack(i);
                var card = gemCards[i];
                card.Amount.text = pack.Gems.ToString();
                var first = shop.IsFirstBuy(pack);
                card.Badge.SetActive(first);
                if (first) card.BadgeBonus.text = "+" + pack.Gems;
                card.Name.text = Loc.Text(pack.NameKey);
                card.Price.text = shop.PriceOf(pack);
            }
            RefreshGold();
        }

        void RefreshGold()
        {
            if (shop == null || goldCards.Count == 0) return;
            for (var i = 0; i < goldCards.Count && i < shop.OfferCount; i++)
            {
                var offer = shop.Offer(i);
                var card = goldCards[i];
                var wait = shop.CooldownLeft(offer);
                card.Amount.text = shop.GoldFor(offer).ToString();
                card.Name.text = Loc.Format("shop.gold_offer", FormatHours(offer.Hours));
                card.Background.color = wait > 0f ? goldCardColor * waitingCardTint : goldCardColor;
                if (card.Dot != null) card.Dot.SetActive(offer.GemCost <= 0 && wait <= 0f);
                card.PriceIcon.gameObject.SetActive(wait <= 0f && offer.GemCost > 0);
                card.Price.color = wait > 0f ? cooldownColor : priceColor;
                card.Price.text = wait > 0f ? Clock(wait) : offer.GemCost > 0 ? offer.GemCost.ToString() : Loc.Get("shop.free");
            }
        }

        static string FormatHours(float hours) =>
            Mathf.Approximately(hours, Mathf.Round(hours)) ? Mathf.RoundToInt(hours).ToString() : hours.ToString("0.#");

        static string Clock(float seconds)
        {
            var s = Mathf.CeilToInt(seconds);
            return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
        }

        void BuyPack(int index)
        {
            if (shop.IsBuying) return;
            shop.BuyPack(index, amount =>
            {
                if (this == null) return;
                if (amount <= 0)
                {
                    ShowMessage(Loc.Get("shop.store_failed"));
                    return;
                }
                Pop(gemCards[index]);
                ShowMessage(Loc.Format("shop.got_gems", amount));
            });
        }

        void BuyGold(int index)
        {
            var offer = shop.Offer(index);
            var wait = shop.CooldownLeft(offer);
            if (wait > 0f)
            {
                ShowMessage(Loc.Format("shop.wait", Clock(wait)));
                return;
            }
            if (offer.GemCost <= 0)
            {
                Claim(index);
                return;
            }
            if (!gems.CanPay(offer.GemCost))
            {
                ShowMessage(Loc.Get("shop.no_gems"));
                return;
            }
            popups.Show<ConfirmPopup>(new ConfirmData
            {
                Message = Loc.Format("shop.confirm_gold", offer.GemCost, shop.GoldFor(offer)),
                OnYes = () => Claim(index),
            });
        }

        void Claim(int index)
        {
            switch (shop.BuyGold(index, out var gold))
            {
                case ShopService.GoldResult.Ok:
                    Pop(goldCards[index]);
                    ShowMessage(Loc.Format("shop.got_gold", gold));
                    break;
                case ShopService.GoldResult.NotEnoughGems:
                    ShowMessage(Loc.Get("shop.no_gems"));
                    break;
                case ShopService.GoldResult.Cooldown:
                    ShowMessage(Loc.Format("shop.wait", Clock(shop.CooldownLeft(shop.Offer(index)))));
                    break;
                default:
                    ShowMessage(Loc.Get("shop.no_income"));
                    break;
            }
        }

        static void Pop(ShopCardView card)
        {
            var t = card.transform;
            t.DOKill(true);
            t.DOPunchScale(Vector3.one * 0.12f, 0.35f, 8, 0.6f).SetUpdate(true).SetLink(card.gameObject);
        }

        void ShowMessage(string text)
        {
            if (message == null) return;
            message.text = text;
            message.alpha = 1f;
            messageTimer = messageTime;
        }
    }
}
