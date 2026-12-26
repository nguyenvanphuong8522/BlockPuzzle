using System;
using TMPro;
using UnityEngine;

namespace Survivor
{
    public sealed class ReviveData
    {
        public int GemCost;
        public Func<int> Gems;           // the player's gems now (read again after a failed purchase)
        public bool AdAvailable;         // show the "watch an ad" button
        public Func<bool> OnGem;         // pays and revives; false = not enough gems (the popup stays)
        public Action<Action<bool>> OnAd; // shows the ad; calls back true = revived, false = no reward (the popup stays)
        public Func<float> AdRemaining;  // seconds left of the ad playing (a countdown while it plays; 0 = none shown)
        public Action OnGiveUp;          // Game Over
    }

    // Shown when the hero dies (GameController): revive for gems, revive for a rewarded ad, or give up.
    // Prefab: menu "Survivor/Add revive popup" (HomeUiBuilder). Texts: Localization.csv revive.*.
    public sealed class RevivePopup : BasePopup
    {
        [SerializeField] TapButton gemButton;
        [SerializeField] TextMeshProUGUI gemCostText;
        [SerializeField] TapButton adButton;
        [SerializeField] TapButton giveUpButton;
        [SerializeField] TextMeshProUGUI balanceText;
        [SerializeField] TextMeshProUGUI statusText;

        ReviveData data;
        bool busy; // an ad is playing: ignore taps until it reports back

        protected override void OnShow(object d)
        {
            data = (ReviveData)d;
            busy = false;
            gemButton.OnPressed = PayGems;
            adButton.OnPressed = WatchAd;
            giveUpButton.OnPressed = GiveUp;
            adButton.gameObject.SetActive(data.AdAvailable);
            if (statusText != null) statusText.text = "";
            Refresh();
            Loc.Changed += Refresh;
        }

        protected override void OnHide() => Loc.Changed -= Refresh;

        void Refresh()
        {
            if (data == null) return;
            var gems = data.Gems != null ? data.Gems() : 0;
            gemCostText.text = data.GemCost.ToString();
            gemCostText.color = gems >= data.GemCost ? Color.white : new Color(0.88f, 0.47f, 0.43f);
            if (balanceText != null) balanceText.text = Loc.Format("revive.balance", gems);
        }

        void PayGems()
        {
            if (busy || data == null) return;
            if (data.OnGem != null && data.OnGem())
            {
                Close();
                return;
            }
            if (statusText != null) statusText.text = Loc.Get("revive.not_enough");
            Refresh();
        }

        void WatchAd()
        {
            if (busy || data?.OnAd == null) return;
            busy = true;
            data.OnAd(revived =>
            {
                busy = false;
                if (statusText != null) statusText.text = "";
                if (revived) Close();
                else if (statusText != null) statusText.text = Loc.Get("revive.ad_failed");
            });
        }

        // While the ad plays: a countdown in the status line.
        void Update()
        {
            if (!busy || statusText == null || data?.AdRemaining == null) return;
            var left = Mathf.CeilToInt(data.AdRemaining());
            if (left > 0) statusText.text = Loc.Format("revive.ad_playing", left);
        }

        void GiveUp()
        {
            if (busy || data == null) return;
            Close();
            data.OnGiveUp?.Invoke();
        }

        // Keyboard / gamepad: Submit = pay gems, Cancel = give up.
        public void HandleInput(bool submit, bool cancel)
        {
            if (!IsShown) return;
            if (submit) PayGems();
            else if (cancel) GiveUp();
        }
    }
}
