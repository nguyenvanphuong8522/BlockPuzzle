using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

namespace Survivor
{
    // Opened from the pause menu: one row per companion you have now, best first, with its DPS (damage / seconds it
    // has been fighting) and the total damage it dealt this run. The game is paused, so the table is built once on show.
    public sealed class DpsPopup : BasePopup
    {
        [Tooltip("Parent of the rows (a vertical layout).")]
        [SerializeField] RectTransform listRoot;
        [Tooltip("Row to copy for each companion (kept inactive).")]
        [SerializeField] DpsRow rowTemplate;
        [Tooltip("Shown instead of the list when there are no companions yet.")]
        [SerializeField] TextMeshProUGUI emptyText;
        [Tooltip("Team total under the list.")]
        [SerializeField] TextMeshProUGUI summaryText;
        [SerializeField] TapButton closeButton;

        CompanionSystem companions;
        DamageTracker tracker;
        SpriteCatalog sprites;
        readonly List<DpsRow> rows = new List<DpsRow>();

        [Inject]
        public void Construct(CompanionSystem companionSystem, DamageTracker damageTracker, SpriteCatalog spriteCatalog)
        {
            companions = companionSystem;
            tracker = damageTracker;
            sprites = spriteCatalog;
            closeButton.OnPressed = Close;
            rowTemplate.gameObject.SetActive(false);
        }

        // One line of the table: a companion you have now, or one that left (used up by a fusion).
        struct Item
        {
            public CompanionData Data;
            public Color Tint;
            public int Level;
            public DamageTracker.Entry Stats;
            public bool Retired;
        }

        readonly List<Item> items = new List<Item>();

        protected override void OnShow(object data)
        {
            items.Clear();
            foreach (var c in companions.Companions)
                items.Add(new Item { Data = c.Data, Tint = c.Tint, Level = c.Level, Stats = tracker.Of(c) });
            foreach (var r in tracker.RetiredList)
                items.Add(new Item { Data = r.Data, Tint = r.Data.Tint, Level = r.Level, Stats = r.Stats, Retired = true });
            items.Sort((a, b) => b.Stats.Damage.CompareTo(a.Stats.Damage));

            var best = 0f;
            var sumDamage = 0f;
            var sumDps = 0f;
            foreach (var it in items)
            {
                best = Mathf.Max(best, it.Stats.Damage);
                sumDamage += it.Stats.Damage;
                if (!it.Retired) sumDps += it.Stats.Dps; // the team's DPS is only the ones still fighting
            }

            while (rows.Count < items.Count)
            {
                var row = Instantiate(rowTemplate, listRoot);
                row.gameObject.SetActive(true);
                rows.Add(row);
            }
            // Many lines (current + retired): the rows shrink so they all fit in the list.
            var rowHeight = items.Count == 0 ? MaxRowHeight
                : Mathf.Clamp((listRoot.rect.height - ListSpacing * (items.Count - 1)) / items.Count, MinRowHeight, MaxRowHeight);
            var retiredTag = Loc.Get("dps.retired");
            for (var i = 0; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(i < items.Count);
                if (i >= items.Count) continue;
                var it = items[i];
                var label = $"{it.Data.LocalizedName} Lv{it.Level}" + (it.Retired ? $" ({retiredTag})" : "");
                rows[i].Set(sprites.CompanionIcon(it.Data, it.Level), it.Tint, label, it.Stats.Dps, it.Stats.Damage,
                    best > 0f ? it.Stats.Damage / best : 0f, it.Retired, rowHeight);
            }

            if (emptyText != null) emptyText.gameObject.SetActive(items.Count == 0);
            if (summaryText != null)
                summaryText.text = Loc.Format("dps.total", DpsFormat.Number(sumDamage), DpsFormat.Number(sumDps));
        }

        const float MaxRowHeight = 100f, MinRowHeight = 56f, ListSpacing = 10f;
        // Cancel (Esc / gamepad B) and Submit both close it, back to the pause menu.
        public void HandleInput(bool submit, bool cancel)
        {
            if (IsShown && (submit || cancel)) Close();
        }
    }
}
