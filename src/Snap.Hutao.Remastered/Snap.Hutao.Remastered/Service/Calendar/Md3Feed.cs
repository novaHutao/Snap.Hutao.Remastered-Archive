// Licensed under the MIT license.
using System;
using System.Text.Json;

namespace Snap.Hutao.Remastered.Service.Calendar;

// Shared by the bootstrapping executable and Settings. Follows only 2.x.x MD3 releases.
internal static class Md3Feed
{
    internal const string Url = "https://api.github.com/repositories/1512115161/releases?per_page=50";
    private const string Page = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/";

    internal static Version? Newest(JsonElement releases)
    {
        Version? best = null;
        if (releases.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement release in releases.EnumerateArray())
            {
                if (Read(release) is Version candidate && (best is null || candidate > best))
                {
                    best = candidate;
                }
            }
        }
        return best;
    }

    internal static Version? Read(JsonElement item)
    {
        if (Field(item, "draft").ValueKind != JsonValueKind.False ||
            Field(item, "prerelease").ValueKind != JsonValueKind.False ||
            Text(item, "tag_name") is not string tag ||
            !Version.TryParse(tag, out Version? version) ||
            version.Major != 2 || version.Revision != -1 || tag != version.ToString() ||
            Text(item, "html_url") != Page + tag ||
            Field(item, "assets") is not { ValueKind: JsonValueKind.Array } assets)
        {
            return null;
        }

        string name = $"Snap.Hutao.Remastered-Archive-{version}-Portable-Full-win-x64.zip";
        bool full = false;
        bool sums = false;
        foreach (JsonElement asset in assets.EnumerateArray())
        {
            if (Text(asset, "state") == "uploaded" && Field(asset, "size") is { ValueKind: JsonValueKind.Number } size &&
                size.TryGetInt64(out long bytes) && bytes > 0)
            {
                full |= Text(asset, "name") == name;
                sums |= Text(asset, "name") == "SHA256SUMS.txt";
            }
        }
        return full && sums ? version : null;
    }

    private static JsonElement Field(JsonElement obj, string key)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out JsonElement value) ? value : default;

    private static string? Text(JsonElement obj, string key)
        => Field(obj, key) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
}