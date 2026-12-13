using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Survivor
{
    // Rewarded video ads. There is no ad SDK yet: hook one up here (ShowRewarded / IsRewardedReady) and every caller
    // (revive popup...) works unchanged. Until then a fake ad plays: the player waits FakeAdSeconds (real time), then
    // gets the reward, so the flows can be tested with a realistic wait.
    //   placement: where the ad is shown ("revive"), for the SDK's placements and analytics.
    //   onDone(true) = the player watched the whole ad, give the reward; onDone(false) = skipped / failed / no ad.
    public sealed class AdService
    {
        const float FakeAdSeconds = 30f;

        float fakeEndsAt = -1f;

        public bool IsRewardedReady(string placement) => true;

        // Seconds left of the ad playing now (0 = none). With a real SDK the ad covers the screen, so this stays 0.
        public float Remaining => fakeEndsAt < 0f ? 0f : Mathf.Max(0f, fakeEndsAt - Time.unscaledTime);

        public bool IsPlaying => fakeEndsAt >= 0f;

        public void ShowRewarded(string placement, Action<bool> onDone)
        {
            if (IsPlaying) return;
            Debug.Log($"[Ads] Rewarded '{placement}': no ad SDK yet, fake ad of {FakeAdSeconds:0} s.");
            PlayFake(onDone).Forget();
        }

        async UniTaskVoid PlayFake(Action<bool> onDone)
        {
            fakeEndsAt = Time.unscaledTime + FakeAdSeconds;
            await UniTask.Delay(TimeSpan.FromSeconds(FakeAdSeconds), ignoreTimeScale: true);
            fakeEndsAt = -1f;
            onDone?.Invoke(true);
        }
    }
}
