using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // Window over the level-up cards with everything about one fusion: opened by tapping a recipe strip under a card.
    // Tapping the X or anywhere closes it and the cards are there again (nothing is picked).
    // Made by the menu "Survivor/Setup Fusion Detail" (FusionDetailSetup); move its parts freely.
    public sealed class FusionDetailView : MonoBehaviour
    {
        [SerializeField] RectTransform window;
        [Tooltip("Full-screen darkening: a tap closes the window.")]
        [SerializeField] TapButton backdrop;
        [SerializeField] TapButton closeButton;
        [SerializeField] TextMeshProUGUI title;
        [SerializeField] TextMeshProUGUI tagText;
        [SerializeField] Image picture;
        [SerializeField] TextMeshProUGUI attack;
        [SerializeField] TextMeshProUGUI description;
        [Tooltip("What is left to do: raise both ingredients, or ready.")]
        [SerializeField] TextMeshProUGUI need;
        [SerializeField] TextMeshProUGUI closeHint;

        [Header("Nguyên liệu (2)")]
        [SerializeField] Image[] partPictures = new Image[0];
        [SerializeField] TextMeshProUGUI[] partNames = new TextMeshProUGUI[0];
        [SerializeField] TextMeshProUGUI[] partLevels = new TextMeshProUGUI[0];
        [Tooltip("Green check: owned at max level.")]
        [SerializeField] Image[] partChecks = new Image[0];

        [SerializeField] Color readyColor = new Color(0.45f, 1f, 0.5f);
        [SerializeField] Color missingColor = new Color(1f, 0.82f, 0.45f);
        [SerializeField, Min(0f)] float showTime = 0.18f;

        public bool IsOpen => gameObject.activeSelf;

        public void Show(FusionRecipe recipe)
        {
            backdrop.OnPressed = Hide;
            closeButton.OnPressed = Hide;
            title.text = recipe.Title;
            tagText.text = Loc.Get("card.fusion");
            picture.sprite = recipe.Result;
            picture.enabled = recipe.Result != null;
            attack.text = Loc.Format("card.attack", UpgradeCardView.Short(recipe.Attack));
            description.text = recipe.Description;
            closeHint.text = Loc.Get("common.tap_to_close");

            var ready = true;
            for (var i = 0; i < partPictures.Length; i++)
            {
                var has = i < recipe.Parts.Length;
                partPictures[i].enabled = has && recipe.Parts[i] != null;
                partNames[i].text = has ? recipe.PartNames[i] : "";
                partLevels[i].text = "";
                partChecks[i].gameObject.SetActive(has && recipe.PartReady[i]);
                if (!has) continue;
                partPictures[i].sprite = recipe.Parts[i];
                var level = recipe.PartLevels[i];
                partLevels[i].text = level > 0
                    ? Loc.Format("fusion.level", level, recipe.PartMaxStars)
                    : Loc.Get("fusion.not_owned");
                partLevels[i].color = recipe.PartReady[i] ? readyColor : missingColor;
                ready &= recipe.PartReady[i];
            }
            need.text = ready ? Loc.Get("fusion.ready") : Loc.Format("fusion.need", recipe.PartMaxStars);
            need.color = ready ? readyColor : Color.white;

            gameObject.SetActive(true);
            window.DOKill();
            window.localScale = Vector3.one * 0.85f;
            window.DOScale(1f, showTime).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject); // the game is paused
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
