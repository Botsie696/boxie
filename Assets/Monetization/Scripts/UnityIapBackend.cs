#if UNITY_IAP
using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Services.Core;
using UnityEngine.Purchasing;

// The real App Store / Google Play store for Remove Ads, on Unity IAP 5 (com.unity.purchasing 5.4+, StoreController API).
// Compiled only with the UNITY_IAP scripting define (iOS + Android) and used only when AdsConfig.UseDebugStore = false;
// until then the fake DebugStoreBackend runs. See AdsConfig for the productionize steps.
//
//   launch   : Connect -> FetchProducts(Remove Ads) -> FetchPurchases -> every owned Remove Ads order -> Store.Grant
//              (a reinstall / new phone on the same Apple ID / Google account gets ad-free back without a tap)
//   buy      : PurchaseProduct -> OnPurchasePending -> Store.Grant, then ConfirmPurchase (grant BEFORE confirm, as Unity says)
//   restore  : iOS / macOS RestoreTransactions (Apple requires the button) -> Unity re-fetches -> OnPurchasesFetched;
//              Google has no restore call: FetchPurchases re-reads what the account owns
//   never revokes: an empty / offline fetch is not proof the player lost the purchase (Google drops unmatched orders offline)
public class UnityIapBackend : IStoreBackend
{
    StoreController sc;
    bool connected, connecting, productsReady;
    Product removeAds;
    Action<bool, string> buyDone, restoreDone;
    float restoreStartedAt;

    public void Init() { Connect(); }

    async void Connect()
    {
        if (connected || connecting) return;
        connecting = true;
        try
        {
            if (sc == null)
            {
                sc = UnityIAPServices.StoreController();
                sc.OnProductsFetched += OnProductsFetched;
                sc.OnProductsFetchFailed += f => Debug.LogWarning("[Store] products fetch failed: " + f);
                sc.OnPurchasesFetched += OnPurchasesFetched;
                sc.OnPurchasesFetchFailed += f => { Debug.LogWarning("[Store] purchases fetch failed: " + f); FinishRestore(); };
                sc.OnPurchasePending += OnPurchasePending;
                sc.OnPurchaseConfirmed += OnPurchaseConfirmed;
                sc.OnPurchaseFailed += o => OnPurchaseFailed(o.FailureReason.ToString(), "" + o.Details);
                sc.OnPurchaseDeferred += o => OnPurchaseDeferred();
                sc.OnStoreDisconnected += d =>
                {
                    Debug.LogWarning("[Store] disconnected: " + d);
                    connected = false;
                    FailBuy("STORE NOT AVAILABLE - TRY AGAIN");
                    FinishRestore();
                };
            }
            // IAP 5 sits on Unity Gaming Services core; harmless when it is already up
            if (UnityServices.State == ServicesInitializationState.Uninitialized) await UnityServices.InitializeAsync();
            await sc.Connect();
            connected = true;
            Debug.Log("[Store] connected, fetching " + AdsConfig.RemoveAdsProductId);
            sc.FetchProducts(new List<ProductDefinition> { new ProductDefinition(AdsConfig.RemoveAdsProductId, ProductType.NonConsumable) });
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Store] connect failed: " + e.Message);
            connected = false;
        }
        finally { connecting = false; }
    }

    void OnProductsFetched(List<Product> products)
    {
        foreach (Product p in products)
            if (p != null && p.definition != null && p.definition.id == AdsConfig.RemoveAdsProductId) removeAds = p;
        productsReady = true;
        Debug.Log("[Store] products fetched: " + products.Count + (removeAds != null ? ", Remove Ads " + PriceOf(AdsConfig.RemoveAdsProductId) : ", Remove Ads NOT FOUND (check the id in App Store Connect / Play Console)"));
        sc.FetchPurchases();   // what this account already owns -> grants (launch restore)
    }

    public string PriceOf(string productId)
    {
        Product p = productId == AdsConfig.RemoveAdsProductId ? removeAds : null;
        if (p == null || p.metadata == null || string.IsNullOrEmpty(p.metadata.localizedPriceString)) return null;
        return p.metadata.localizedPriceString;
    }

    public void Buy(string productId, Action<bool, string> done)
    {
        if (!connected || !productsReady || removeAds == null)
        {
            Connect();   // try again in the background; the next tap can work
            done?.Invoke(false, "STORE NOT AVAILABLE - TRY AGAIN");
            return;
        }
        buyDone = done;
        Debug.Log("[Store] purchase " + productId);
        sc.PurchaseProduct(removeAds);
    }

    public void Restore(Action<bool, string> done)
    {
        if (!connected)
        {
            Connect();
            done?.Invoke(false, "STORE NOT AVAILABLE - TRY AGAIN");
            return;
        }
        restoreDone = done;
        restoreStartedAt = Time.realtimeSinceStartup;
        Debug.Log("[Store] restore");
#if (UNITY_IOS || UNITY_STANDALONE_OSX || UNITY_TVOS || UNITY_VISIONOS) && !UNITY_EDITOR   // the editor's fake store has no restore call
        sc.RestoreTransactions((success, error) =>
        {
            if (!success)
            {
                Debug.LogWarning("[Store] restore failed: " + error);
                CallRestore(false, "RESTORE FAILED - TRY AGAIN");
                return;
            }
            sc.FetchPurchases();   // Unity re-fetches after a restore too; ours makes sure OnPurchasesFetched comes
        });
#else
        sc.FetchPurchases();
#endif
        // the store can stay silent (no network): never leave the sheet on "RESTORING..."
        float started = restoreStartedAt;
        AdsRunner.After(15f, () => { if (restoreDone != null && restoreStartedAt == started) FinishRestore(); });
    }

    void OnPurchasesFetched(Orders orders)
    {
        int owned = 0;
        foreach (var o in orders.ConfirmedOrders) owned += GrantAll(o);
        // a pending order is (re)delivered through OnPurchasePending, which grants and confirms it
        Debug.Log("[Store] purchases fetched: " + owned + " owned Remove Ads order(s)");
        FinishRestore();
    }

    void OnPurchasePending(PendingOrder order)
    {
        int n = GrantAll(order);
        Debug.Log("[Store] purchase pending -> granted " + n + ", confirming");
        sc.ConfirmPurchase(order);
        if (n > 0) CallBuy(true, "THANK YOU!  ADS REMOVED");
    }

    void OnPurchaseConfirmed(Order order)
    {
        if (order is FailedOrder failed)
            Debug.LogWarning("[Store] confirm failed: " + failed.FailureReason + " - " + failed.Details + " (entitlement kept; redelivered next launch)");
        else Debug.Log("[Store] purchase confirmed");
    }

    void OnPurchaseFailed(string why, string details)
    {
        Debug.Log("[Store] purchase failed: " + why + " - " + details);
        if (why.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0) CallBuy(false, "PURCHASE CANCELLED");
        else if (why.IndexOf("Duplicate", StringComparison.OrdinalIgnoreCase) >= 0 || why.IndexOf("AlreadyOwned", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            // already bought on this account: re-read and grant instead of failing
            sc.FetchPurchases();
            CallBuy(false, "ALREADY OWNED - TAP RESTORE PURCHASES");
        }
        else CallBuy(false, "PURCHASE FAILED - TRY AGAIN");
    }

    void OnPurchaseDeferred()
    {
        // Ask to Buy / a slow payment: the grant arrives later through OnPurchasePending
        Debug.Log("[Store] purchase deferred (waiting for approval)");
        CallBuy(false, "WAITING FOR APPROVAL");
    }

    static int GrantAll(Order order)
    {
        int n = 0;
        if (order == null || order.CartOrdered == null) return 0;
        foreach (var item in order.CartOrdered.Items())
        {
            if (item == null || item.Product == null || item.Product.definition == null) continue;
            Store.Grant(item.Product.definition.id);
            if (item.Product.definition.id == AdsConfig.RemoveAdsProductId) n++;
        }
        return n;
    }

    void FailBuy(string msg) { CallBuy(false, msg); }

    void CallBuy(bool ok, string msg)
    {
        var d = buyDone;
        buyDone = null;
        d?.Invoke(ok, msg);
    }

    void FinishRestore()
    {
        if (restoreDone == null) return;
        CallRestore(Ads.Removed, Ads.Removed ? "PURCHASES RESTORED" : "NOTHING TO RESTORE");
    }

    void CallRestore(bool ok, string msg)
    {
        var d = restoreDone;
        restoreDone = null;
        d?.Invoke(ok, msg);
    }
}
#endif
