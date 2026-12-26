using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // Something picked earlier in the run: a companion in its slot or an item (UpgradeService.OwnedCompanions / OwnedItems).
    public struct OwnedPick
    {
        public Sprite Icon;
        public int Level;    // companion level, or how many times the item was picked
        public int MaxLevel;
        public bool IsFusion;
    }

    // One cell per slot with the picture and level of what was picked so far; free slots stay empty. The level is a number
    // (trays above the level-up cards, menu "Survivor/Apply Level-Up Card Layout") or a row of stars (boards of the pause
    // menu, "Survivor/Build Pause Menu").
    public sealed class OwnedTrayView : MonoBehaviour
    {
        [Serializable]
        public struct Slot
        {
            public Image Cell;
            public Image Icon;
            public GameObject LevelRoot;
            public TextMeshProUGUI Level;
            public Image[] Stars;
        }

        [SerializeField] Slot[] slots = new Slot[0];
        [SerializeField] Color cellColor = new Color(0.14f, 0.2f, 0.36f, 0.95f);
        [SerializeField] Color fusionCellColor = new Color(0.45f, 0.26f, 0.58f, 1f);
        [SerializeField] Color levelColor = Color.white;
        [Tooltip("Level number of something that is at its maximum.")]
        [SerializeField] Color maxLevelColor = new Color(1f, 0.82f, 0.2f);
        [SerializeField] Color starColor = new Color(1f, 0.82f, 0.2f);
        [SerializeField] Color starEmptyColor = new Color(0.41f, 0.43f, 0.55f, 0.8f);

        public void Bind(IReadOnlyList<OwnedPick> owned)
        {
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                var has = owned != null && i < owned.Count;
                var pick = has ? owned[i] : default;
                slot.Cell.color = pick.IsFusion ? fusionCellColor : cellColor;
                slot.Icon.sprite = pick.Icon;
                slot.Icon.enabled = pick.Icon != null;
                var stars = slot.Stars != null && slot.Stars.Length > 0;
                slot.LevelRoot.SetActive(has && (stars || pick.MaxLevel > 1));
                if (stars) BindStars(slot.Stars, pick);
                if (slot.Level == null) continue;
                slot.Level.text = pick.Level.ToString(CultureInfo.InvariantCulture);
                slot.Level.color = pick.Level >= pick.MaxLevel ? maxLevelColor : levelColor;
            }
        }

        // As many stars as the maximum level (a fusion has one), centered.
        void BindStars(Image[] stars, OwnedPick pick)
        {
            var count = Mathf.Clamp(pick.MaxLevel, 1, stars.Length);
            var step = stars.Length > 1 ? stars[1].rectTransform.anchoredPosition.x - stars[0].rectTransform.anchoredPosition.x : 0f;
            var first = -(count - 1) * 0.5f * step;
            for (var i = 0; i < stars.Length; i++)
            {
                stars[i].gameObject.SetActive(i < count);
                stars[i].rectTransform.anchoredPosition = new Vector2(first + i * step, 0f);
                stars[i].color = i < pick.Level ? starColor : starEmptyColor;
            }
        }
    }
}
