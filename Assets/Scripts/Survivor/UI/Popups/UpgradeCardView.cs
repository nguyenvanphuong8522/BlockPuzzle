using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One upgrade card inside LevelUpPopup.
    // Top to bottom: name, picture, description, the companion's attack, stars = the level it will have after this pick
    // (the new star blinks).
    // Companions that are part of a fusion show the recipe under the card: A (its stars) + B (its stars) = fusion, one
    // line per fusion when it is part of several.
    // Tapping a recipe opens the fusion's detail window instead of picking the card.
    // The star row and the recipe are made by the menu "Survivor/Setup Level-Up Card Stars"; move them freely.
    public sealed class UpgradeCardView : MonoBehaviour
    {
        [Tooltip("Header bar behind the name (one color per kind of card, see the Themes of LevelUpPopup).")]
        [SerializeField] Image stripe;
        [SerializeField] TextMeshProUGUI keyHint;
        [SerializeField] TextMeshProUGUI title;
        [SerializeField] TextMeshProUGUI badge;
        [Tooltip("Tag at the top right corner behind the badge text (NEW! / FUSION!), as wide as the text.")]
        [SerializeField] Image badgeTag;
        [SerializeField] float badgeTagPadding = 36f;
        [SerializeField] TextMeshProUGUI description;
        [Tooltip("Dark backdrop the description sits on.")]
        [SerializeField] RectTransform descriptionPanel;
        [SerializeField] TapButton button;
        [SerializeField] float highlightScale = 1.04f;
        [Tooltip("Picture of the companion / item.")]
        [SerializeField] Image icon;
        [Tooltip("The card background (tinted per screen).")]
        [SerializeField] Image background;

        [Header("ATK mỗi giây")]
        [Tooltip("\"ATK/s 270 > 350\" line of companion cards. Made by \"Survivor/Apply Level-Up Card Layout\".")]
        [SerializeField] TextMeshProUGUI attack;
        [SerializeField] Color attackUp = new Color(0.45f, 1f, 0.5f);
        [SerializeField] Color attackDown = new Color(0.88f, 0.47f, 0.43f);

        [Header("Sao cấp")]
        [SerializeField] Image[] stars = new Image[0];
        [SerializeField] Color starOn = new Color(1f, 0.82f, 0.2f);
        [SerializeField] Color starOff = new Color(0.12f, 0.12f, 0.17f, 0.55f);
        [Tooltip("The star this pick gives blinks between Star On and this color.")]
        [SerializeField] Color starNewBlink = Color.white;
        [SerializeField] float starBlinkSpeed = 6f;

        [Header("Công thức hợp thể")]
        [SerializeField] GameObject recipeRoot;
        [Tooltip("Ingredient pictures (2).")]
        [SerializeField] Image[] recipeParts = new Image[0];
        [Tooltip("Small stars under the ingredients: Recipe Stars Per Part for the first one, then the next...")]
        [SerializeField] Image[] recipeStars = new Image[0];
        [SerializeField] int recipeStarsPerPart = 5;
        [Tooltip("Green check on each ingredient (2): shown when you own it at max level.")]
        [SerializeField] Image[] recipeChecks = new Image[0];
        [SerializeField] Image recipeResult;
        [Tooltip("Gap between two recipe strips when a companion is part of several fusions (pixels).")]
        [SerializeField] float recipeStripGap = 4f;

        Image newStar;
        Action<FusionRecipe> onRecipe;

        public void Bind(UpgradeOption option, int index, Action onPick, Action<FusionRecipe> onRecipe = null)
        {
            this.onRecipe = onRecipe;
            if (keyHint != null) keyHint.text = $"[{index + 1}]";
            title.text = option.Title;
            badge.text = option.Badge;
            var tagged = !string.IsNullOrEmpty(option.Badge);
            badge.gameObject.SetActive(tagged);
            if (badgeTag != null)
            {
                badgeTag.gameObject.SetActive(tagged);
                var rt = badgeTag.rectTransform;
                rt.sizeDelta = new Vector2(badge.GetPreferredValues(option.Badge).x + badgeTagPadding, rt.sizeDelta.y);
            }
            description.text = option.Description;
            button.OnPressed = onPick;

            if (icon != null)
            {
                icon.sprite = option.Icon;
                icon.enabled = option.Icon != null;
                icon.preserveAspect = true;
            }

            BindStars(option);
            BindAttack(option);
            BindRecipes(option.Recipes);
        }

        // Recruit: "ATK/s 270". Upgrade: "ATK/s 270 > 350", the new number green (red if lower). Items have none: the
        // description takes the line's place too.
        void BindAttack(UpgradeOption option)
        {
            if (attack == null || descriptionPanel == null) return;
            var shown = option.Attack > 0f;
            attack.gameObject.SetActive(shown);
            var rt = descriptionPanel;
            if (descriptionBottom == null) descriptionBottom = rt.offsetMin.y;
            var line = attack.rectTransform.rect.height;
            rt.offsetMin = new Vector2(rt.offsetMin.x, descriptionBottom.Value - (shown ? 0f : line));
            if (!shown) return;
            string now = Short(option.AttackNow), next = Short(option.Attack);
            if (option.AttackNow <= 0f || now == next)
            {
                attack.text = Loc.Format("card.attack", next);
                return;
            }
            var color = ColorUtility.ToHtmlStringRGB(option.Attack > option.AttackNow ? attackUp : attackDown);
            attack.text = Loc.Format("card.attack_change", now, $"<color=#{color}>{next}</color>");
        }

        float? descriptionBottom; // of the prefab, with the attack line shown

        // 350, 1250, 12.5K
        internal static string Short(float value) => value < 9999.5f
            ? Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture)
            : (value / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + "K";

        void BindStars(UpgradeOption option)
        {
            newStar = null;
            for (var i = 0; i < stars.Length; i++)
            {
                var star = stars[i];
                if (star == null) continue;
                var shown = i < option.MaxStars;
                star.gameObject.SetActive(shown);
                if (!shown) continue;
                star.color = i < option.Stars ? starOn : starOff;
                star.transform.localScale = Vector3.one;
                if (option.StarIsNew && i == option.Stars - 1) newStar = star;
            }
        }

        // One strip per recipe, top to bottom ("A + B = C", then "A + B = D"). The first strip is the prefab's; more
        // are copies of it made the first time they are needed, stacked below it.
        sealed class RecipeStrip
        {
            public GameObject Root;
            public Image[] Parts;
            public Image[] Stars;
            public Image[] Checks;
            public Image Result;
        }

        readonly List<RecipeStrip> strips = new List<RecipeStrip>();
        Vector2 recipeBase;

        RecipeStrip Strip(int i)
        {
            if (strips.Count == 0)
            {
                strips.Add(new RecipeStrip { Root = recipeRoot, Parts = recipeParts, Stars = recipeStars, Checks = recipeChecks, Result = recipeResult });
                recipeBase = ((RectTransform)recipeRoot.transform).anchoredPosition;
            }
            while (strips.Count <= i)
            {
                var copy = Instantiate(recipeRoot, recipeRoot.transform.parent);
                copy.name = recipeRoot.name + (strips.Count + 1);
                strips.Add(new RecipeStrip
                {
                    Root = copy, Parts = InCopy(copy, recipeParts), Stars = InCopy(copy, recipeStars),
                    Checks = InCopy(copy, recipeChecks),
                    Result = InCopy(copy, new[] { recipeResult })[0]
                });
            }
            return strips[i];
        }

        // The images of `copy` at the same place as `originals` inside the first strip.
        Image[] InCopy(GameObject copy, Image[] originals)
        {
            var found = new Image[originals.Length];
            for (var k = 0; k < originals.Length; k++)
            {
                if (originals[k] == null) continue;
                var path = originals[k].name;
                for (var t = originals[k].transform.parent; t != null && t != recipeRoot.transform; t = t.parent) path = t.name + "/" + path;
                var hit = copy.transform.Find(path);
                if (hit != null) found[k] = hit.GetComponent<Image>();
            }
            return found;
        }

        void BindRecipes(FusionRecipe[] recipes)
        {
            var count = recipeRoot != null && recipes != null ? recipes.Length : 0;
            if (recipeRoot != null)
            {
                Strip(0); // remembers where the first strip sits
                var first = (RectTransform)recipeRoot.transform;
                var step = first.rect.height * first.localScale.y + recipeStripGap;
                for (var i = 0; i < Mathf.Max(count, strips.Count); i++)
                {
                    var strip = Strip(i);
                    var show = i < count;
                    strip.Root.SetActive(show);
                    if (!show) continue;
                    ((RectTransform)strip.Root.transform).anchoredPosition =
                        recipeBase - new Vector2(0f, i * step);
                    BindRecipe(strip, recipes[i]);
                }
            }
        }

        void BindRecipe(RecipeStrip strip, FusionRecipe recipe)
        {
            // Its own button: the tap does not reach the card behind it.
            if (!strip.Root.TryGetComponent<TapButton>(out var tap)) tap = strip.Root.AddComponent<TapButton>();
            if (strip.Root.TryGetComponent<Image>(out var area)) area.raycastTarget = true;
            tap.OnPressed = () => onRecipe?.Invoke(recipe);
            for (var p = 0; p < strip.Parts.Length; p++)
            {
                var has = p < recipe.Parts.Length;
                var part = strip.Parts[p];
                if (part != null)
                {
                    part.sprite = has ? recipe.Parts[p] : null;
                    part.enabled = has && recipe.Parts[p] != null;
                    part.preserveAspect = true;
                }
                if (p < strip.Checks.Length && strip.Checks[p] != null)
                    strip.Checks[p].gameObject.SetActive(has && recipe.PartReady != null && recipe.PartReady[p]);
                for (var s = 0; s < recipeStarsPerPart; s++)
                {
                    var k = p * recipeStarsPerPart + s;
                    if (k >= strip.Stars.Length || strip.Stars[k] == null) continue;
                    var shown = has && s < recipe.PartMaxStars;
                    strip.Stars[k].gameObject.SetActive(shown);
                    if (shown) strip.Stars[k].color = s < recipe.PartStars[p] ? starOn : starOff;
                }
            }
            if (strip.Result != null)
            {
                strip.Result.sprite = recipe.Result;
                strip.Result.enabled = recipe.Result != null;
                strip.Result.preserveAspect = true;
            }
        }

        void Update()
        {
            if (newStar == null) return;
            var k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * starBlinkSpeed);
            newStar.color = Color.Lerp(starOn, starNewBlink, k * 0.7f);
            newStar.transform.localScale = Vector3.one * (1f + 0.18f * k);
        }

        // Colors of the kind of card (companion / item / fusion).
        public void ApplyTheme(Color card, Color header, Color tag)
        {
            stripe.color = header;
            if (background != null) background.color = card;
            foreach (var strip in strips) // outside the card: same backdrop, readable over the ground
                if (strip.Root != null && strip.Root.TryGetComponent<Image>(out var back)) back.color = card;
            if (badgeTag != null) badgeTag.color = tag;
        }

        // The selected card is only bigger, its colors stay the same.
        public void SetHighlighted(bool on)
        {
            transform.localScale = Vector3.one * (on ? highlightScale : 1f);
        }
    }
}
