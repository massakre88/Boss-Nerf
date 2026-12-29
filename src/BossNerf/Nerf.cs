using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace BossNerf;

public static class Nerf
{
    // Copy only the affected records, so a shared original template or
    // difficulty instance cannot accidentally change an unrelated role.
    public static BotType Apply(BotType bot, RoleSettings settings)
    {
        var result = bot with { };
        if (settings.HealthMultiplier != 1 && bot.BotHealth?.BodyParts != null)
        {
            result.BotHealth = bot.BotHealth with
            {
                BodyParts = bot.BotHealth.BodyParts.Select(p => ScaleBody(p, settings.HealthMultiplier)).ToList()
            };
        }

        if (bot.BotDifficulty != null &&
            (settings.DamageMultiplier != 1 || settings.SpreadMultiplier != 1 || settings.FirstContactExtraSeconds != 0))
        {
            result.BotDifficulty = new Dictionary<string, DifficultyCategories>(bot.BotDifficulty.Comparer);
            foreach (var (name, source) in bot.BotDifficulty)
            {
                if (source == null) { result.BotDifficulty[name] = source!; continue; }
                var difficulty = source with { };
                if (source.Core != null)
                {
                    difficulty.Core = source.Core with
                    {
                        DamageCoeff = Scale(source.Core.DamageCoeff, settings.DamageMultiplier),
                        ScatteringPerMeter = Scale(source.Core.ScatteringPerMeter, settings.SpreadMultiplier),
                        ScatteringClosePerMeter = Scale(source.Core.ScatteringClosePerMeter, settings.SpreadMultiplier)
                    };
                }
                if (source.Scattering != null)
                {
                    difficulty.Scattering = source.Scattering with
                    {
                        MinScatter = Scale(source.Scattering.MinScatter, settings.SpreadMultiplier),
                        WorkingScatter = Scale(source.Scattering.WorkingScatter, settings.SpreadMultiplier),
                        MaxScatter = Scale(source.Scattering.MaxScatter, settings.SpreadMultiplier)
                    };
                }
                if (source.Aiming != null && settings.FirstContactExtraSeconds > 0 &&
                    source.Aiming.FirstContactAddSec is >= 0)
                {
                    difficulty.Aiming = source.Aiming with
                    {
                        FirstContactAddSec = source.Aiming.FirstContactAddSec + (float)settings.FirstContactExtraSeconds,
                        FirstContactAddChance100 = 100
                    };
                }
                result.BotDifficulty[name] = difficulty;
            }
        }
        return result;
    }

    private static float? Scale(float? value, double multiplier) =>
        value is >= 0 && multiplier != 1 ? (float)(value.Value * multiplier) : value;

    private static MinMax<double> ScaleHp(MinMax<double> hp, double multiplier)
    {
        // Preserve zero (if present) and guarantee at least 1 HP for positive ranges.
        static double Adjust(double v, double m) => v > 0 ? Math.Max(1, Math.Round(v * m, MidpointRounding.AwayFromZero)) : v;
        if (hp == null) return hp!;
        return hp with { Min = Adjust(hp.Min, multiplier), Max = Adjust(hp.Max, multiplier) };
    }

    private static BodyPart ScaleBody(BodyPart body, double multiplier) => body with
    {
        Head = ScaleHp(body.Head, multiplier),
        Chest = ScaleHp(body.Chest, multiplier),
        Stomach = ScaleHp(body.Stomach, multiplier),
        LeftArm = ScaleHp(body.LeftArm, multiplier),
        RightArm = ScaleHp(body.RightArm, multiplier),
        LeftLeg = ScaleHp(body.LeftLeg, multiplier),
        RightLeg = ScaleHp(body.RightLeg, multiplier)
    };
}
