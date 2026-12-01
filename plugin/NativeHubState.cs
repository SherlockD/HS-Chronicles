using System;
using System.Collections.Generic;
using HarmonyLib;

internal static class NativeHubState
{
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
        MaxPetTreatsAllowedPerGame = NativeMatch.MaxPetTreatsPerGame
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
