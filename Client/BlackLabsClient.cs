using System;
using System.IO;
using Audio.SpatialSystem;
using BepInEx;
using EFT;
using EFT.UI.Matchmaker;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using JsonType;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Pradus.BlackLabs;

[BepInPlugin("com.pradus.blacklabs", "pradus-BlackLabs", "1.0.1")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger = null!;

    public override void Load()
    {
        Logger = Log;
        DarkNavMesh.Load();
        foreach (var patch in new[] { typeof(NavMeshPatch), typeof(NoTimeChoicePatch), typeof(IsLabPatch), typeof(SoundPatch), typeof(DarkChancePatch), typeof(NewRaidPatch) })
        {
            // One failing must not take the others with it.
            try { Harmony.CreateAndPatchAll(patch, "com.pradus.blacklabs"); }
            catch (Exception e) { Log.LogError($"{patch.Name} is off: {e}"); }
        }
    }
}

// The dark Lab gets no time choice and counts as a Lab, like the normal one.
[HarmonyPatch(typeof(LocationLevelVariants), nameof(LocationLevelVariants.IsTimeSelectionAllowed))]
internal static class NoTimeChoicePatch
{
    private static void Postfix(LocationSettings.Location location, ref bool __result)
    {
        if (IsLabPatch.IsDark(location)) __result = false;
    }
}

[HarmonyPatch(typeof(LocationLevelVariants), nameof(LocationLevelVariants.IsLaboratoryLocation))]
internal static class IsLabPatch
{
    internal static bool IsDark(LocationSettings.Location location) =>
        string.Equals(location?.Id, "laboratory_dark", StringComparison.OrdinalIgnoreCase);

    private static void Postfix(LocationSettings.Location location, ref bool __result)
    {
        if (IsDark(location)) __result = true;
    }
}

// With showOnMap off the server part leaves the dark Lab linked to The Lab, which keeps it off the map screen.
// The game then swaps the two by character level when a raid starts. This swaps them by chance instead, at every level.
[HarmonyPatch(typeof(LocationLevelVariants), nameof(LocationLevelVariants.ApplyLevelVariantResolution))]
internal static class DarkChancePatch
{
    // The game can run this more than once for one raid, so the roll is kept until the map screen opens again.
    internal static bool? Rolled;

    // The server part's config.json, when the server is in the game's folder. Otherwise 5.
    private static float Chance()
    {
        try
        {
            var config = Path.Combine(Path.GetDirectoryName(Application.dataPath)!, "SPT_Runtime", "user", "mods", "BlackLabs", "config.json");
            return System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(config))!["darkChancePercent"]!.GetValue<float>();
        }
        catch { return 5; }
    }

    private static void Postfix(RaidSettings raidSettings, LocationSettings locationSettings)
    {
        try
        {
            if (raidSettings == null || locationSettings == null || raidSettings.Side == ESideType.Savage) return;
            if (raidSettings.SelectedLocation?.Id is not ("laboratory" or "laboratory_dark")) return;
            if (!LocationLevelVariants.TryGetLocation(locationSettings, "laboratory", out var lab)
                || !LocationLevelVariants.TryGetLocation(locationSettings, "laboratory_dark", out var dark)) return;
            if (string.IsNullOrEmpty(lab.HighLevelLocationId)) return; // showOnMap is on: the player's pick stands

            Rolled ??= UnityEngine.Random.Range(0f, 100f) < Chance();
            raidSettings.SelectedLocation = Rolled.Value ? dark : lab;
            Plugin.Logger.LogInfo(Rolled.Value ? "This Lab raid is dark" : "This Lab raid is normal");
        }
        catch (Exception e) { Plugin.Logger.LogError($"Dark Lab chance failed: {e}"); }
    }
}

[HarmonyPatch(typeof(MatchMakerSelectionLocationScreen), nameof(MatchMakerSelectionLocationScreen.ShowInternal))]
internal static class NewRaidPatch
{
    private static void Prefix() => DarkChancePatch.Rolled = null;
}

// The game's dark Lab has no walkable areas (NavMesh) for its AI scene, so bots shoot but can't take a step.
// The building is the normal Lab's, so its walkable areas fit. NavMeshBundle copies them from the player's own game files.
internal static class DarkNavMesh
{
    private const string Scene = "Laboratory_dark_AI";
    private static NavMeshData _data;

    // At startup, because loading a file while a raid's scenes are loading could lock up the game.
    internal static void Load()
    {
        try
        {
            var path = Path.Combine(Path.GetDirectoryName(typeof(DarkNavMesh).Assembly.Location)!, "laboratory_navmesh.bundle");
            NavMeshBundle.Make(Application.dataPath, path);
            var assets = AssetBundle.LoadFromFile(path)?.LoadAllAssets(Il2CppType.Of<NavMeshData>());
            _data = assets is { Length: > 0 } ? assets[0].TryCast<NavMeshData>() : null;
            if (_data == null)
            {
                Plugin.Logger.LogError($"Dark Lab bots won't move: could not read {path}");
                return;
            }
            _data.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            Plugin.Logger.LogInfo($"Walkable areas read: {_data.name}, {_data.sourceBounds.size.ToString()}");
        }
        catch (Exception e) { Plugin.Logger.LogError($"Dark Lab bots won't move: {e}"); }
    }

    /// <summary>Gives the dark Lab's surface its areas. A surface that has its own is left alone, in case a game update adds them.</summary>
    internal static bool Fill(NavMeshSurface surface)
    {
        if (_data == null || surface.navMeshData != null || surface.gameObject.scene.name != Scene) return false;
        surface.navMeshData = _data;
        return true;
    }
}

// The surface adds its areas to the game here, and takes them out itself when the raid unloads.
[HarmonyPatch(typeof(NavMeshSurface), nameof(NavMeshSurface.OnEnable))]
internal static class NavMeshPatch
{
    private static void Prefix(NavMeshSurface __instance)
    {
        try { if (DarkNavMesh.Fill(__instance)) Plugin.Logger.LogInfo("Walkable areas given to the dark Lab"); }
        catch (Exception e) { Plugin.Logger.LogError($"Walkable areas failed: {e}"); }
    }
}

// The dark Lab's sound scene names the infected Lab's precomputed sound routes. Those mention two doorways the dark Lab
// doesn't have, and the game then uses "not found" (-1) as a place in memory, which can crash it.
// The routes made for the dark Lab are in the game's own files, so point it to those.
[HarmonyPatch(typeof(SpatialAudioDataLoader), nameof(SpatialAudioDataLoader.LoadDataAsync))]
internal static class SoundPatch
{
    private static void Prefix(SpatialAudioDataLoader __instance)
    {
        try
        {
            if (!SceneManager.GetSceneByName("Laboratory_dark_Sound").IsValid()) return;
            var path = __instance._fullPath;
            var right = path.Replace("laboratory_event_sound", "laboratory_dark_sound");
            if (right == path) return; // already right, in case a game update fixes it
            if (!File.Exists(right))
            {
                Plugin.Logger.LogError($"Dark Lab sound is not fixed: no {right}");
                return;
            }
            __instance._fullPath = right;
            Plugin.Logger.LogInfo("Dark Lab uses its own sound routes");
        }
        catch (Exception e) { Plugin.Logger.LogError($"Dark Lab sound is not fixed: {e}"); }
    }
}
