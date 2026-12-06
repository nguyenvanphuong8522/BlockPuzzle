using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Survivor
{
    public enum SaveSyncResult
    {
        UpToDate,        // both copies were the same
        Uploaded,        // the local copy went to the cloud
        Downloaded,      // the cloud copy replaced the local one
        Busy,            // a sync is already running, or the save changed while waiting: try again later
        CloudTooNew,     // the cloud copy has a higher Version than this build understands: nothing changed
        Failed,          // the store threw (offline...): nothing changed, still Dirty
    }

    // The one copy of the player's progress (PlayerSaveData) in memory, shared by the Home and run scopes, so a
    // change made in a run is seen at once by Home and the other way round. Services read and write `Data` directly
    // (never keep their own copy) and call Commit() after a change: it writes the local store at once.
    // Cloud (UGS Cloud Save later): SyncAsync(cloudStore) at start / on pause / after a run; it uploads, downloads or
    // settles a conflict, using what this device last synced (kept on the device, not in the save).
    public sealed class SaveService
    {
        static SaveService shared;

        // Device-only: set once a save has been created here, so the old per-key PlayerPrefs are never read again
        // (deleting the save file must not bring back old, editable numbers).
        const string CreatedKey = "save.created";

        readonly ILocalSaveStore local;
        readonly string syncedRevisionKey, syncedTicksKey;
        bool syncing;

        public event Action Replaced; // the whole save changed (cloud download, reset): screens should refresh

        public SaveService(ILocalSaveStore local, HomeSettings settings)
        {
            this.local = local;
            syncedRevisionKey = local.Key + ".synced_revision";
            syncedTicksKey = local.Key + ".synced_ticks";
            var data = local.Load();
            if (data != null)
            {
                Data = data;
                if (Upgrade(Data)) Commit();
                return;
            }

            // No save on this device yet: the first, unencrypted version of it, else the old per-key PlayerPrefs (only
            // once), else a new player.
            var plain = new PrefsSaveStore(PrefsSaveStore.PlainKey, false);
            data = plain.Load();
            string source;
            if (data != null) source = "the unencrypted save";
            else if (PlayerPrefs.GetInt(CreatedKey, 0) == 0)
            {
                data = LegacySaveMigration.FromPlayerPrefs(settings, ShopSettings.LoadOrDefault());
                source = "the old PlayerPrefs keys / defaults";
            }
            else
            {
                data = LegacySaveMigration.NewPlayer(settings);
                source = "defaults (the save was lost or deleted)";
            }
            Data = data;
            Upgrade(Data);
            Commit();
            if (local.Load() != null) // written for sure: the plain copy can go
            {
                if (local.Key != plain.Key) plain.Delete();
                PlayerPrefs.SetInt(CreatedKey, 1);
                PlayerPrefs.Save();
            }
            Debug.Log($"[Save] Created the save from {source}.");
        }

        // The local store of this platform: an encrypted file, or encrypted PlayerPrefs on WebGL.
        public static ILocalSaveStore CreateLocalStore()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new PrefsSaveStore();
#else
            return new FileSaveStore();
#endif
        }

        // One instance for the whole app (both lifetime scopes register it). Created on first use.
        public static SaveService Shared =>
            shared ??= new SaveService(CreateLocalStore(), HomeSettings.LoadOrDefault());

        public ILocalSaveStore LocalStore => local;

        // Editor with domain reload off: start each Play from the saved copy.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShared() => shared = null;

        public PlayerSaveData Data { get; private set; }

        public DateTime SavedAtUtc => new DateTime(Data.SavedAtUtcTicks, DateTimeKind.Utc);

        // The cloud copy this device last uploaded or downloaded: its Revision and SavedAtUtcTicks (-1 = never).
        public int SyncedRevision => PlayerPrefs.GetInt(syncedRevisionKey, -1);
        public long SyncedTicks => long.TryParse(PlayerPrefs.GetString(syncedTicksKey, ""), out var t) ? t : -1;

        // Changed since the last sync.
        public bool Dirty => !IsSynced(Data);

        // Picks the winner when both copies changed since the last sync. Default: the one saved last (device clocks;
        // a UGS store can put the server's write time into SavedAtUtcTicks when it loads).
        public Func<PlayerSaveData, PlayerSaveData, PlayerSaveData> ResolveConflict = (mine, cloud) =>
            cloud.SavedAtUtcTicks > mine.SavedAtUtcTicks ? cloud : mine;

        // Call after changing Data: stamps it and writes the local store.
        public void Commit()
        {
            Data.Version = PlayerSaveData.CurrentVersion;
            Data.Revision++;
            Data.SavedAtUtcTicks = DateTime.UtcNow.Ticks;
            local.Save(Data);
        }

        // Compares the local copy with the cloud one and makes them the same.
        public async Task<SaveSyncResult> SyncAsync(ISaveStore cloud)
        {
            if (syncing) return SaveSyncResult.Busy;
            syncing = true;
            try
            {
                var startRevision = Data.Revision;
                var remote = await cloud.LoadAsync();
                if (Data.Revision != startRevision) return SaveSyncResult.Busy;

                if (remote != null && remote.Version > PlayerSaveData.CurrentVersion) return SaveSyncResult.CloudTooNew;

                var localChanged = Dirty;
                var cloudChanged = remote != null && !IsSynced(remote);
                if (remote == null || (localChanged && !cloudChanged))
                    return await UploadAsync(cloud);
                if (!localChanged && !cloudChanged) return SaveSyncResult.UpToDate;
                if (!localChanged || ResolveConflict(Data, remote) == remote)
                {
                    Replace(remote);
                    MarkSynced(remote);
                    return SaveSyncResult.Downloaded;
                }
                return await UploadAsync(cloud);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Sync failed: {e.Message}");
                return SaveSyncResult.Failed;
            }
            finally
            {
                syncing = false;
            }
        }

        async Task<SaveSyncResult> UploadAsync(ISaveStore cloud)
        {
            var copy = Data.Clone(); // changes made while uploading stay Dirty for the next sync
            await cloud.SaveAsync(copy);
            MarkSynced(copy);
            return SaveSyncResult.Uploaded;
        }

        // Takes another copy as the player's progress (cloud download, debug).
        public void Replace(PlayerSaveData data)
        {
            if (data == null) return;
            Upgrade(data);
            Data = data;
            local.Save(Data);
            Replaced?.Invoke();
        }

        bool IsSynced(PlayerSaveData d) => d.Revision == SyncedRevision && d.SavedAtUtcTicks == SyncedTicks;

        void MarkSynced(PlayerSaveData d)
        {
            PlayerPrefs.SetInt(syncedRevisionKey, d.Revision);
            PlayerPrefs.SetString(syncedTicksKey, d.SavedAtUtcTicks.ToString());
            PlayerPrefs.Save();
        }

        // Debug / tests: forgets the save on this device (and what was synced). The next start migrates again.
        public void DeleteLocal()
        {
            local.Delete();
            PlayerPrefs.DeleteKey(syncedRevisionKey);
            PlayerPrefs.DeleteKey(syncedTicksKey);
            PlayerPrefs.Save();
        }

        // Converts an older save to CurrentVersion. True = something changed.
        static bool Upgrade(PlayerSaveData data)
        {
            data.Energy ??= new EnergySave();
            data.Profile ??= new ProfileSave();
            data.Chapters ??= new System.Collections.Generic.List<ChapterSave>();
            data.Talents ??= new TalentSave();
            data.Shop ??= new ShopSave();
            data.Equipment ??= new EquipmentSave();
            data.Challenges ??= new System.Collections.Generic.List<ChallengeSave>();
            data.Tutorial ??= new TutorialSave();
            data.Tutorial.Done ??= new System.Collections.Generic.List<string>();
            data.Run ??= new RunSave(); // saves from before run resume: no run to continue (Active = false)
            if (data.Version >= PlayerSaveData.CurrentVersion) return false;
            // Version 1 is the first one: future conversions go here (if (data.Version < 2) { ... }).
            data.Version = PlayerSaveData.CurrentVersion;
            return true;
        }
    }
}
