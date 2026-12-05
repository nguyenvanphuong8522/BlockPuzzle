using System;
using UnityEngine;

namespace Survivor
{
    // Real-money purchases. Only the stub exists for now: plug Unity IAP in by writing another implementation and
    // registering it in HomeLifetimeScope instead of StubStorePurchaser.
    public interface IStorePurchaser
    {
        // Localized price from the store, or null = use the price written in ShopSettings.
        string PriceOf(string productId);

        // Buys a product; done(true) once the store confirms it (may be called later, on the main thread).
        void Purchase(string productId, Action<bool> done);
    }

    // No store yet: in the Editor and development builds every purchase succeeds at once (to test the shop);
    // in release builds it fails with a warning, so nothing is given for free.
    public sealed class StubStorePurchaser : IStorePurchaser
    {
        public static bool Enabled => Application.isEditor || Debug.isDebugBuild;

        public string PriceOf(string productId) => null;

        public void Purchase(string productId, Action<bool> done)
        {
            if (Enabled)
            {
                Debug.Log($"Shop (stub store): '{productId}' bought for free (Editor / development build).");
                done?.Invoke(true);
                return;
            }
            Debug.LogWarning($"Shop: no store is set up, '{productId}' was not bought (IStorePurchaser is the stub).");
            done?.Invoke(false);
        }
    }
}
