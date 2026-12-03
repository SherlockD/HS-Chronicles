using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

internal static class NativeHubState
{
    private static readonly FieldInfo BarLoggedIn = AccessTools.Field(typeof(BnetBar), "m_isLoggedIn")
        ?? throw new MissingFieldException(nameof(BnetBar), "m_isLoggedIn");

    // This flag lets the bar run its native layout without starting a Battle.net login.
    internal static void SetBarLayoutReady(BnetBar bar, bool ready) => BarLoggedIn.SetValue(bar, ready);

    internal static NetCache.NetCacheFeatures CreateFeatures() => new NetCache.NetCacheFeatures
    {
        // The client enumerates these lists even when the offline campaign adds no native denials.
        ConstructedCardDenylist = new List<int>(),
        SideboardCardDenylist = new List<int>(),
        StandardCardDenylist = new List<int>(),
        WildCardDenylist = new List<int>(),
        DuelsCardDenylist = new List<int>(),
        TavernBrawlCardDenylist = new List<int>(),
        ArenaCardDenylist = new List<int>(),
        VFXDenylist = new List<string>(),
        PetSkinsDenylist = new List<int>(),
        PetEventDenylist = new List<int>(),
        PetSkinsHSEnabled = true,
        EnableArenaPhaseMessages = true,
        EnableArenaPhaseMessageFTUXTracking = true,
        MaxPetTreatsAllowedPerGame = NativeMatch.MaxPetTreatsPerGame,
        MassPackOpeningEnabled = true,
        MassPackOpeningPackLimit = LocalProfile.MassPackLimit,
        MassPackOpeningGoldenPackLimit = LocalProfile.MassPackLimit,
        MassPackOpeningHooverChunkSize = LocalProfile.MassPackChunk
    };

    internal static void InstallMenuHighlightGuard(Harmony harmony)
    {
        var update = AccessTools.Method(typeof(BnetBarMenuButton), "UpdateHighlight", Type.EmptyTypes)
            ?? throw new MissingMethodException(nameof(BnetBarMenuButton), "UpdateHighlight");
        harmony.Patch(update, prefix: new HarmonyMethod(typeof(NativeHubState), nameof(HighlightVisibleMenuButton)));
    }

    // The hidden bar's button has not initialized its highlight actor.
    private static bool HighlightVisibleMenuButton(BnetBarMenuButton __instance) => __instance.gameObject.activeInHierarchy;
}
