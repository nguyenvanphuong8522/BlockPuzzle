using TMPro;
using UnityEngine;
using VContainer;

namespace Survivor
{
    // Change the player's name (Home, tap the name at the top left). OK saves it (PlayerProfileService.SetName), an
    // invalid name (empty / too long) shows a message and keeps the popup open.
    public sealed class RenamePopup : BasePopup
    {
        [SerializeField] TMP_InputField input;
        [SerializeField] TextMeshProUGUI message;
        [SerializeField] TapButton okButton;
        [SerializeField] TapButton cancelButton;

        PlayerProfileService profile;

        [Inject]
        public void Construct(PlayerProfileService profileService)
        {
            profile = profileService;
            input.characterLimit = PlayerProfileService.MaxNameLength;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.onSubmit.AddListener(_ => Save());
            input.onValueChanged.AddListener(_ => message.text = "");
            okButton.OnPressed = Save;
            cancelButton.OnPressed = Close;
        }

        protected override void OnShow(object d)
        {
            input.text = profile.DisplayName;
            message.text = "";
            input.ActivateInputField();
            input.selectionAnchorPosition = 0;
            input.selectionFocusPosition = input.text.Length;
        }

        void Save()
        {
            if (!IsShown) return;
            if (!profile.SetName(input.text))
            {
                message.text = Loc.Format("profile.invalid_name", PlayerProfileService.MaxNameLength);
                return;
            }
            Close();
        }
    }
}
