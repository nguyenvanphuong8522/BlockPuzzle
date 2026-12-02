using TMPro;
using UnityEngine;

namespace Survivor
{
    // The font for texts made from code (floating texts, debug panel). It is referenced by the Main scene
    // (GameLifetimeScope), not by TMP Settings or anything in Resources, so the font lives only in the Addressables
    // bundles (the "Shared Assets" group) and is not packed a second time through Resources.
    public sealed class UiFont
    {
        public readonly TMP_FontAsset Font;
        // Material with OUTLINE_ON, so builds keep the outline shader variant the floating texts need.
        public readonly Material FloatingTextMaterial;

        public UiFont(TMP_FontAsset font, Material floatingTextMaterial)
        {
            Font = font;
            FloatingTextMaterial = floatingTextMaterial;
        }

        // Adds a TextMeshProUGUI with this font. The object is inactive while the component is added, so TMP does
        // not look for a default font (TMP Settings has none) and warn.
        public TextMeshProUGUI AddText(GameObject go)
        {
            var wasActive = go.activeSelf;
            go.SetActive(false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (Font != null) tmp.font = Font;
            go.SetActive(wasActive);
            return tmp;
        }
    }
}
