// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Snap.Hutao.Remastered.Service.Announcement;

internal sealed record HomeNotice(string Id, string Type, string Text, string Button, Uri? Link, bool Dismissible);

// Only text and a bounded set of links cross the network boundary. No HTML, XAML or commands.
internal sealed class HomeNoticeFeed
{
    internal const int MaximumBytes = 64 * 1024;
    private const string Repository = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive";
    private readonly List<Item> items = [];

    private HomeNoticeFeed()
    {
    }

    internal static HomeNoticeFeed Parse(ReadOnlyMemory<byte> content)
    {
        if (content.Length is 0 or > MaximumBytes)
        {
            throw new JsonException("Invalid Home notice size");
        }

        using JsonDocument document = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 8, AllowDuplicateProperties = false });
        JsonElement root = document.RootElement;
        HomeNoticeFeed result = new();
        if (!Flag(root, "enabled", true))
        {
            return result;
        }

        if (root.TryGetProperty("announcements", out JsonElement list))
        {
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > 20)
            {
                throw new JsonException("Expected up to 20 notices");
            }

            foreach (JsonElement entry in list.EnumerateArray())
            {
                if (Flag(entry, "enabled", true))
                {
                    result.Add(entry);
                }
            }
        }
        else
        {
            // Also accept a single notice with its fields at the root.
            result.Add(root);
        }

        return result;
    }

    internal HomeNotice? Select(string edition, string language, DateTimeOffset now, string dismissed)
    {
        foreach (Item item in items)
        {
            if ((item.Target != "all" && item.Target != edition) || now < item.Start || now >= item.End)
            {
                continue;
            }

            // Dismissing the selected notice should not immediately reveal another one.
            if (item.Dismissible && dismissed.Split('|').Contains(item.Id, StringComparer.Ordinal))
            {
                return null;
            }

            string title = item.Title.Get(language);
            string message = item.Message.Get(language);
            string text = title.Length == 0 ? message : message.Length == 0 ? title : $"{title}  {message}";
            return new HomeNotice(item.Id, item.Type, text, item.Button.Get(language), item.Link, item.Dismissible);
        }

        return null;
    }

    internal static string Remember(string previous, string id)
    {
        return string.Join("|", previous.Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Where(value => value != id).TakeLast(31).Append(id));
    }

    private static bool Flag(JsonElement entry, string name, bool fallback)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Expected an object");
        }

        return !entry.TryGetProperty(name, out JsonElement value) ? fallback : value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new JsonException(name),
        };
    }

    private static string Field(JsonElement entry, string name, string fallback = "")
    {
        if (!entry.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new JsonException(name);
    }

    private static DateTimeOffset Time(JsonElement entry, string name, DateTimeOffset fallback)
    {
        if (!entry.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        string time = Field(entry, name);
        if (time.Length < 17 || time[10] != 'T' || (time[^1] != 'Z' && time[^6] is not ('+' or '-')) ||
            !value.TryGetDateTimeOffset(out DateTimeOffset result))
        {
            throw new JsonException(name);
        }

        return result;
    }

    private static Uri? ReadLink(string url)
    {
        if (url.Length == 0)
        {
            return null;
        }

        if (url.Length > 512 || !url.StartsWith(Repository, StringComparison.Ordinal) ||
            !Uri.TryCreate(url, UriKind.Absolute, out Uri? link) || link.Query.Length != 0 ||
            url.Contains("..", StringComparison.Ordinal) || url.Any(c => char.IsControl(c) || c is '\\' or '%' or '?'))
        {
            throw new JsonException("Unsafe notice link");
        }

        string path = url[Repository.Length..].Split('#')[0];
        bool allowed = path is "" or "/" or "/releases" or "/releases/latest" or "/issues" or "/discussions" or "/blob/main/README.md" ||
            path.StartsWith("/releases/tag/", StringComparison.Ordinal) ||
            path.StartsWith("/blob/main/docs/", StringComparison.Ordinal) ||
            path.StartsWith("/issues/", StringComparison.Ordinal) ||
            path.StartsWith("/discussions/", StringComparison.Ordinal);
        return allowed && link.Host == "github.com" && link.UserInfo.Length == 0 ? link : throw new JsonException("Unexpected notice destination");
    }

    private void Add(JsonElement entry)
    {
        string id = Field(entry, "id");
        string target = Field(entry, "target", "all");
        string type = Field(entry, "type", "info");
        DateTimeOffset start = Time(entry, "startTime", DateTimeOffset.MinValue);
        DateTimeOffset end = Time(entry, "endTime", DateTimeOffset.MaxValue);
        if (id.Length is 0 or > 64 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') ||
            items.Any(item => item.Id == id) || start >= end || target is not ("all" or "original" or "md3") ||
            type is not ("info" or "warning" or "update" or "celebration"))
        {
            throw new JsonException("Invalid notice metadata");
        }

        Localized title = new(entry, "title", 80);
        Localized message = new(entry, "message", 320);
        Localized button = new(entry, "buttonText", 32);
        Uri? link = ReadLink(Field(entry, "url"));
        if ((title.Count == 0 && message.Count == 0) || (link is null) != (button.Count == 0))
        {
            throw new JsonException("Missing notice text or unpaired link and button");
        }

        items.Add(new Item(id, target, type, start, end, title, message, button, link, Flag(entry, "dismissible", true)));
    }

    private sealed record Item(string Id, string Target, string Type, DateTimeOffset Start, DateTimeOffset End,
        Localized Title, Localized Message, Localized Button, Uri? Link, bool Dismissible);

    private sealed class Localized : Dictionary<string, string>
    {
        public Localized(JsonElement entry, string name, int limit)
            : base(StringComparer.OrdinalIgnoreCase)
        {
            if (!entry.TryGetProperty(name, out JsonElement value))
            {
                return;
            }

            if (value.ValueKind == JsonValueKind.String)
            {
                AddText("en", value);
            }
            else if (value.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty pair in value.EnumerateObject())
                {
                    AddText(pair.Name, pair.Value);
                }
            }

            if (Count is 0 or > 32)
            {
                throw new JsonException(name);
            }

            void AddText(string language, JsonElement element)
            {
                if (language.Length is 0 or > 35 || element.ValueKind != JsonValueKind.String ||
                    element.GetString()?.Trim() is not { Length: > 0 } text || text.Length > limit ||
                    text.Any(c => char.IsControl(c) || c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069') ||
                    !TryAdd(language, text))
                {
                    throw new JsonException(name);
                }
            }
        }

        public string Get(string language)
        {
            string primary = language.Split('-')[0];
            string locale = language.ToLowerInvariant() switch
            {
                "zh-tw" or "zh-hk" or "zh-mo" or "zh-hant" or "zh-hant-tw" or "zh-hant-hk" => "zh-Hant",
                "zh" or "zh-cn" or "zh-sg" or "zh-hans" or "zh-hans-cn" => "zh-CN",
                _ => primary,
            };
            return this.GetValueOrDefault(language) ?? this.GetValueOrDefault(locale) ??
                (locale == "zh-Hant" ? this.GetValueOrDefault("zh-TW") : locale == "zh-CN" ? this.GetValueOrDefault("zh-Hans") : null) ??
                this.GetValueOrDefault(primary) ?? this.GetValueOrDefault("en") ??
                this.GetValueOrDefault("en-US") ?? this.GetValueOrDefault("zh-CN") ?? Values.FirstOrDefault() ?? "";
        }
    }
}
