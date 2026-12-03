#if ENGINE_SOURCE
using System;

internal static class NativeCampaignKey
{
    internal static T Resolve<T>(string key) where T : struct, Enum =>
        key != null && Enum.IsDefined(typeof(T), key) ? (T)Enum.Parse(typeof(T), key)
            : throw new InvalidOperationException("Unknown campaign " + typeof(T).Name + " key: " + key);
}
#endif
