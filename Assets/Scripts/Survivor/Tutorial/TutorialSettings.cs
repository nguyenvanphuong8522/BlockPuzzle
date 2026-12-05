using System;
using TMPro;
using UnityEngine;

namespace Survivor
{
    // How a tutorial step ends.
    public enum TutorialComplete
    {
        TapTarget,   // the player taps the highlighted object (a TapButton on or under the target)
        TapAnywhere, // the player taps anywhere on the screen
        Signal,      // code sends TutorialService.Signal(<Signal>) (e.g. "player.moved")
    }

    // Where the text box goes.
    public enum TutorialTextPlace { Auto, Top, Middle, Bottom }

    [Serializable]
    public sealed class TutorialStepData
    {
        [Tooltip("TutorialTarget id to point at (a TutorialTarget component, or TutorialTarget.Mark from code). " +
                 "Empty = no highlight, text only.")]
        public string Target;
        [Tooltip("Localization key of the text. Empty = no text box.")]
        public string TextKey;
        public TutorialTextPlace TextPlace = TutorialTextPlace.Auto;
        [Tooltip("Show the pointing hand on the target.")]
        public bool Hand = true;
        [Tooltip("Darken the screen and block every touch except the target.")]
        public bool Block = true;
        [Tooltip("Stop the run (enemies, timer) while this step is on screen. Only used in Main.unity.")]
        public bool PauseGame;
        public TutorialComplete CompleteOn = TutorialComplete.TapTarget;
        [Tooltip("Signal that ends the step when Complete On = Signal.")]
        public string Signal;
        [Tooltip("Seconds (real time) to wait before the step shows, e.g. for a popup to finish opening.")]
        [Min(0f)] public float Delay = 0.3f;
    }

    [Serializable]
    public sealed class TutorialSequence
    {
        [Tooltip("Save id: once finished it never shows again. Never rename a released one.")]
        public string Id;
        [Tooltip("Signal that starts it (see TutorialSignals), e.g. home.shown, run.started, levelup.shown.")]
        public string StartOn;
        [Tooltip("Sequences that must be finished first (ids).")]
        public string[] Requires = Array.Empty<string>();
        public TutorialStepData[] Steps = Array.Empty<TutorialStepData>();
    }

    // Every tutorial of the game: Resources/TutorialSettings.asset (editable in Play). Menu "Survivor/Tutorial/Setup"
    // creates it. A new tutorial = a new sequence here (+ a TutorialTarget on what it points at + text keys); code
    // only sends signals (TutorialService.Signal) at the moments a tutorial can start or a step can end.
    [CreateAssetMenu(menuName = "Survivor/Tutorial Settings", fileName = "TutorialSettings")]
    public sealed class TutorialSettings : ScriptableObject
    {
        [Tooltip("Off = no tutorial ever shows.")]
        public bool Enabled = true;
        public TutorialSequence[] Sequences = Array.Empty<TutorialSequence>();

        [Header("Look")]
        public TMP_FontAsset Font;
        [Tooltip("Pointing hand; its fingertip is at Hand Tip (0..1 of the picture).")]
        public Sprite HandSprite;
        public Vector2 HandTip = new Vector2(0.27f, 0.9f);
        public Vector2 HandSize = new Vector2(170f, 170f);
        [Tooltip("How far the hand bobs toward the target.")]
        public float HandBob = 26f;
        [Tooltip("Text box background (9-sliced). Empty = plain rectangle.")]
        public Sprite PanelSprite;
        public Color MaskColor = new Color(0f, 0f, 0f, 0.72f);
        public Color PanelColor = new Color(0.1f, 0.14f, 0.26f, 0.96f);
        public Color TextColor = Color.white;
        [Min(10f)] public float FontSize = 44f;
        [Tooltip("Text box width in canvas units (reference 1080 x 1920).")]
        public float PanelWidth = 880f;
        [Tooltip("Above the popups (200+), below the scene fader (5000).")]
        public int SortingOrder = 1000;
        [Tooltip("Seconds to wait for a step's target to appear before the tutorial gives up (shown again next time).")]
        [Min(1f)] public float TargetTimeout = 6f;

        public TutorialSequence Find(string id) => Array.Find(Sequences, s => s.Id == id);

        public static TutorialSettings LoadOrDefault()
        {
            var asset = Resources.Load<TutorialSettings>("TutorialSettings");
            if (asset != null) return asset;
            asset = CreateInstance<TutorialSettings>();
            asset.Sequences = DefaultSequences();
            return asset;
        }

        // The game's first tutorials (also what the setup menu writes into the asset).
        public static TutorialSequence[] DefaultSequences() => new[]
        {
            new TutorialSequence
            {
                Id = "first_play", StartOn = TutorialSignals.HomeShown,
                Steps = new[]
                {
                    new TutorialStepData { Target = TutorialTargets.HomePlay, TextKey = "tutorial.play", Delay = 0.6f },
                },
            },
            new TutorialSequence
            {
                Id = "first_move", StartOn = TutorialSignals.RunStarted,
                Steps = new[]
                {
                    new TutorialStepData
                    {
                        TextKey = "tutorial.move", TextPlace = TutorialTextPlace.Bottom, Hand = false, Block = false,
                        CompleteOn = TutorialComplete.Signal, Signal = TutorialSignals.PlayerMoved, Delay = 0.8f,
                    },
                },
            },
            new TutorialSequence
            {
                Id = "first_levelup", StartOn = TutorialSignals.LevelUpShown,
                Steps = new[]
                {
                    new TutorialStepData
                    {
                        Target = TutorialTargets.LevelUpCard(0), TextKey = "tutorial.levelup", TextPlace = TutorialTextPlace.Top,
                        Delay = 0.5f,
                    },
                },
            },
            new TutorialSequence
            {
                Id = "gear_intro", StartOn = TutorialSignals.HomeShown, Requires = new[] { "first_play" },
                Steps = new[]
                {
                    new TutorialStepData { Target = TutorialTargets.HomeTab(1), TextKey = "tutorial.gear", Delay = 0.8f },
                    new TutorialStepData
                    {
                        TextKey = "tutorial.gear_merge", TextPlace = TutorialTextPlace.Middle, Hand = false,
                        CompleteOn = TutorialComplete.TapAnywhere, Delay = 0.4f,
                    },
                },
            },
        };
    }

    // Signals the code sends (TutorialService.Signal). Add new ones here.
    public static class TutorialSignals
    {
        public const string HomeShown = "home.shown";       // Home screen is up (also after coming back from a run)
        public const string RunStarted = "run.started";     // a run began
        public const string PlayerMoved = "player.moved";   // the hero moved for the first time in a run
        public const string LevelUpShown = "levelup.shown"; // the level-up cards are on screen

        // Sent when a sequence finishes, so another can start right after it: StartOn = "tutorial.done.<id>".
        public static string Done(string sequenceId) => "tutorial.done." + sequenceId;
    }

    // Target ids used by code-marked targets.
    public static class TutorialTargets
    {
        public const string HomePlay = "home.play";
        public static string HomeTab(int index) => "home.tab." + index;
        public static string LevelUpCard(int index) => "levelup.card" + index;
    }
}
