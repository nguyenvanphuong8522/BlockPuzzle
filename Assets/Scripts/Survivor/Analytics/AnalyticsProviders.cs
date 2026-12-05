using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Survivor
{
    // Editor / development builds: one Console line per event.
    sealed class ConsoleAnalyticsProvider : IAnalyticsProvider
    {
        readonly StringBuilder sb = new StringBuilder();

        public void Log(AnalyticsEvent e)
        {
            sb.Clear();
            sb.Append("[Analytics] <color=#5bb450>").Append(e.Name).Append("</color>");
            foreach (var p in e.Params) sb.Append(' ').Append(p.Key).Append('=').Append(AnalyticsJson.Text(p.Value));
            Debug.Log(sb.ToString());
        }

        public void SetUserProperty(string name, string value) => Debug.Log($"[Analytics] user {name}={value}");
    }

    // Raw events as JSON to DataBuckets (POST, header X-API-KEY), each with the user properties, install id,
    // session, time and app name, so one row = one event with everything needed to slice it.
    sealed class DataBucketsAnalyticsProvider : IAnalyticsProvider
    {
        readonly AnalyticsSettings settings;
        readonly AnalyticsService service;
        int failures;

        public DataBucketsAnalyticsProvider(AnalyticsSettings settings, AnalyticsService service)
        {
            this.settings = settings;
            this.service = service;
        }

        public void Log(AnalyticsEvent e)
        {
            var json = new StringBuilder(256).Append('{');
            AnalyticsJson.Field(json, "event_name", e.Name);
            AnalyticsJson.Field(json, "app_name", settings.AppName);
            AnalyticsJson.Field(json, "device_id", service.InstallId);
            AnalyticsJson.Field(json, "session_id", service.SessionId);
            AnalyticsJson.Field(json, "platform", Application.platform.ToString());
            AnalyticsJson.Field(json, "_ts", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            foreach (var p in service.UserProperties) AnalyticsJson.Field(json, p.Key, p.Value);
            foreach (var p in e.Params) AnalyticsJson.Field(json, p.Key, p.Value);
            json.Length--; // last comma
            json.Append('}');
            PostAsync(json.ToString()).Forget();
        }

        // Sent with every event instead (see Log).
        public void SetUserProperty(string name, string value) { }

        async UniTaskVoid PostAsync(string body)
        {
            using var request = new UnityWebRequest(settings.DataBucketsUrl, "POST");
            request.SetRequestHeader("X-API-KEY", settings.DataBucketsApiKey);
            request.SetRequestHeader("Content-Type", "application/json");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = 15;
            try
            {
                await request.SendWebRequest();
            }
            catch (UnityWebRequestException) { } // the result is checked below
            if (request.result == UnityWebRequest.Result.Success) return;
            // Offline or a wrong key: say it a few times, not for every event.
            if (++failures <= 3) Debug.LogWarning($"[Analytics] DataBuckets push failed: {request.error}");
        }
    }

    static class AnalyticsJson
    {
        public static string Text(object value) => value switch
        {
            null => "",
            string s => s.Length > 100 ? s.Substring(0, 100) : s,
            double d => d.ToString(CultureInfo.InvariantCulture),
            float f => f.ToString(CultureInfo.InvariantCulture),
            IFormattable n => n.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()
        };

        public static void Field(StringBuilder sb, string key, object value)
        {
            Quote(sb, key);
            sb.Append(':');
            if (value is string || value == null) Quote(sb, Text(value));
            else sb.Append(Text(value));
            sb.Append(',');
        }

        static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }

#if FIREBASE_ANALYTICS && (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    // Firebase Analytics (+ Crashlytics when FIREBASE_CRASHLYTICS is defined). Events sent before Firebase is ready
    // wait in a queue.
    sealed class FirebaseAnalyticsProvider : IAnalyticsProvider
    {
        readonly Queue<Action> pending = new Queue<Action>();
        bool ready;

        public FirebaseAnalyticsProvider(string userId)
        {
            Firebase.Extensions.TaskExtension.ContinueWithOnMainThread(Firebase.FirebaseApp.CheckAndFixDependenciesAsync(), task =>
            {
                if (task.Result != Firebase.DependencyStatus.Available)
                {
                    Debug.LogError($"[Analytics] Firebase is not available: {task.Result}");
                    pending.Clear();
                    return;
                }
                _ = Firebase.FirebaseApp.DefaultInstance;
#if FIREBASE_CRASHLYTICS
                Firebase.Crashlytics.Crashlytics.ReportUncaughtExceptionsAsFatal = true;
                Firebase.Crashlytics.Crashlytics.SetUserId(userId);
#endif
                Firebase.Analytics.FirebaseAnalytics.SetUserId(userId);
                ready = true;
                while (pending.Count > 0) pending.Dequeue().Invoke();
            });
        }

        public void Log(AnalyticsEvent e)
        {
            if (!ready)
            {
                pending.Enqueue(() => Log(e));
                return;
            }
            var list = new Firebase.Analytics.Parameter[Mathf.Min(e.Params.Count, 25)];
            for (var i = 0; i < list.Length; i++)
            {
                var p = e.Params[i];
                list[i] = p.Value switch
                {
                    int n => new Firebase.Analytics.Parameter(p.Key, n),
                    long n => new Firebase.Analytics.Parameter(p.Key, n),
                    double d => new Firebase.Analytics.Parameter(p.Key, d),
                    _ => new Firebase.Analytics.Parameter(p.Key, AnalyticsJson.Text(p.Value))
                };
            }
            Firebase.Analytics.FirebaseAnalytics.LogEvent(e.Name, list);
        }

        public void SetUserProperty(string name, string value)
        {
            if (!ready)
            {
                pending.Enqueue(() => SetUserProperty(name, value));
                return;
            }
            Firebase.Analytics.FirebaseAnalytics.SetUserProperty(name, value.Length > 36 ? value.Substring(0, 36) : value);
        }
    }
#endif
}
