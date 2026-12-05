#if FIREBASE_REMOTE_CONFIG
using System;
using System.Collections.Generic;
using Firebase.Extensions;
using Firebase.RemoteConfig;
using UnityEngine;

// Firebase Remote Config behind RemoteTuning. Compiled only with the FIREBASE_REMOTE_CONFIG define (FirebaseRemoteConfig
// package imported). Fetches + activates once per launch (store builds at most every RemoteTuning.FetchEveryMinutes) and
// hands RemoteTuning every value the console / rc.mjs set for this player (A/B splits included). Keys left at
// "use in-app default" are not sent, so the game keeps its built-in number for them.
public class FirebaseRemoteTuningBackend : RemoteTuning.IBackend
{
    public string Name => "Firebase";

    public void Fetch(Action<Dictionary<string, string>, string> done)
    {
        FirebaseBoot.WhenReady(ok =>
        {
            if (!ok) { done(null, "firebase unavailable"); return; }
            FirebaseRemoteConfig rc = FirebaseRemoteConfig.DefaultInstance;
            ulong every = Debug.isDebugBuild ? 0UL : (ulong)RemoteTuning.FetchEveryMinutes * 60000UL;
            var settings = new ConfigSettings { FetchTimeoutInMilliseconds = 8000, MinimumFetchIntervalInMilliseconds = every };
            rc.SetConfigSettingsAsync(settings).ContinueWithOnMainThread(_ =>
                rc.FetchAndActivateAsync().ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted || task.IsCanceled)
                    {
                        done(null, "fetch failed: " + (task.Exception?.GetBaseException().Message ?? "cancelled"));
                        return;
                    }
                    var map = new Dictionary<string, string>();
                    foreach (var kv in rc.AllValues)
                        if (kv.Value.Source == ValueSource.RemoteValue) map[kv.Key] = kv.Value.StringValue;
                    done(map, task.Result ? "fetched new values" : "fetched, no change (" + rc.Info.LastFetchStatus + ")");
                }));
        });
    }
}
#endif
