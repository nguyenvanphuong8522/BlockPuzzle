using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One upgrade card inside LevelUpPopup.
    // Stars under the picture = the level it will have after this pick (the new star blinks).
    // Companions that are part of a fusion show the recipe at the bottom: A (its stars) + B (its stars) = fusion, one
    // line per fusion when it is part of several.
    // The star row and the recipe are made by the menu "Survivor/Setup Level-Up Card Stars"; move them freely.
    public sealed class UpgradeCardView : MonoBehaviour
    {
        [SerializeField] Image stripe;
        [SerializeField] TextMeshProUGUI keyHint;
        [SerializeField] TextMeshProUGUI title;
        [SerializeField] TextMeshProUGUI badge;
        [SerializeField] TextMeshProUGUI description;
        [SerializeField] Outline highlight;
        [SerializeField] TapButton button;
        [SerializeField] float highlightScale = 1.06f;
        [Tooltip("Picture of the companion / item.")]
        [SerializeField] Image icon;
        [Tooltip("Round backdrop behind the picture (tinted per screen).")]
        [SerializeField] Image iconRing;
        [Tooltip("The card background (tinted per screen).")]
        [SerializeField] Image background;

        [Header("Sao cấp")]
        [SerializeField] Image[] stars = new Image[0];
        [SerializeField] Color starOn = new Color(1f, 0.82f, 0.2f);
        [SerializeField] Color starOff = new Color(0.1f, 0.1f, 0.14f, 0.55f);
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
        [SerializeField] Image recipeResult;
        [Tooltip("Gap between the description and the recipe strip (pixels).")]
        [SerializeField] float recipeGap = 4f;
        [Tooltip("Gap under the description when there is no recipe (pixels).")]
        [SerializeField] float descriptionBottom = 10f;
        [Tooltip("Gap between two recipe strips when a companion is part of several fusions (pixels).")]
        [SerializeField] float recipeStripGap = 4f;

        Image newStar;

        public void Bind(UpgradeOption option, int index, Action onPick)
        {
            stripe.color = option.Tint;
            if (keyHint != null) keyHint.text = $"[{index + 1}]";
            title.text = option.Title;
            title.color = option.Tint;
            badge.text = option.Badge;
            badge.gameObject.SetActive(!string.IsNullOrEmpty(option.Badge));
            description.text = option.Description;
            button.OnPressed = onPick;

            if (icon != null)
            {
                icon.sprite = option.Icon;
                icon.enabled = option.Icon != null;
                icon.preserveAspect = true;
            }
            if (iconRing != null) iconRing.enabled = option.Icon != null;

            BindStars(option);
            BindRecipes(option.Recipes);
        }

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
        // are copies of it made the first time they are needed, stacked above it.
        sealed class RecipeStrip
        {
            public GameObject Root;
            public Image[] Parts;
            public Image[] Stars;
            public Image Result;
        }

        readonly List<RecipeStrip> strips = new List<RecipeStrip>();
        Vector2 recipeBase;

        RecipeStrip Strip(int i)
        {
            if (strips.Count == 0)
            {
                strips.Add(new RecipeStrip { Root = recipeRoot, Parts = recipeParts, Stars = recipeStars, Result = recipeResult });
                recipeBase = ((RectTransform)recipeRoot.transform).anchoredPosition;
            }
            while (strips.Count <= i)
            {
                var copy = Instantiate(recipeRoot, recipeRoot.transform.parent);
                copy.name = recipeRoot.name + (strips.Count + 1);
                strips.Add(new RecipeStrip
                {
                    Root = copy, Parts = InCopy(copy, recipeParts), Stars = InCopy(copy, recipeStars),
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
                var height = ((RectTransform)recipeRoot.transform).rect.height;
                for (var i = 0; i < Mathf.Max(count, strips.Count); i++)
                {
                    var strip = Strip(i);
                    var show = i < count;
                    strip.Root.SetActive(show);
                    if (!show) continue;
                    ((RectTransform)strip.Root.transform).anchoredPosition =
                        recipeBase + new Vector2(0f, (count - 1 - i) * (height + recipeStripGap));
                    BindRecipe(strip, recipes[i]);
                }
            }

            // The description fills the space down to the top recipe strip (or the card bottom).
            var rt = description.rectTransform;
            var bottom = descriptionBottom;
            if (count > 0)
            {
                var r = (RectTransform)recipeRoot.transform;
                bottom = recipeBase.y + (count - 1) * (r.rect.height + recipeStripGap) + r.rect.height * (1f - r.pivot.y) + recipeGap;
            }
            if (rt.anchorMin.y == 0f && rt.anchorMax.y == 1f) rt.offsetMin = new Vector2(rt.offsetMin.x, bottom);
        }

        void BindRecipe(RecipeStrip strip, FusionRecipe recipe)
        {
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

        // Colors of the screen this card is on (companions / items / chest look different).
        public void ApplyTheme(Color card, Color ring, Color badgeColor)
        {
            if (background != null) background.color = card;
            if (iconRing != null) iconRing.color = ring;
            badge.color = badgeColor;
        }

        public void SetHighlighted(bool on)
        {
            highlight.enabled = on;
            transform.localScale = Vector3.one * (on ? highlightScale : 1f);
        }
    }
}
