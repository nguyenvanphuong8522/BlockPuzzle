using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One talent node / milestone on the Cường hóa path (a template in the prefab, copied by TalentPage).
    public sealed class TalentNodeView : MonoBehaviour
    {
        public Image Background;
        public Image Icon;
        public TapButton Button;
        [Tooltip("Small lock shown while the node can not be bought yet (optional).")]
        public GameObject Lock;
    }
}
