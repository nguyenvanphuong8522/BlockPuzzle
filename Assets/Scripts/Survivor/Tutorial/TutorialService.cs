using System;
using UnityEngine;

namespace Survivor
{
    // Runs the tutorials of TutorialSettings: code sends signals (Signal), a sequence whose StartOn matches starts
    // (once per player: finished ids are saved), its steps are shown one at a time by a TutorialOverlay.
    // Registered in both lifetime scopes; a sequence lives in one scene (left unfinished = shown again next time).
    public sealed class TutorialService : IDisposable
    {
        readonly TutorialSettings settings;
        readonly SaveService save;
        TutorialOverlay overlay;
        readonly AnalyticsService analytics;
        TutorialSequence active;
        int step;

        public TutorialService(TutorialSettings settings, SaveService save, AnalyticsService analytics)
        {
            this.analytics = analytics;
            this.settings = settings;
            this.save = save;
            TapButton.AnyPressed += OnButtonPressed;
        }

        public void Dispose()
        {
            TapButton.AnyPressed -= OnButtonPressed;
            if (overlay != null) UnityEngine.Object.Destroy(overlay.gameObject);
        }

        public TutorialSettings Settings => settings;
        public bool IsRunning => active != null;
        public TutorialStepData Current => active != null && step >= 0 && step < active.Steps.Length ? active.Steps[step] : null;

        // The run waits while a step that asks for it is on screen.
        public bool HoldsGame => Current != null && Current.PauseGame && overlay != null && overlay.IsVisible;

        public bool IsDone(string id) => save.Data.Tutorial.Done.Contains(id);

        // Something happened: may start a sequence, or end the current step.
        public void Signal(string signal)
        {
            if (!settings.Enabled || string.IsNullOrEmpty(signal)) return;
            // A put-aside sequence still hears the signal that ends its step (e.g. the hero moved during a level-up).
            if (suspended != null)
            {
                var waiting = suspended.Steps[suspendedStep];
                if (waiting.CompleteOn == TutorialComplete.Signal && waiting.Signal == signal) suspendedStep++;
                if (suspendedStep >= suspended.Steps.Length)
                {
                    var id = suspended.Id;
                    suspended = null;
                    MarkDone(id);
                }
            }
            if (active != null)
            {
                var current = Current;
                if (current != null && current.CompleteOn == TutorialComplete.Signal && current.Signal == signal)
                {
                    Next();
                    return;
                }
                // Only a step that does not block the screen (a hint) can be put aside for another tutorial.
                if (current == null || current.Block || suspended != null) return;
            }
            foreach (var sequence in settings.Sequences)
            {
                if (sequence == null || sequence == active || sequence.StartOn != signal || !CanStart(sequence)) continue;
                if (active != null)
                {
                    suspended = active; // shown again once the new one is finished
                    suspendedStep = step;
                    active = null;
                }
                Begin(sequence);
                return;
            }
        }

        // A hint put aside while another tutorial runs (see Signal).
        TutorialSequence suspended;
        int suspendedStep;

        void MarkDone(string id)
        {
            if (IsDone(id)) return;
            save.Data.Tutorial.Done.Add(id);
            save.Commit();
            analytics?.Event("tutorial_complete").Add("tutorial", id).Send();
        }

        // Back to the put-aside hint, if any. True when one was resumed.
        bool Resume()
        {
            if (suspended == null) return false;
            active = suspended;
            step = suspendedStep;
            suspended = null;
            Overlay().Show(active.Steps[step]);
            return true;
        }

        bool CanStart(TutorialSequence sequence)
        {
            if (string.IsNullOrEmpty(sequence.Id) || sequence.Steps == null || sequence.Steps.Length == 0) return false;
            if (IsDone(sequence.Id)) return false;
            if (sequence.Requires != null)
                foreach (var id in sequence.Requires)
                    if (!string.IsNullOrEmpty(id) && !IsDone(id)) return false;
            return true;
        }

        void Begin(TutorialSequence sequence)
        {
            active = sequence;
            step = -1;
            Next();
        }

        void Next()
        {
            step++;
            if (step >= active.Steps.Length)
            {
                var id = active.Id;
                active = null;
                Overlay().Hide();
                MarkDone(id);
                Signal(TutorialSignals.Done(id)); // lets a follow-up sequence start right away
                if (active == null) Resume();
                return;
            }
            analytics?.Event("tutorial_step").Add("tutorial", active.Id).Add("step", step + 1).Send();
            Overlay().Show(active.Steps[step]);
        }

        // The overlay could not find the step's target in time: give up for now (shown again next time).
        internal void Abort()
        {
            if (active == null) return;
            Debug.LogWarning($"[Tutorial] '{active.Id}' step {step}: target '{Current?.Target}' not found, skipped for now.");
            active = null;
            Overlay().Hide();
            Resume();
        }

        internal void TappedAnywhere()
        {
            if (Current != null && Current.CompleteOn == TutorialComplete.TapAnywhere) Next();
        }

        void OnButtonPressed(TapButton button)
        {
            var current = Current;
            if (current == null || current.CompleteOn != TutorialComplete.TapTarget || overlay == null || !overlay.IsVisible) return;
            var target = overlay.Target;
            if (target == null) return;
            var t = button.transform;
            if (t == target.transform || t.IsChildOf(target.transform) || target.transform.IsChildOf(t)) Next();
        }

        // Finishes the current sequence without showing the rest (e.g. a Skip button). Not saved as done.
        public void Cancel()
        {
            active = null;
            suspended = null;
            if (overlay != null) overlay.Hide();
        }

        // Debug: every tutorial shows again.
        public void ResetAll()
        {
            Cancel();
            save.Data.Tutorial.Done.Clear();
            save.Commit();
        }

        TutorialOverlay Overlay()
        {
            if (overlay == null) overlay = TutorialOverlay.Create(this, settings);
            return overlay;
        }
    }
}
