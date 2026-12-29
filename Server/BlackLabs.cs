using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace BlackLabs;

public record ModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.pradus.blacklabs";
    public string Name { get; init; } = "BlackLabs";
    public string Author { get; init; } = "pradus";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } = new("1.0.1");
    public SemanticVersioning.Range SptVersion { get; init; } = new("~5.0.0");
    public bool HasPrepatcher { get; init; }
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; }
    public string License { get; init; } = "MIT";
}

// Runs last, so that it copies The Lab's entry rule after every other mod has changed it.
[Injectable(TypePriority = int.MaxValue)]
public class DarkLabEntry(LocationTable locations, LocaleTable locales, ISptLogger<DarkLabEntry> logger) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (locations.LaboratoryDark?.Base is not { } dark)
        {
            logger.Warning("[BlackLabs] This version of SPT has no dark Lab, nothing changed");
            return Task.CompletedTask;
        }

        // Entry follows The Lab. The game reads Access, the server's data repeats the rule in the two key lists.
        if (locations.Laboratory?.Base is { } normal)
        {
            dark.Access = normal.Access;
            dark.AccessKeys = normal.AccessKeys;
            dark.AccessKeysPvE = normal.AccessKeysPvE;
            dark.MinPlayerLvlAccessKeys = normal.MinPlayerLvlAccessKeys;
        }
        dark.RequiredPlayerLevelMin = 0;

        // config.json sits next to this DLL. A missing file or setting means the map is shown.
        var config = Path.Combine(Path.GetDirectoryName(typeof(DarkLabEntry).Assembly.Location)!, "config.json");
        if (File.Exists(config)
            && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(config))?["showOnMap"]?.GetValue<bool>() == false)
        {
            // The links stay, so the map screen keeps hiding the dark Lab. The client part reads darkChancePercent
            // from the same file and turns that share of Lab raids dark.
            logger.Info("[BlackLabs] showOnMap is off: The Lab (Dark) is hidden, Lab raids can turn dark by chance");
            return Task.CompletedTask;
        }

        // The game only lists a map that no other map names as its high level version. The Lab and the infected Lab
        // name this one. Without the links these are ordinary maps, so the level limits that came with them go too.
        foreach (var map in locations.GetDictionary().Values)
        {
            if (map.Base is not { } lab || lab.HighLevelLocationId != dark.Id) continue;
            lab.HighLevelLocationId = "";
            lab.RequiredPlayerLevelMax = dark.RequiredPlayerLevelMax;
        }

        // The game calls both maps "The Lab". Keep that name in every language and add to it.
        foreach (var language in locales.Global.Values)
        {
            language.AddTransformer(names =>
            {
                foreach (var key in new[] { $"{dark.IdField} Name", dark.Id })
                    if (names!.TryGetValue(key, out var name)) names[key] = $"{name} (Dark)";
                return names;
            });
        }

        // The marker's place on the map screen: just above The Lab, as far as The Labyrinth is from Shoreline.
        dark.IconX = 720;
        dark.IconY = 850;

        logger.Info("[BlackLabs] The Lab (Dark) added to the map screen");
        return Task.CompletedTask;
    }
}
