using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Survivor
{
    // A place that keeps a PlayerSaveData. Async so a network store fits the same shape: the planned one is Unity
    // Gaming Services Cloud Save (one player-data key holding PlayerSaveData.ToJson()). The game itself always plays on
    // the local copy (ILocalSaveStore, read synchronously at start); a cloud store is only used by SaveService.SyncAsync.
    public interface ISaveStore
    {
        // null = nothing saved there yet.
        Task<PlayerSaveData> LoadAsync();
        Task SaveAsync(PlayerSaveData data);
        Task DeleteAsync();
    }

    // The copy on this device: also readable / writable synchronously, so the game starts without waiting.
    public interface ILocalSaveStore : ISaveStore
    {
        string Key { get; } // names the device-only extras kept beside it (what was last synced)
        PlayerSaveData Load();
        void Save(PlayerSaveData data);
        void Delete();
    }

    // Shared async wrappers for the local stores.
    public abstract class LocalSaveStoreBase : ILocalSaveStore
    {
        public abstract string Key { get; }
        public abstract PlayerSaveData Load();
        public abstract void Save(PlayerSaveData data);
        public abstract void Delete();

        public Task<PlayerSaveData> LoadAsync() => Task.FromResult(Load());

        public Task SaveAsync(PlayerSaveData data)
        {
            Save(data);
            return Task.CompletedTask;
        }

        public Task DeleteAsync()
        {
            Delete();
            return Task.CompletedTask;
        }

        // JSON -> data, null when empty or broken.
        protected static PlayerSaveData Parse(string json, string where)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                return PlayerSaveData.FromJson(json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Could not read {where}: {e.Message}");
                return null;
            }
        }
    }

    // One PlayerPrefs string: encrypted (SaveCodec) on WebGL, where files are awkward; plain JSON only to read the
    // first, unencrypted version of this save ("save.player") once.
    public sealed class PrefsSaveStore : LocalSaveStoreBase
    {
        public const string PlainKey = "save.player";      // first version of the save (plain JSON), only migrated
        public const string EncryptedKey = "save.player.enc";

        readonly bool encrypt;

        public PrefsSaveStore(string key = EncryptedKey, bool encrypt = true)
        {
            Key = key;
            this.encrypt = encrypt;
        }

        public override string Key { get; }

        public override PlayerSaveData Load()
        {
            var text = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(text)) return null;
            if (!encrypt) return Parse(text, $"PlayerPrefs \"{Key}\"");
            if (SaveCodec.TryDecode(text, out var json)) return Parse(json, $"PlayerPrefs \"{Key}\"");
            Debug.LogError($"[Save] PlayerPrefs \"{Key}\" is damaged or was edited: ignored.");
            return null;
        }

        public override void Save(PlayerSaveData data)
        {
            var json = data.ToJson();
            PlayerPrefs.SetString(Key, encrypt ? SaveCodec.Encode(json) : json);
            PlayerPrefs.Save();
        }

        public override void Delete()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    // In memory, as JSON (so it behaves like a remote copy, never shares objects): a stand-in cloud for tests.
    public sealed class MemorySaveStore : ISaveStore
    {
        public string Json;

        public Task<PlayerSaveData> LoadAsync() =>
            Task.FromResult(string.IsNullOrEmpty(Json) ? null : PlayerSaveData.FromJson(Json));

        public Task SaveAsync(PlayerSaveData data)
        {
            Json = data.ToJson();
            return Task.CompletedTask;
        }

        public Task DeleteAsync()
        {
            Json = null;
            return Task.CompletedTask;
        }
    }
}
