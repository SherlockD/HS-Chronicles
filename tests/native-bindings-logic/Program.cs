// Client-free plugin logic checks compile the crafting hooks, the home/strings/status helpers and selected
// Arena, matchmaking and gameplay rank hooks. The metadata checks against client libraries stay in native-bindings.
bool craftingOnly = args.Contains("--crafting-only");
bool gameplayRankOnly = args.Contains("--gameplay-rank-only");
foreach (string arg in args)
    if (arg != "--crafting-only" && arg != "--gameplay-rank-only") throw new ArgumentException("unknown argument: " + arg);
if (craftingOnly) { NativeCrafting.RunBatchTests(); NativeCrafting.RunHookTests(); return; }
if (gameplayRankOnly) { NativeGameplayRankBoundary.GameplayRankBindingTests.Run(); return; }
string root = RepoRoot.Find("plugin/NativeFormatLock.cs") ?? throw new InvalidOperationException("repository root not found (plugin/NativeFormatLock.cs)");
NativeGameplayRankBoundary.GameplayRankBindingTests.Run();
NativeMatchmakingBoundary.MatchmakingTests.Run();
NativeCrafting.RunBatchTests();
NativeCrafting.RunHookTests();
NativeStringsTests.Run();
NativeHomeTests.Run();
AdventureMenuFlowTests.Run();
NativeArenaBoundary.NativeArena.RunTests();
StatusRoutineTests.Run();
TurnBannerHoldTests.Run();
PluginSourcePins.Run(root);
Console.WriteLine("PASS native-bindings-logic");
