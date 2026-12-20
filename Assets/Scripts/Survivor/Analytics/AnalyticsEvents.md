# Analytics events

Sent through `AnalyticsService` (one shared instance, registered in both lifetime scopes) to every provider
switched on in `Resources/AnalyticsSettings.asset`:

- **Console**: Editor and development builds, one line per event.
- **Firebase**: Android / iOS. Needs the Firebase Unity SDK, `google-services.json` / `GoogleService-Info.plist`, and the
  scripting defines `FIREBASE_ANALYTICS` (and `FIREBASE_CRASHLYTICS` for crash reports).
- **DataBuckets**: raw JSON per event (development builds by default). Needs this game's API key in the settings asset.

Every DataBuckets row also carries `event_name`, `app_name`, `device_id` (random install id), `session_id`,
`platform`, `_ts` (ms) and the user properties.

## How to log

```csharp
analytics.Event("run_end").Add("result", "win").Add("seconds", 600).Send();
analytics.SetUserProperty("player_level", level.ToString());
```

`AnalyticsService` is already injected into `ChapterService`, `EnergyService`, `GemService` / `GoldService`,
`PlayerProfileService`, `ShopService`, `TalentService`, `EquipmentService`, `TutorialService` and `PopupController`.

## Events

Every event was removed on 2026-12-16; they come back one step at a time. List each new event here.

| Event | Where | Parameters |
|---|---|---|
| `run_start` | `GameController.BeginRun` (a new run, not a resumed one) | `chapter` (chapter or challenge asset name) |
| `run_end` | `GameController.End` (result screen) | `chapter`, `result` (win / lose), `seconds` (game time) |

Names follow Firebase limits: event / parameter names up to 40 characters, at most 25 parameters, text values up to 100
characters, user property values up to 36.
