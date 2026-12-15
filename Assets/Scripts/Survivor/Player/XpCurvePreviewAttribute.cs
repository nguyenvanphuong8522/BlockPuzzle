using UnityEngine;

namespace Survivor
{
    // Editor only: draws the field, then a foldout with the experience each level needs (PlayerTuning.XpRequired).
    public class XpCurvePreviewAttribute : PropertyAttribute
    {
        public readonly int Levels;
        public XpCurvePreviewAttribute(int levels = 100) => Levels = levels;
    }
}
