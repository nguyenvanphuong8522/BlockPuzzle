using UnityEngine;

namespace Survivor
{
    // The challenge list: Assets/Resources/Challenges/ChallengeSettings.asset.
    // Own file on purpose: Unity links a ScriptableObject asset to its script only when the file name matches the
    // class name. Without it the asset has no script in a build and Resources.Load returns null (empty challenge list).
    [CreateAssetMenu(menuName = "Survivor/Challenge Settings", fileName = "ChallengeSettings")]
    public sealed class ChallengeSettings : ScriptableObject
    {
        public ChallengeData[] Challenges = new ChallengeData[0];

        public static ChallengeSettings LoadOrDefault()
        {
            var s = Resources.Load<ChallengeSettings>("Challenges/ChallengeSettings");
            return s != null ? s : CreateInstance<ChallengeSettings>();
        }
    }
}
