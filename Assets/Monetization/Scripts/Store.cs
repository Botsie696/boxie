using System;
using System.Collections;
using UnityEngine;

// In-app purchases. Only one product for now: Remove Ads (non-consumable, $1.99).
// Removes interstitials (and banners if ever added); rewarded ads stay, because the player chooses those.
//
//   Store.BuyRemoveAds((ok, msg) => ...);
//   Store.Restore((ok, msg) => ...);     // Apple requires a visible Restore Purchases button (RemoveAdsSheet has it)
// ok on Restore = Remove Ads is owned after it. Backends: DebugStoreBackend (below, now) / UnityIapBackend (UNITY_IAP define).
public interface IStoreBackend
{
    void Init();
    string PriceOf(string productId);                         // localized price, or null until the store answers
    void Buy(string productId, Action<bool, string> done);    // ok, message
    void Restore(Action<bool, string> done);
}

public static class Store
{
    static IStoreBackend backend;
    public static bool Busy { get; private set; }

    public static void Init()
    {
        if (backend != null) return;
#if UNITY_IAP
        if (!AdsConfig.UseDebugStore) backend = new UnityIapBackend();   // real App Store / Google Play (UnityIapBackend.cs)
#else
        if (!AdsConfig.UseDebugStore) Debug.LogError("[Store] UseDebugStore is false but the UNITY_IAP define is missing - the FAKE store is running");
#endif
        if (backend == null) backend = new DebugStoreBackend();
        Log("[Store] backend " + backend.GetType().Name);
        backend.Init();
    }

    public static string RemoveAdsPrice
    {
        get { Init(); return backend.PriceOf(AdsConfig.RemoveAdsProductId) ?? AdsConfig.RemoveAdsFallbackPrice; }
    }

    public static void BuyRemoveAds(Action<bool, string> done)
    {
        Init();
        if (Ads.Removed) { done?.Invoke(true, "ADS ALREADY REMOVED"); return; }
        if (Busy) { done?.Invoke(false, null); return; }
        Busy = true;
        backend.Buy(AdsConfig.RemoveAdsProductId, (ok, msg) =>
        {
            Busy = false;
            if (ok) Ads.SetRemoved(true);
            done?.Invoke(ok, msg);
        });
    }

    public static void Restore(Action<bool, string> done)
    {
        Init();
        if (Busy) { done?.Invoke(false, null); return; }
        Busy = true;
        backend.Restore((ok, msg) => { Busy = false; done?.Invoke(ok, msg); });
    }

    /// <summary>A [Store] line. Like Ads.Log: release phone builds drop Debug.Log, so test builds (Google test ad units)
    /// also print it to stdout - it shows in the Xcode console (filter "[Store]"). Store builds print nothing.</summary>
    public static void Log(string msg)
    {
        Debug.Log(msg);
        if (AdsConfig.FastTestAds && !Debug.isDebugBuild) Console.WriteLine(msg);
    }

    // called by a backend for every owned product it learns about (purchase, restore, or a receipt at launch)
    public static void Grant(string productId)
    {
        if (productId == AdsConfig.RemoveAdsProductId) Ads.SetRemoved(true);
    }
}

// Fake store: a stand-in for Apple's purchase sheet (AdsDebugOverlay.ShowStoreSheet). The "receipt" is a PlayerPrefs
// key, so RESTORE works after DEBUG: UN-BUY (which clears the entitlement but keeps the receipt) - like a reinstall.
public class DebugStoreBackend : IStoreBackend
{
    const string ReceiptKey = "Bloop.DebugStore.Receipt.";

    public void Init() { }
    public string PriceOf(string productId) => productId == AdsConfig.RemoveAdsProductId ? AdsConfig.RemoveAdsFallbackPrice : null;

    public void Buy(string productId, Action<bool, string> done)
    {
        AdsDebugOverlay.ShowStoreSheet("Remove Ads", PriceOf(productId), confirmed =>
        {
            if (!confirmed) { done?.Invoke(false, "PURCHASE CANCELLED"); return; }
            AdsRunner.After(0.6f, () =>
            {
                PlayerPrefs.SetInt(ReceiptKey + productId, 1);
                PlayerPrefs.Save();
                Store.Grant(productId);
                done?.Invoke(true, "THANK YOU!  ADS REMOVED");
            });
        });
    }

    public void Restore(Action<bool, string> done)
    {
        AdsRunner.After(0.8f, () =>
        {
            string id = AdsConfig.RemoveAdsProductId;
            if (PlayerPrefs.GetInt(ReceiptKey + id, 0) == 1) { Store.Grant(id); done?.Invoke(true, "PURCHASES RESTORED"); }
            else done?.Invoke(false, "NOTHING TO RESTORE");
        });
    }

    public static void DebugForgetReceipt()
    {
        PlayerPrefs.DeleteKey(ReceiptKey + AdsConfig.RemoveAdsProductId);
        PlayerPrefs.Save();
    }
}

// Tiny scene-independent runner for delays and coroutines (survives scene loads).
public class AdsRunner : MonoBehaviour
{
    static AdsRunner inst;

    static AdsRunner I
    {
        get
        {
            if (inst == null)
            {
                var go = new GameObject("[AdsRunner]");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<AdsRunner>();
            }
            return inst;
        }
    }

    public static void After(float seconds, Action act) => I.StartCoroutine(Wait(seconds, act));
    public static Coroutine Run(IEnumerator routine) => I.StartCoroutine(routine);

    static IEnumerator Wait(float s, Action act)
    {
        yield return new WaitForSecondsRealtime(s);
        act?.Invoke();
    }
}
