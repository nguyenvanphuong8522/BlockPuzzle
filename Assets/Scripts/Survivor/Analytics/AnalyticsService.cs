using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // One analytics event: a name plus parameters, built fluently and sent with Send().
    //   analytics.Event("run_end").Add("result", "win").Add("seconds", 600).Send();
    // Names and keys are snake_case, at most 40 characters (Firebase limit); string values are cut at 100.
    public sealed class AnalyticsEvent
    {
        readonly AnalyticsService service;
        public readonly string Name;
        public readonly List<KeyValuePair<string, object>> Params = new List<KeyValuePair<string, object>>(8);

        internal AnalyticsEvent(AnalyticsService service, string name)
        {
            this.service = service;
            Name = name;
        }

        public AnalyticsEvent Add(string key, string value) => Put(key, value ?? "");
        public AnalyticsEvent Add(string key, int value) => Put(key, value);
        public AnalyticsEvent Add(string key, long value) => Put(key, value);
        public AnalyticsEvent Add(string key, float value) => Put(key, Math.Round(value, 2));
        public AnalyticsEvent Add(string key, double value) => Put(key, Math.Round(value, 2));
        public AnalyticsEvent Add(string key, bool value) => Put(key, value ? 1 : 0);

        AnalyticsEvent Put(string key, object value)
        {
            Params.Add(new KeyValuePair<string, object>(key, value));
            return this;
        }

        public void Send() => service.Send(this);
    }

    // A place events go (Firebase, DataBuckets, the Console).
    public interface IAnalyticsProvider
    {
        void Log(AnalyticsEvent e);
        void SetUserProperty(string name, string value);
    }

    // Sends gameplay / economy events to every provider switched on in AnalyticsSettings. One instance for the whole
    // app (both lifetime scopes register Shared), so Home and the run share the session and the providers.
    // The event list is in AnalyticsEvents.md next to this file.
    public sealed class AnalyticsService
    {
        static AnalyticsService shared;
        public static AnalyticsService Shared => shared ??= new AnalyticsService(AnalyticsSettings.LoadOrDefault());

        // Editor with domain reload off: a new session each Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShared() => shared = null;

        const string InstallIdKey = "analytics.install_id";
        const string SessionCountKey = "analytics.sessions";
        const string RunCountKey = "analytics.runs";

        readonly List<IAnalyticsProvider> providers = new List<IAnalyticsProvider>();
        readonly Dictionary<string, string> userProperties = new Dictionary<string, string>();
        readonly bool enabled;

        // Random id of this install (kept in PlayerPrefs): the same player across sessions, no personal data.
        public string InstallId { get; }
        public string SessionId { get; }
        public int SessionNumber { get; }
        public IReadOnlyDictionary<string, string> UserProperties => userProperties;

        public AnalyticsService(AnalyticsSettings settings)
        {
            InstallId = PlayerPrefs.GetString(InstallIdKey, "");
            if (string.IsNullOrEmpty(InstallId))
            {
                InstallId = Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(InstallIdKey, InstallId);
            }
            SessionId = Guid.NewGuid().ToString("N").Substring(0, 12);
            SessionNumber = PlayerPrefs.GetInt(SessionCountKey, 0) + 1;
            PlayerPrefs.SetInt(SessionCountKey, SessionNumber);
            PlayerPrefs.Save();

            enabled = settings.Enabled;
            if (!enabled) return;
            var dev = Application.isEditor || Debug.isDebugBuild;
            if (settings.LogToConsole && dev) providers.Add(new ConsoleAnalyticsProvider());
            if (settings.DataBuckets && !string.IsNullOrWhiteSpace(settings.DataBucketsApiKey) &&
                (dev || settings.DataBucketsInRelease) && (!Application.isEditor || settings.DataBucketsInEditor))
                providers.Add(new DataBucketsAnalyticsProvider(settings, this));
#if FIREBASE_ANALYTICS && (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (settings.Firebase) providers.Add(new FirebaseAnalyticsProvider(InstallId));
#endif

            SetUserProperty("app_version", Application.version);
            Event("app_open").Add("session_number", SessionNumber).Add("platform", Application.platform.ToString()).Send();
        }

        public AnalyticsEvent Event(string name) => new AnalyticsEvent(this, name);

        internal void Send(AnalyticsEvent e)
        {
            if (!enabled) return;
            foreach (var p in providers)
            {
                try { p.Log(e); }
                catch (Exception ex) { Debug.LogException(ex); } // analytics must never break the game
            }
        }

        // Sticks to the player (player_level, chapter_max...): Firebase user properties, and added to every
        // DataBuckets event. Only sends when the value changed.
        public void SetUserProperty(string name, string value)
        {
            value ??= "";
            if (userProperties.TryGetValue(name, out var old) && old == value) return;
            userProperties[name] = value;
            if (!enabled) return;
            foreach (var p in providers)
            {
                try { p.SetUserProperty(name, value); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        // Counts runs on this install (1 = the very first run), for "what happens in the first N runs".
        public int NextRunNumber()
        {
            var n = PlayerPrefs.GetInt(RunCountKey, 0) + 1;
            PlayerPrefs.SetInt(RunCountKey, n);
            return n;
        }
    }
}
