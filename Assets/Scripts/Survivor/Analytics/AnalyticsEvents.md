# Analytics events

Sent through `AnalyticsService` (one shared instance, registered in both lifetime scopes) to every provider
switched on in `Resources/AnalyticsSettings.asset`:

- **Console**: Editor and development builds, one line per event.
- **Firebase**: Android / iOS. Needs the Firebase Unity SDK, `google-services.json` / `GoogleService-Info.plist`, and the
  scripting defines `FIREBASE_ANALYTICS` (and `FIREBASE_CRASHLYTICS` for crash reports).
- **DataBuckets**: raw JSON per event (development builds by default). Needs this game's API key in the settings asset.

Every DataBuckets row also carries `event_name`, `app_name`, `device_id` (random install id), `session_id`,
`platform`, `_ts` (ms) and the user properties.

## User properties

| Name | Value |
|---|---|
| `app_version` | `Application.version` |
| `player_level` | account level (`PlayerProfileService`) |
| `chapter_max` | chapters cleared in a row from chapter 1 |

## Events

| Event | Where | Parameters |
|---|---|---|
| `app_open` | app start | `session_number`, `platform` |
| `run_start` | `GameController.BeginRun` | `run_number`, `mode` (chapter / challenge), `chapter`, `chapter_index`, `player_level`, `hero_hp`, `hero_atk` |
| `level_up_show` | card screen opens | run fields, `kind` (companion / item / chest), `level`, `seconds`, `option_1..3` |
| `level_up_choose` | card picked | run fields, `kind`, `level`, `seconds`, `pick`, `pick_index`, `options` |
| `boss_defeat` | a boss dies | run fields, `boss`, `seconds`, `real_seconds`, `level`, `hp_left` |
| `run_end` | result screen / pause Quit / pause Restart | run fields, `result` (win / lose / quit / restart), `seconds`, `real_seconds`, `level`, `kills`, `boss_kills`, `hp_left`, `first_clear`, `companions` |
| `resource_earn` / `resource_spend` | every gem / gold / energy change | `currency` (gem / gold / energy), `amount`, `reason`, `balance` |
| `talent_buy` | talent node bought | `node`, `stat`, `talent_level`, `cost` |
| `talent_milestone` | talent milestone bought | `milestone`, `cost` |
| `equip_merge` / `equip_salvage` / `equip_upgrade` | gear actions | `item`, `rarity` / `materials` / `slot`, `slot_level` |
| `tutorial_step` / `tutorial_complete` | tutorial overlay | `tutorial`, `step` |
| `iap_purchase` / `iap_fail` | gem packs | `pack`, `product`, `price`, `gems` |
| `player_level_up` | account level up | `player_level` |
| `popup_open` | any popup but the level-up cards | `popup` (type name) |

"Run fields" = `run_number` (runs on this install, 1 = first), `mode`, `chapter`.

Card ids (`pick`, `option_n`): `companion:<asset>:<level offered>`, `item:<asset>:<pick count>`, `fusion:<asset>:1`,
`heal`, `might`, `magnet`.

Resource reasons: `run`, `challenge`, `run_end`, `chapter_reward`, `patrol`, `gold_offer`, `gold_offer:<id>`,
`energy_pack`, `talent_node`, `talent_milestone`, `equip_slot`, `iap:<pack>`, `debug`.

Names follow Firebase limits: event / parameter names up to 40 characters, at most 25 parameters, text values up to 100
characters, user property values up to 36.
