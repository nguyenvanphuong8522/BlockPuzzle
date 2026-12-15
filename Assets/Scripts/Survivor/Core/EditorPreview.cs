using System;

namespace Survivor
{
    // Editor-only picture of a config asset (companion, item, enemy, boss): shown in the Game Config window list and
    // header, and next to the field in the Inspector. Never read by the game.
    // Stored as the picture's GUID + local file id (a sprite inside a PNG), not as an object reference, so the config
    // asset does not pull the picture into a build. Drawn as a normal object field by EditorPreviewDrawer (Editor).
    // Fill the empty ones from the game's art: menu "Survivor/Editor Previews/Fill Empty".
    [Serializable]
    public struct EditorPreview
    {
        public string Guid;
        public long FileId;

        public bool IsSet => !string.IsNullOrEmpty(Guid);
    }

    // A config asset that has an EditorPreview (the Game Config window looks for this).
    public interface IHasEditorPreview
    {
        EditorPreview Preview { get; set; }
    }
}
