using UnityEngine;

namespace Survivor
{
    // Where analytics events go (Resources/AnalyticsSettings.asset). Events themselves are sent from code through
    // AnalyticsService; see AnalyticsEvents for the list.
    [CreateAssetMenu(menuName = "Survivor/Analytics Settings", fileName = "AnalyticsSettings")]
    public sealed class AnalyticsSettings : ScriptableObject
    {
        [Header("General")]
        [Tooltip("Master switch: off = no event is sent anywhere.")]
        public bool Enabled = true;
        [Tooltip("Name sent with every DataBuckets event (app_name), to tell games apart in one bucket.")]
        public string AppName = "pal_rush";

        [Header("Console")]
        [Tooltip("Print every event to the Console (Editor and development builds only).")]
        public bool LogToConsole = true;

        [Header("Firebase")]
        [Tooltip("Send to Firebase Analytics on Android / iOS. Needs the Firebase SDK and the scripting define " +
                 "FIREBASE_ANALYTICS (and FIREBASE_CRASHLYTICS for crash reports); without them this does nothing.")]
        public bool Firebase = true;

        [Header("DataBuckets (raw events, for QA / balancing)")]
        [Tooltip("Push every event as raw JSON to DataBuckets.")]
        public bool DataBuckets;
        [Tooltip("Ingest endpoint.")]
        public string DataBucketsUrl = "https://ingest.databuckets.com/push";
        [Tooltip("X-API-KEY of this game's bucket. Empty = DataBuckets is off.")]
        public string DataBucketsApiKey = "";
        [Tooltip("Also send from release builds (off = development builds only, like God Slayer).")]
        public bool DataBucketsInRelease;
        [Tooltip("Also send while playing in the Editor (off = Editor runs do not pollute the data).")]
        public bool DataBucketsInEditor;

        public static AnalyticsSettings LoadOrDefault()
        {
            var asset = Resources.Load<AnalyticsSettings>("AnalyticsSettings");
            return asset != null ? asset : CreateInstance<AnalyticsSettings>();
        }
    }
}
