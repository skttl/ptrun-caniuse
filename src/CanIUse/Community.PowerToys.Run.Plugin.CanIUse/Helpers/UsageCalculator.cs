using Community.PowerToys.Run.Plugin.CanIUse.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Community.PowerToys.Run.Plugin.CanIUse.Helpers;

public static class UsageCalculator
{
    public static void Apply(CanIUseData data, bool allTrackedUsers, decimal minVersionUsage)
    {
        if (data.Agents == null || data.Agents.Count == 0)
        {
            return;
        }

        var denominator = allTrackedUsers ? TrackedTotal(data.Agents, minVersionUsage) : 100m;
        if (denominator <= 0)
        {
            return;
        }

        foreach (var item in data.Data)
        {
            var (supported, partial) = Compute(item.Key, item.Value, data.Agents, denominator, minVersionUsage);
            item.Value.UsagePercent = supported;
            item.Value.UsagePercentPartial = partial;
        }
    }

    private static decimal TrackedTotal(Dictionary<string, AgentUsage> agents, decimal minVersionUsage)
    {
        decimal total = 0;
        foreach (var agent in agents.Values)
        {
            foreach (var usage in agent.UsageGlobal.Values)
            {
                if (Counts(usage, minVersionUsage))
                {
                    total += usage;
                }
            }
        }

        return total;
    }

    private static (decimal Supported, decimal Partial) Compute(string id, Feature feature, Dictionary<string, AgentUsage> agents, decimal denominator, decimal minVersionUsage)
    {
        decimal supported = 0;
        decimal partial = 0;
        var sinceMode = id.StartsWith("wf-", StringComparison.Ordinal);

        foreach (var stat in feature.Stats)
        {
            if (!agents.TryGetValue(stat.Key.ToString(), out var agent))
            {
                continue;
            }

            if (sinceMode)
            {
                var since = stat.Value.FirstOrDefault(x => SupportLetter(x.Value) == "y").Key;
                if (string.IsNullOrEmpty(since))
                {
                    continue;
                }

                supported += Share(UsageSince(agent, since, minVersionUsage), denominator);
                continue;
            }

            foreach (var version in stat.Value)
            {
                var letter = SupportLetter(version.Value);
                if (letter != "y" && letter != "a")
                {
                    continue;
                }

                if (!agent.UsageGlobal.TryGetValue(version.Key, out var usage) || !Counts(usage, minVersionUsage))
                {
                    continue;
                }

                var share = Share(usage, denominator);
                if (letter == "y")
                {
                    supported += share;
                }
                else
                {
                    partial += share;
                }
            }
        }

        return (Round(supported), Round(partial));
    }

    private static decimal UsageSince(AgentUsage agent, string since, decimal minVersionUsage)
    {
        var versions = agent.Versions.Where(x => !string.IsNullOrEmpty(x)).Select(x => x!).ToList();
        var start = versions.IndexOf(since);
        IEnumerable<string> counted = start >= 0
            ? versions.Skip(start)
            : versions.Where(x => IsAtLeast(x, since));

        decimal total = 0;
        foreach (var version in counted)
        {
            if (agent.UsageGlobal.TryGetValue(version, out var usage) && Counts(usage, minVersionUsage))
            {
                total += usage;
            }
        }

        return total;
    }

    private static bool IsAtLeast(string version, string since)
    {
        return TryParseVersion(version, out var current)
            && TryParseVersion(since, out var minimum)
            && current >= minimum;
    }

    private static bool TryParseVersion(string value, out decimal version)
    {
        var token = value.Split('-')[0];
        return decimal.TryParse(token, NumberStyles.Number, CultureInfo.InvariantCulture, out version);
    }

    private static decimal Share(decimal usage, decimal denominator) => usage / denominator * 100m;

    private static bool Counts(decimal usage, decimal minVersionUsage) => minVersionUsage <= 0 || usage > minVersionUsage;

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    // caniuse treats a leading p as n, then reads y/a/n/u from the tokens.
    private static string? SupportLetter(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        foreach (var token in value.Replace("p", "n", StringComparison.Ordinal).Split(' '))
        {
            if (token is "y" or "a" or "n" or "u")
            {
                return token;
            }
        }

        return null;
    }
}
