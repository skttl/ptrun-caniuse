using Community.PowerToys.Run.Plugin.CanIUse.Helpers;
using Community.PowerToys.Run.Plugin.CanIUse.Models;
using Microsoft.PowerToys.Settings.UI.Library;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Community.PowerToys.Run.Plugin.CanIUse.Settings;

internal sealed class CanIUseSettings
{
    private readonly bool _initialized;
    private static CanIUseSettings? instance;
    private static Browser[] FallbackDefaultBrowsers = { Browser.chrome, Browser.edge, Browser.firefox, Browser.safari, Browser.ios_saf };
    private static double FallbackDataRefreshInterval = 14;
    private static double FallbackMaxResults = 5;
    private static bool FallbackAllTrackedUsers = true;
    private static double FallbackMinVersionUsage = 0.5;
    internal Browser[] DefaultBrowsers { get; set; } = FallbackDefaultBrowsers;
    internal double DataRefreshInterval { get; set; } = FallbackDataRefreshInterval;
    internal double MaxResults { get; set; } = FallbackMaxResults;
    internal bool AllTrackedUsers { get; set; } = FallbackAllTrackedUsers;
    internal double MinVersionUsage { get; set; } = FallbackMinVersionUsage;

    private CanIUseSettings()
    {
        // Init class properties with default values
        UpdateSettings(null);
        _initialized = true;
    }

    internal static CanIUseSettings Instance
    {
        get
        {
            if (instance == null)
            {
                instance = new CanIUseSettings();
            }

            return instance;
        }
    }
    internal static List<PluginAdditionalOption> GetAdditionalOptions()
    {
        
        var optionList = new List<PluginAdditionalOption>()
        {
            new PluginAdditionalOption()
            {
                Key = nameof(DataRefreshInterval),
                DisplayLabel = "Refresh caniuse.com data if older than",
                DisplayDescription = $"Determine the number of days the cache the data from caniuse.com for.",
                PluginOptionType = PluginAdditionalOption.AdditionalOptionType.Numberbox,
                NumberBoxMin = 0,
                NumberValue = FallbackDataRefreshInterval
            },
            new PluginAdditionalOption()
            {
                Key = nameof(MaxResults),
                DisplayLabel = "Maximum number of results",
                DisplayDescription = $"Determine the maximum number of results to show when searching.",
                PluginOptionType = PluginAdditionalOption.AdditionalOptionType.Numberbox,
                NumberBoxMin = 1,
                NumberValue = FallbackMaxResults
            },
            new PluginAdditionalOption()
            {
                Key = nameof(AllTrackedUsers),
                DisplayLabel = "All tracked users",
                DisplayDescription = "Match caniuse: the percentage excludes browsers caniuse does not track. Off: those users count as unsupported.",
                PluginOptionType = PluginAdditionalOption.AdditionalOptionType.Checkbox,
                Value = FallbackAllTrackedUsers
            },
            new PluginAdditionalOption()
            {
                Key = nameof(MinVersionUsage),
                DisplayLabel = "Only versions above % usage",
                DisplayDescription = "Caniuse default browser set is > 0.5% usage. Versions at or below this share are left out of the percentage. 0 counts every version.",
                PluginOptionType = PluginAdditionalOption.AdditionalOptionType.Numberbox,
                NumberBoxMin = 0,
                NumberBoxMax = 100,
                NumberBoxSmallChange = 0.1,
                NumberValue = FallbackMinVersionUsage
            }
        };

        foreach (var browserValue in Enum.GetValues(typeof(Browser)))
        {
            var browser = (Browser)browserValue;
            optionList.Add(new PluginAdditionalOption()
            {
                Key = $"{nameof(DefaultBrowsers)}_{browser.ToString()}",
                DisplayLabel = $"Show {browser.ToFriendlyName()} support in search results",
                PluginOptionType = PluginAdditionalOption.AdditionalOptionType.Checkbox,
                TextValue = browser.ToString(),
                Value = FallbackDefaultBrowsers.Contains(browser)
            });
        }

        return optionList;
    }
    internal void UpdateSettings(PowerLauncherPluginSettings? settings)
    {
        if ((settings is null || settings.AdditionalOptions is null) & _initialized)
        {
            return;
        }

        DefaultBrowsers = settings?.AdditionalOptions?
            .Where(x => x.Key.StartsWith(nameof(DefaultBrowsers)) && x.Value && Enum.TryParse<Browser>(x.TextValue, out _))
            .Select(x => Enum.Parse<Browser>(x.TextValue))
            .ToArray()
            ?? FallbackDefaultBrowsers;

        DataRefreshInterval = (settings?.AdditionalOptions?.FirstOrDefault(x => x.Key == nameof(DataRefreshInterval))?.NumberValue) ?? FallbackDataRefreshInterval;

        MaxResults = (settings?.AdditionalOptions?.FirstOrDefault(x => x.Key == nameof(MaxResults))?.NumberValue) ?? FallbackMaxResults;

        var allTracked = settings?.AdditionalOptions?.FirstOrDefault(x => x.Key == nameof(AllTrackedUsers));
        AllTrackedUsers = allTracked?.Value ?? FallbackAllTrackedUsers;

        MinVersionUsage = (settings?.AdditionalOptions?.FirstOrDefault(x => x.Key == nameof(MinVersionUsage))?.NumberValue) ?? FallbackMinVersionUsage;
    }
}
