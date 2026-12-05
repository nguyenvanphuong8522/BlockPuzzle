using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Something a tutorial step can point at. Put it on a UI object in a prefab and type its Id, or mark an object
    // from code with TutorialTarget.Mark(gameObject, id) (lists built at runtime, e.g. the level-up cards).
    [DisallowMultipleComponent]
    public sealed class TutorialTarget : MonoBehaviour
    {
        [Tooltip("Id used by TutorialSettings steps (Target).")]
        public string Id;

        static readonly List<TutorialTarget> active = new List<TutorialTarget>();

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        public RectTransform Rect => transform as RectTransform;

        // The visible target with this id (null when none is on screen).
        public static TutorialTarget Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (var i = active.Count - 1; i >= 0; i--)
                if (active[i] != null && active[i].Id == id && active[i].isActiveAndEnabled) return active[i];
            return null;
        }

        public static TutorialTarget Mark(GameObject go, string id)
        {
            if (go == null) return null;
            var target = go.GetComponent<TutorialTarget>();
            if (target == null) target = go.AddComponent<TutorialTarget>();
            target.Id = id;
            return target;
        }
    }
}
