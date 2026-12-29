using BossNerf;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Bot.GlobalSettings;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

static void Check(bool success, string label)
{
    if (!success) throw new Exception("FAIL: " + label);
    Console.WriteLine("PASS: " + label);
}
static bool Near(double? actual, double expected) => actual.HasValue && Math.Abs(actual.Value - expected) < 0.00001;
static bool Reject(string json)
{
    try { Settings.Parse(json); return false; }
    catch (InvalidDataException) { return true; }
    catch (System.Text.Json.JsonException) { return true; }
}

var metadata = new Metadata();
var semVer = new SPTarkov.Common.Semver.Implementations.SemanticVersioningSemVer();
Check(semVer.Satisfies(new SemanticVersioning.Version("5.0.0"), metadata.SptVersion), "SPT validator accepts 5.0.0");
Check(semVer.Satisfies(new SemanticVersioning.Version("5.0.1"), metadata.SptVersion), "SPT validator accepts 5.0.1");
Check(!semVer.Satisfies(new SemanticVersioning.Version("4.1.7"), metadata.SptVersion), "SPT validator rejects 4.1.7");
Check(!semVer.Satisfies(new SemanticVersioning.Version("5.0.2"), metadata.SptVersion), "SPT validator rejects unverified subsequent release");

var config = Settings.Parse(File.ReadAllText(args[0]));
Check(config.Roles.Count == Settings.AllowedRoles.Count, "All whitelisted roles in default config");
Check(config.Roles.Count == 40, "40 distinct templates");
Check(!config.VerboseLogging, "Quiet logging default in shipped config");
Check(!Settings.AllowedRoles.Contains("assault") && !Settings.AllowedRoles.Contains("pmcusec") &&
      !Settings.AllowedRoles.Contains("pmcbear") && !Settings.AllowedRoles.Contains("pmcbot"),
      "Scavs, PMCs and Raiders excluded");
Check(Settings.SeasonBackportRoles.All(config.Roles.ContainsKey), "Three exact optional Season Backport IDs");
var legacy = Settings.Parse("""{"enabled":true,"roles":{"bosskilla":{"enabled":false,"healthMultiplier":0.55,"damageMultiplier":1,"spreadMultiplier":1,"firstContactExtraSeconds":0}}}""");
Check(!legacy.VerboseLogging, "Existing configs without verboseLogging default to quiet");
Check(Settings.Parse("""{"schemaVersion":2,"enabled":true,"verboseLogging":true,"roles":{}}""").VerboseLogging, "Verbose logging is opt-in");
Check(legacy.Roles.Count == 4 && !legacy.Roles.ContainsKey("bosstagilla"), "Legacy adds only three new roles");
Check(!legacy.Roles["bosskilla"].Enabled && legacy.Roles["bosskilla"].HealthMultiplier == .55, "Legacy settings preserved");
Check(legacy.Roles["bosspovadyr"].HealthMultiplier == .60 && legacy.Roles["followerpovadyrphantom"].HealthMultiplier == .75, "Legacy defaults match new config");
var newEmpty = Settings.Parse("""{"schemaVersion":2,"enabled":true,"roles":{}}""");
Check(newEmpty.Roles.Count == 0, "New config preserves intentional role omissions");
var disabledSeason = Settings.Parse("""{"enabled":true,"roles":{"bosspovadyr":{"enabled":false,"healthMultiplier":0.9,"damageMultiplier":1,"spreadMultiplier":1,"firstContactExtraSeconds":0}}}""");
Check(!disabledSeason.Roles["bosspovadyr"].Enabled && disabledSeason.Roles["bosspovadyr"].HealthMultiplier == .9, "Legacy explicit optional settings preserved");
var sample = config.Roles["bosskilla"];
Check(Reject("""{"enabled":true,"roles":{"assault":{"enabled":true,"healthMultiplier":0.5,"damageMultiplier":1,"spreadMultiplier":1,"firstContactExtraSeconds":0}}}"""), "Reject normal Scav config");
Check(Reject("""{"enabled":true,"roles":{"bosskilla":{"enabled":true,"healthMultiplier":0,"damageMultiplier":1,"spreadMultiplier":1,"firstContactExtraSeconds":0}}}"""), "Reject invalid multiplier");
Check(Reject("""{"enabled":true,"roles":{"bosskilla":{"enabled":true,"healthMultiplier":0.5,"damageMultiplier":1,"spreadMultiplier":1,"firstContactExtraSeconds":0,"typo":1}}}"""), "Reject unknown config field");
Check(Reject("""{"enabled":true,"roles":{"bosskilla":{"enabled":true}}}"""), "Reject missing config field");

var hp = new MinMax<double>(100, 200);
var body = new BodyPart { Chest = hp, Head = hp, Stomach = hp, LeftArm = hp, RightArm = hp, LeftLeg = hp, RightLeg = hp };
var difficulty = new DifficultyCategories
{
    Aiming = new BotGlobalAimingSettings { FirstContactAddSec = 0.1f, FirstContactAddChance100 = 80 },
    Core = new BotGlobalCoreSettings { DamageCoeff = 1, ScatteringPerMeter = 0.1f, ScatteringClosePerMeter = 0.2f },
    Scattering = new BotGlobalsScatteringSettings { MinScatter = 0.03f, WorkingScatter = 0.15f, MaxScatter = 0.4f },
    Boss = null!, Change = null!, Cover = null!, Grenade = null!, Hearing = null!, Lay = null!,
    Look = null!, Mind = null!, Move = null!, Patrol = null!, Shoot = null!
};
var source = new BotType
{
    BotHealth = new BotTypeHealth { BodyParts = [body, body], Energy = new MinMax<double>(100, 100) },
    BotDifficulty = new Dictionary<string, DifficultyCategories> { ["easy"] = difficulty, ["normal"] = difficulty, ["hard"] = difficulty, ["impossible"] = difficulty },
    BotInventory = new BotTypeInventory()
};
var result = Nerf.Apply(source, sample);
Check(result.BotHealth.BodyParts.Count() == 2, "All body variants preserved");
foreach (var p in result.BotHealth.BodyParts)
{
    foreach (var part in new[] { p.Chest, p.Head, p.Stomach, p.LeftArm, p.RightArm, p.LeftLeg, p.RightLeg })
        Check(part.Min == 60 && part.Max == 120, "HP range scaled");
}
foreach (var (level, diff) in result.BotDifficulty)
{
    Check(Near(diff.Core.DamageCoeff, .75), "Damage " + level);
    Check(Near(diff.Core.ScatteringPerMeter, .14) && Near(diff.Core.ScatteringClosePerMeter, .28), "Core spread " + level);
    Check(Near(diff.Scattering.MinScatter, .042) && Near(diff.Scattering.WorkingScatter, .21) &&
          Near(diff.Scattering.MaxScatter, .56), "Scatter range " + level);
    Check(Near(diff.Aiming.FirstContactAddSec, .45) && diff.Aiming.FirstContactAddChance100 == 100, "First contact " + level);
}
Check(source.BotHealth.BodyParts.First().Head.Min == 100 &&
      Near(source.BotDifficulty["easy"].Core.DamageCoeff, 1) &&
      Near(source.BotDifficulty["easy"].Aiming.FirstContactAddSec, .1), "Shared original template unchanged");
Check(ReferenceEquals(source.BotInventory, result.BotInventory), "Inventory and loot not replaced");
Check(ReferenceEquals(source.BotHealth.Energy, result.BotHealth.Energy), "Energy unchanged");
var noChange = Nerf.Apply(source, sample with { HealthMultiplier = 1, DamageMultiplier = 1, SpreadMultiplier = 1, FirstContactExtraSeconds = 0 });
Check(ReferenceEquals(source.BotHealth, noChange.BotHealth) && ReferenceEquals(source.BotDifficulty, noChange.BotDifficulty), "Neutral settings do not mutate");
var guard = Nerf.Apply(source, config.Roles["followerbully"]);
Check(guard.BotHealth.BodyParts.First().Chest.Max == 150 && Near(guard.BotDifficulty["hard"].Core.DamageCoeff, .85), "Guard independent settings");
var povadyr = Nerf.Apply(source, config.Roles["bosspovadyr"]);
Check(povadyr.BotHealth.BodyParts.First().Head.Max == 120 && Near(povadyr.BotDifficulty["normal"].Core.DamageCoeff, .75), "Povadyr boss settings");
foreach (var role in new[] { "followerpovadyr", "followerpovadyrphantom" })
{
    var follower = Nerf.Apply(source, config.Roles[role]);
    Check(follower.BotHealth.BodyParts.First().Head.Max == 150 && Near(follower.BotDifficulty["normal"].Core.DamageCoeff, .85), role + " independent guard settings");
}
var configPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Mod).Assembly.Location)!, "config.json");
var original = File.Exists(configPath) ? File.ReadAllBytes(configPath) : null;
try
{
    foreach (var verbose in new[] { false, true })
    {
        var runtimeConfig = new Settings { SchemaVersion = 2, Enabled = true, VerboseLogging = verbose,
            Roles = new() { ["bosskilla"] = sample, ["bossboar"] = sample, ["bosspovadyr"] = sample } };
        File.WriteAllText(configPath, System.Text.Json.JsonSerializer.Serialize(runtimeConfig, new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }));
        var log = new RecordingLogger();
        var table = new SPTarkov.Server.Core.Models.Spt.Tables.BotTable { Types = new() { ["bosskilla"] = source }, Base = null!, Core = null! };
        await new Mod(table, log).OnLoadAsync(default);
        Check(log.Successes.Count == 1 && log.Successes[0].Contains("Applied to 1"), "Single summary in either logging mode");
        Check(log.Infos.Count == (verbose ? 1 : 0) && log.Debugs.Count == (verbose ? 1 : 0), "Per-role and optional role logs respect verboseLogging=" + verbose);
        Check(log.Warnings.Count == 1 && log.Errors.Count == 0, "Missing standard bot warning is retained");
        Check(table.Types["bosskilla"]!.BotHealth.BodyParts.First().Head.Min == 60, "Same nerf applied in both logging modes");
    }
    File.WriteAllText(configPath, "invalid");
    var errorLogger = new RecordingLogger();
    await new Mod(new SPTarkov.Server.Core.Models.Spt.Tables.BotTable { Types = new(), Base = null!, Core = null! }, errorLogger).OnLoadAsync(default);
    Check(errorLogger.Errors.Count == 1, "Config errors remain visible");
}
finally
{
    if (original == null) File.Delete(configPath); else File.WriteAllBytes(configPath, original);
}
Console.WriteLine("All tests passed.");

sealed class RecordingLogger : SPTarkov.Common.Models.Logging.ISptLogger<Mod>
{
    public List<string> Successes = [], Infos = [], Debugs = [], Warnings = [], Errors = [];
    public void LogWithColor(string data, Spectre.Console.Color? textColor = null, Spectre.Console.Color? backgroundColor = null, Exception? ex = null) {}
    public void Success(string data, Exception? ex = null) => Successes.Add(data);
    public void Error(string data, Exception? ex = null) => Errors.Add(data);
    public void Warning(string data, Exception? ex = null) => Warnings.Add(data);
    public void Info(string data, Exception? ex = null) => Infos.Add(data);
    public void Debug(string data, Exception? ex = null) => Debugs.Add(data);
    public void Critical(string data, Exception? ex = null) => Errors.Add(data);
    public void Log(Microsoft.Extensions.Logging.LogLevel level, string data, Spectre.Console.Color? textColor = null, Spectre.Console.Color? backgroundColor = null, Exception? ex = null) {}
    public bool IsLogEnabled(Microsoft.Extensions.Logging.LogLevel level) => true;
}
