using System;
using System.IO;
using UnityEngine;

namespace Survivor
{
    // The save as an encrypted file (SaveCodec) in Application.persistentDataPath.
    // Safe writes: the new copy goes to "<file>.tmp" first, the current file becomes "<file>.bak", then the tmp file
    // takes its place - so a crash or a full disk while saving never leaves the player without a good copy. Loading
    // reads the file, the tmp and the backup and keeps the valid one with the highest Revision. When none is valid,
    // the damaged files are kept aside ("<file>.corrupt-<time>") instead of being overwritten.
    public sealed class FileSaveStore : LocalSaveStoreBase
    {
        public const string DefaultFileName = "player.sav";

        public FileSaveStore(string fileName = DefaultFileName, string folder = null)
        {
            Folder = folder ?? Application.persistentDataPath;
            FilePath = Path.Combine(Folder, fileName);
            Key = "save.file." + Path.GetFileNameWithoutExtension(fileName);
        }

        public override string Key { get; }
        public string Folder { get; }
        public string FilePath { get; }

        string TmpPath => FilePath + ".tmp";
        string BakPath => FilePath + ".bak";

        public override PlayerSaveData Load()
        {
            PlayerSaveData best = null;
            string from = null;
            foreach (var path in new[] { FilePath, TmpPath, BakPath })
            {
                var data = Read(path);
                if (data != null && (best == null || data.Revision > best.Revision))
                {
                    best = data;
                    from = path;
                }
            }
            if (best != null)
            {
                if (from != FilePath) Debug.LogWarning($"[Save] Main save file missing or damaged: restored from {Path.GetFileName(from)}.");
                return best;
            }

            if (File.Exists(FilePath) || File.Exists(BakPath))
            {
                var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                foreach (var path in new[] { FilePath, BakPath })
                    if (File.Exists(path))
                        TryIo(() => File.Copy(path, $"{path}.corrupt-{stamp}", true));
                Debug.LogError("[Save] Every save file is damaged or was edited: kept aside as .corrupt-*, starting a new save.");
            }
            return null;
        }

        public override void Save(PlayerSaveData data)
        {
            var text = SaveCodec.Encode(data.ToJson());
            TryIo(() =>
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(TmpPath, text);
                if (File.Exists(FilePath))
                {
                    if (File.Exists(BakPath)) File.Delete(BakPath);
                    File.Move(FilePath, BakPath);
                }
                File.Move(TmpPath, FilePath);
            });
        }

        public override void Delete()
        {
            foreach (var path in new[] { FilePath, TmpPath, BakPath })
                if (File.Exists(path))
                    TryIo(() => File.Delete(path));
        }

        PlayerSaveData Read(string path)
        {
            if (!File.Exists(path)) return null;
            string text = null;
            if (!TryIo(() => text = File.ReadAllText(path))) return null;
            if (!SaveCodec.TryDecode(text, out var json))
            {
                Debug.LogWarning($"[Save] {Path.GetFileName(path)} is damaged or was edited: ignored.");
                return null;
            }
            return Parse(json, Path.GetFileName(path));
        }

        static bool TryIo(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] File error: {e.Message}");
                return false;
            }
        }
    }
}
