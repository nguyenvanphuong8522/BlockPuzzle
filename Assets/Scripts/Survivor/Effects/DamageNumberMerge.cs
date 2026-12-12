using UnityEngine;

namespace Survivor
{
    // Which enemies merge their damage numbers (EnemySettings "Số sát thương: gộp"). Saved in assets: only add at the end.
    public enum DamageNumberMerge
    {
        [InspectorName("Tắt (mỗi đòn một số)")] Off,
        [InspectorName("Chỉ boss")] BossOnly,
        [InspectorName("Boss + tinh anh")] BossAndElite,
        [InspectorName("Mọi quái")] AllEnemies,
    }
}
