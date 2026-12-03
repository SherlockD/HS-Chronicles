using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

internal static class CampaignDeckDeletionHookCheck
{
    internal static void Run()
    {
        Assembly Resolve(object sender, ResolveEventArgs args)
        {
            string file = new AssemblyName(args.Name).Name + ".dll";
            foreach (string dir in new[] { "references/game", "references/bepinex", Path.GetDirectoryName(PinnedSubSpellHooks.BuiltPlugin) })
            {
                string path = Path.Combine(dir, file);
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        }
        var harmony = new Harmony("hs-chronicles.tests.campaign-deletion");
        AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        try
        {
            var screens = Assembly.LoadFrom(PinnedSubSpellHooks.BuiltPlugin).GetType("NativeCampaignScreens", true);
            AccessTools.Method(screens, "InstallDeckDeletionTransport").Invoke(null, new object[] { harmony });
            var network = Assembly.LoadFrom(PinnedSubSpellHooks.ClientLibrary).GetType("Network", true);
            var target = AccessTools.Method(network, "DeleteDeck");
            var prefix = Harmony.GetPatchInfo(target)?.Prefixes.SingleOrDefault(patch => patch.owner == harmony.Id);
            if (prefix == null || !Equals(prefix.PatchMethod.Invoke(null, null), false))
                throw new InvalidOperationException("The installed campaign prefix must suppress the retail deck deletion.");
        }
        finally
        {
            harmony.UnpatchSelf();
            AppDomain.CurrentDomain.AssemblyResolve -= Resolve;
        }
        Console.WriteLine("PASS installed campaign deck deletion prefix");
    }
}
