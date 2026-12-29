using Community.PowerToys.Run.Plugin.CanIUse.Helpers;
using Community.PowerToys.Run.Plugin.CanIUse.Models;
using Community.PowerToys.Run.Plugin.CanIUse.Settings;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Community.PowerToys.Run.Plugin.CanIUse.Repositories;

public class DataRepository
{
    private const string BaseDataUrl = "https://raw.githubusercontent.com/Fyrd/caniuse/main/data.json";
    private const string IndexUrl = "https://caniuse.com/js-data/data.js";
    private const string FeatDataUrl = "https://caniuse.com/process/get_feat_data.php";
    private const string IndexMarker = "Caniuse.rawData = ";

    private static readonly Browser[] StatOrder =
    {
        Browser.ie, Browser.edge, Browser.firefox, Browser.chrome, Browser.safari,
        Browser.opera, Browser.ios_saf, Browser.op_mini, Browser.android, Browser.bb,
        Browser.op_mob, Browser.and_chr, Browser.and_ff, Browser.ie_mob, Browser.and_uc,
        Browser.samsung, Browser.and_qq, Browser.baidu, Browser.kaios
    };

    private static string absPath = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? string.Empty;
    private static string dataFn = Path.Combine(absPath, "data.json") ?? string.Empty;

    public static void WriteFile(string filename, string data)
    {
        File.WriteAllText(filename, data);
    }

    public static string ReadFile(string filename)
    {
        return File.ReadAllText(filename);
    }

    public IEnumerable<DataMatch>? GetData(string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        if (!File.Exists(dataFn) || (File.GetLastWriteTime(dataFn).AddDays(CanIUseSettings.Instance.DataRefreshInterval) < DateTime.Now))
        {
            DownloadData().GetAwaiter().GetResult();
        }

        var data = JsonSerializer.Deserialize<CanIUseData>(ReadFile(dataFn));

        if (data?.Data == null) {
            return null;
        }

        UsageCalculator.Apply(data, CanIUseSettings.Instance.AllTrackedUsers, (decimal)CanIUseSettings.Instance.MinVersionUsage);

        var ordered = data.Data
            .Select(x => new DataMatch(x, search))
            .Where(x => x.MatchResult.IsSearchPrecisionScoreMet())
            .OrderByDescending(x => x.MatchResult.RawScore);

        return ordered;
    }

    public async Task DownloadData()
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Community.PowerToys.Run.Plugin.CanIUse");
        client.Timeout = TimeSpan.FromSeconds(90);

        using var response = await client.GetAsync(BaseDataUrl);
        if (!response.IsSuccessStatusCode)
        {
            return;
        }

        var jsonData = await response.Content.ReadAsStringAsync();
        var data = JsonSerializer.Deserialize<CanIUseData>(jsonData);
        if (data?.Data == null)
        {
            return;
        }

        try
        {
            await MergeIndexedFeatures(client, data);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"CanIUse property index merge failed: {ex.Message}");
        }

        WriteFile(dataFn, JsonSerializer.Serialize(data));
    }

    // caniuse.com search includes web-features (CSS properties, HTML, JS APIs) that are not in data.json.
    private static async Task MergeIndexedFeatures(HttpClient client, CanIUseData data)
    {
        var index = await DownloadIndex(client);
        var missing = index.Where(x => !data.Data.ContainsKey(x.Key)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        foreach (var feature in missing)
        {
            data.Data[feature.Key] = new Feature
            {
                Title = feature.Value
            };
        }

        var payload = await FetchFeatData(client, missing.Select(x => x.Key).ToList());
        var meta = payload.MetaData.ToDictionary(x => x.Id, StringComparer.Ordinal);
        foreach (var feat in payload.FullData)
        {
            if (string.IsNullOrWhiteSpace(feat.Id) || string.IsNullOrWhiteSpace(feat.Title))
            {
                continue;
            }

            meta.TryGetValue(feat.Id, out var info);
            var usage = RoundUsage(info?.UsageScore ?? 0);
            var maxUsage = RoundUsage(info?.MaxUsageScore ?? usage);
            data.Data[feat.Id] = new Feature
            {
                Title = feat.Title,
                Description = BuildDescription(feat.Description, info?.Categories),
                Stats = ToStats(feat.Support),
                UsagePercent = usage,
                UsagePercentPartial = maxUsage > usage ? maxUsage - usage : 0
            };
        }
    }

    private static async Task<Dictionary<string, string>> DownloadIndex(HttpClient client)
    {
        return ParseIndex(await client.GetStringAsync(IndexUrl));
    }

    private static Dictionary<string, string> ParseIndex(string js)
    {
        var start = js.IndexOf(IndexMarker, StringComparison.Ordinal);
        if (start < 0)
        {
            return new Dictionary<string, string>();
        }

        var json = js.Substring(start + IndexMarker.Length);
        var bytes = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes);
        using var doc = JsonDocument.ParseValue(ref reader);
        if (!doc.RootElement.TryGetProperty("feats", out var feats))
        {
            return new Dictionary<string, string>();
        }

        var index = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var feat in feats.EnumerateObject())
        {
            var title = feat.Value.TryGetProperty("title", out var titleElement) ? titleElement.GetString() : null;
            if (!string.IsNullOrWhiteSpace(title))
            {
                index[feat.Name] = title;
            }
        }

        return index;
    }

    private static async Task<FeatDataResponse> FetchFeatData(HttpClient client, IReadOnlyList<string> ids)
    {
        try
        {
            return await PostFeatData(client, ids);
        }
        catch (Exception ex) when (ids.Count > 200)
        {
            Debug.WriteLine($"CanIUse bulk property fetch failed, retrying in batches: {ex.Message}");
            var merged = new FeatDataResponse();
            for (var i = 0; i < ids.Count; i += 200)
            {
                var slice = ids.Skip(i).Take(200).ToList();
                var part = await PostFeatData(client, slice);
                merged.FullData.AddRange(part.FullData);
                merged.MetaData.AddRange(part.MetaData);
            }

            return merged;
        }
    }

    private static async Task<FeatDataResponse> PostFeatData(HttpClient client, IReadOnlyList<string> ids)
    {
        using var content = new MultipartFormDataContent();
        content.Add(PlainField("support-data"), "type");
        var joined = string.Join(",", ids);
        content.Add(PlainField(joined), "metaDataFeats");
        content.Add(PlainField(joined), "fullDataFeats");

        using var response = await client.PostAsync(FeatDataUrl, content);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<FeatDataResponse>(json) ?? new FeatDataResponse();
    }

    private static StringContent PlainField(string value)
    {
        var field = new StringContent(value);
        field.Headers.ContentType = null;
        return field;
    }

    private static BrowserStatDictionary ToStats(Dictionary<string, JsonElement>? support)
    {
        var stats = new BrowserStatDictionary();
        if (support == null)
        {
            return stats;
        }

        foreach (var browser in StatOrder)
        {
            if (!support.TryGetValue(browser.ToString(), out var value))
            {
                continue;
            }

            var versions = new BrowserVersionStatDictionary();
            var version = ReadSupportVersion(value);
            if (!string.IsNullOrWhiteSpace(version))
            {
                versions[version] = "y";
            }
            else if (value.ValueKind == JsonValueKind.False)
            {
                versions["0"] = "n";
            }

            if (versions.Count > 0)
            {
                stats[browser] = versions;
            }
        }

        return stats;
    }

    private static string? ReadSupportVersion(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "1",
            _ => null
        };
    }

    private static string? BuildDescription(string? description, string? categories)
    {
        if (string.IsNullOrWhiteSpace(categories))
        {
            return description;
        }

        var label = categories.Replace(",", ", ", StringComparison.Ordinal);
        return string.IsNullOrWhiteSpace(description) ? label : $"{label}. {description}";
    }

    private static decimal RoundUsage(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed class FeatDataResponse
    {
        [JsonPropertyName("fullData")]
        public List<FullFeat> FullData { get; set; } = new();

        [JsonPropertyName("metaData")]
        public List<MetaFeat> MetaData { get; set; } = new();
    }

    private sealed class FullFeat
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("support")]
        public Dictionary<string, JsonElement> Support { get; set; } = new();
    }

    private sealed class MetaFeat
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("usageScore")]
        public decimal UsageScore { get; set; }

        [JsonPropertyName("maxUsageScore")]
        public decimal MaxUsageScore { get; set; }

        [JsonPropertyName("categories")]
        public string? Categories { get; set; }
    }
}
