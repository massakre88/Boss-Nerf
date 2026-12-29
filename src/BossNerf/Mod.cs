using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace BossNerf;

[Injectable(TypePriority = OnLoadOrder.PostLoad + 100)]
public sealed class Mod(BotTable bots, ISptLogger<Mod> logger) : IOnLoad
{
    private bool applied;

    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (applied) return;
        try
        {
            var directory = Path.GetDirectoryName(typeof(Mod).Assembly.Location)!;
            var config = Settings.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "config.json"), cancellationToken));
            if (!config.Enabled)
            {
                logger.Info("[Boss Nerf] Disabled in config.json.");
                return;
            }

            if (config.VerboseLogging && config.SchemaVersion == 1)
                logger.Info("[Boss Nerf] Legacy config: missing Season Backport roles use default settings. To customize them, use the new config (schemaVersion 2) or add explicit role entries.");

            // Prepare all changes before committing. Invalid files or unexpected
            // data errors leave the existing database unchanged.
            var pending = new Dictionary<string, SPTarkov.Server.Core.Models.Eft.Common.Tables.BotType>();
            foreach (var (role, settings) in config.Roles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!settings.Enabled) continue;
                if (!bots.Types.TryGetValue(role, out var bot) || bot == null)
                {
                    if (Settings.SeasonBackportRoles.Contains(role))
                    {
                        if (config.VerboseLogging)
                            logger.Debug($"[Boss Nerf] Optional Season Backport role not present: {role} (skipped).");
                    }
                    else
                        logger.Warning($"[Boss Nerf] Unknown/missing bot in this installation: {role} (skipped).");
                    continue;
                }
                pending[role] = Nerf.Apply(bot, settings);
                if (config.VerboseLogging) logger.Info($"[Boss Nerf] Prepared {role}: HP x{settings.HealthMultiplier:0.00}; damage x{settings.DamageMultiplier:0.00}; spread x{settings.SpreadMultiplier:0.00}; first contact +{settings.FirstContactExtraSeconds:0.00}s.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var (role, bot) in pending) bots.Types[role] = bot;
            applied = true;
            logger.Success($"[Boss Nerf] Applied to {pending.Count} boss/guard templates.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.Error("[Boss Nerf] Could not apply settings; check config.json.", ex);
        }
    }
}
