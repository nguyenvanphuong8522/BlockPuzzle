using UnityEngine;

namespace Survivor
{
    // Chapters of the Home screen (HomeSettings.Chapters): which one is picked (the one played), which are open,
    // best times. Progress is kept in the player's save (PlayerSaveData.Chapters, by chapter asset name).
    public sealed class ChapterService
    {
        readonly HomeSettings settings;
        readonly SaveService save;
        readonly ChapterData fallback;

        public ChapterService(HomeSettings settings, SaveService save, AnalyticsService analytics)
        {
            this.settings = settings;
            this.save = save;
            this.analytics = analytics;
            fallback = ScriptableObject.CreateInstance<ChapterData>(); // no chapter assets yet: a plain normal run
            fallback.name = "Chapter1";
            UpdateUserProperty();
        }

        readonly AnalyticsService analytics;

        // Analytics user property chapter_max: chapters cleared so far (0 = none).
        void UpdateUserProperty()
        {
            var cleared = 0;
            while (cleared < Count && IsCleared(cleared)) cleared++;
            analytics?.SetUserProperty("chapter_max", cleared.ToString());
        }

        public int Count => settings.Chapters != null ? settings.Chapters.Length : 0;

        public ChapterData Get(int index) =>
            index >= 0 && index < Count && settings.Chapters[index] != null ? settings.Chapters[index] : fallback;

        // The picked chapter: shown on the Home card and played when Play is pressed.
        public int SelectedIndex
        {
            get
            {
                var i = Mathf.Clamp(save.Data.SelectedChapter, 0, Mathf.Max(0, Count - 1));
                return IsUnlocked(i) ? i : 0;
            }
        }

        // Set when the run to load is a challenge (ChallengeService.TryBegin): Current is then its Run chapter, and the
        // chapter progress is left alone. Static so it crosses the scene change; cleared when a chapter is picked to
        // play and when the Home screen opens.
        public static ChallengeData Challenge { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetChallenge() => Challenge = null;

        public ChapterData Current => Challenge != null && Challenge.Run != null ? Challenge.Run : Get(SelectedIndex);

        public void Select(int index)
        {
            Challenge = null;
            save.Data.SelectedChapter = Mathf.Clamp(index, 0, Mathf.Max(0, Count - 1));
            save.Commit();
        }

        public int CostOf(int index)
        {
            var c = Get(index).EnergyCost;
            return c > 0 ? c : settings.PlayCost;
        }

        public bool IsUnlocked(int index) => index <= 0 || IsCleared(index - 1);
        public bool IsCleared(int index) => Find(index)?.Cleared ?? false;
        public float BestSeconds(int index) => Find(index)?.BestSeconds ?? 0f;

        // Saved progress of a chapter (null = nothing yet), and the one to write to.
        public ChapterSave Find(int index) => save.Data.FindChapter(Get(index).name);
        public ChapterSave Progress(int index) => save.Data.Chapter(Get(index).name);

        // End of a run in the picked chapter: longest survival time, and "cleared" when survived.
        public void RecordResult(bool survived, float seconds)
        {
            if (Challenge != null) return; // a challenge run: ChallengeService records it
            var p = Progress(SelectedIndex);
            if (seconds > p.BestSeconds) p.BestSeconds = seconds;
            if (survived) p.Cleared = true;
            save.Commit();
            UpdateUserProperty();
        }

        // Debug: open every chapter.
        public void UnlockAll()
        {
            for (var i = 0; i < Count; i++) Progress(i).Cleared = true;
            save.Commit();
        }
    }
}
