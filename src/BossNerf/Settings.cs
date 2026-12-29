using System.Text.Json;
using System.Text.Json.Serialization;

namespace BossNerf;

public sealed record Settings
{
    public int SchemaVersion { get; init; } = 1;
    public bool VerboseLogging { get; init; } = false;
    public required bool Enabled { get; init; }
    public required Dictionary<string, RoleSettings> Roles { get; init; }

    public static Settings Parse(string json)
    {
        var config = JsonSerializer.Deserialize<Settings>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("Config vazia.");
        if (config.SchemaVersion is not (1 or 2)) throw new InvalidDataException("schemaVersion deve ser 1 ou 2.");
        if (config.Roles == null) throw new InvalidDataException("roles não pode ser null.");
        foreach (var (role, data) in config.Roles)
        {
            if (!AllowedRoles.Contains(role)) throw new InvalidDataException($"ID não permitido: {role}.");
            if (data == null) throw new InvalidDataException($"Configuração nula: {role}.");
            data.Validate(role);
        }
        // Old settings had no schemaVersion or Season 2 roles. Add only the
        // new roles, never restore deleted vanilla roles or overwrite user values.
        if (config.SchemaVersion == 1)
        {
            foreach (var role in SeasonBackportRoles)
                config.Roles.TryAdd(role, DefaultForSeasonRole(role));
        }
        return config;
    }

    public static readonly IReadOnlySet<string> SeasonBackportRoles = new HashSet<string>(StringComparer.Ordinal)
    {
        "bosspovadyr", "followerpovadyr", "followerpovadyrphantom"
    };

    private static RoleSettings DefaultForSeasonRole(string role)
    {
        bool boss = role == "bosspovadyr";
        return new RoleSettings
        {
            Enabled = true,
            HealthMultiplier = boss ? 0.60 : 0.75,
            DamageMultiplier = boss ? 0.75 : 0.85,
            SpreadMultiplier = boss ? 1.40 : 1.20,
            FirstContactExtraSeconds = boss ? 0.35 : 0.20
        };
    }

    // Exact 5.0.x and SeasonBackport-1.0.0-pre1 bot database IDs. No prefix matching, normal PMCs,
    // Scavs, Rogues, Raiders or unrelated Cultists.
    public static readonly IReadOnlySet<string> AllowedRoles = new HashSet<string>(StringComparer.Ordinal)
    {
        "bossboar",
        "bossboarsniper",
        "bossbully",
        "bossbullyblackdiv",
        "bossgluhar",
        "bosskilla",
        "bosskillaagro",
        "bossknight",
        "bosskojaniy",
        "bosskolontay",
        "bosspartisan",
        "bosspovadyr",
        "bosssanitar",
        "bossscourgeeventlab",
        "bosstagilla",
        "bosstagillaagro",
        "bosswedge",
        "bosswedgelab",
        "bosszryachiy",
        "followerbigpipe",
        "followerbirdeye",
        "followerboar",
        "followerboarclose1",
        "followerboarclose2",
        "followerbully",
        "followerbullyblackdiv",
        "followergluharassault",
        "followergluharscout",
        "followergluharsecurity",
        "followerkojaniy",
        "followerkolontayassault",
        "followerkolontaysecurity",
        "followerpovadyr",
        "followerpovadyrphantom",
        "followersanitar",
        "followerscourgeeventlab",
        "followertagilla",
        "followerwedgelab",
        "followerzryachiy",
        "tagillahelperagro",
    };
}

public sealed record RoleSettings
{
    public required bool Enabled { get; init; }
    public required double HealthMultiplier { get; init; }
    public required double DamageMultiplier { get; init; }
    public required double SpreadMultiplier { get; init; }
    public required double FirstContactExtraSeconds { get; init; }

    public void Validate(string role)
    {
        static void Check(double value, double min, double max, string field, string role)
        {
            if (!double.IsFinite(value) || value < min || value > max)
                throw new InvalidDataException($"{role}.{field}: deve estar entre {min} e {max}.");
        }
        Check(HealthMultiplier, 0.10, 1, nameof(HealthMultiplier), role);
        Check(DamageMultiplier, 0.10, 1, nameof(DamageMultiplier), role);
        Check(SpreadMultiplier, 1, 3, nameof(SpreadMultiplier), role);
        Check(FirstContactExtraSeconds, 0, 3, nameof(FirstContactExtraSeconds), role);
    }
}
