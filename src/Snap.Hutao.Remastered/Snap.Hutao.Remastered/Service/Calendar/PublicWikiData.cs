// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Snap.Hutao.Remastered.Service.Calendar.PublicCalendarData;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal enum WikiItemKind
{
    Character,
    Weapon,
    Artifact,
}

internal sealed record WikiName(WikiItemKind Kind, string Name);

internal sealed record WikiTeam(string Lead, string Support);

// Read only named build fields and the semantic team relation. Text, images, code
// and URLs supplied by a wiki page are never rendered. Every item must resolve to
// the game's own metadata before it reaches a card.
internal static partial class PublicWikiData
{
    public static List<WikiName> ReadGuide(JsonElement root, string title, bool character)
    {
        JsonElement pages = Property(Property(root, "query"), "pages");
        if (pages.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        foreach (JsonProperty page in pages.EnumerateObject().Take(2))
        {
            if (Number(page.Value, "ns") != 0 || Text(page.Value, "title") != title)
            {
                continue;
            }

            JsonElement revision = PublicCalendarData.Array(page.Value, "revisions").FirstOrDefault();
            JsonElement main = Property(Property(revision, "slots"), "main");
            JsonElement text = Property(main.ValueKind == JsonValueKind.Object ? main : revision, "*");
            if (text.ValueKind != JsonValueKind.String || text.GetString() is not { Length: > 0 and <= 196608 } source)
            {
                return [];
            }

            HashSet<WikiName> seen = [];
            List<WikiName> result = [];
            foreach (string line in StripComments(source).Split('\n'))
            {
                if (result.Count >= 48)
                {
                    break;
                }

                string field = line.Trim();
                if (character)
                {
                    Match match = BuildField.Match(field);
                    if (match.Success)
                    {
                        WikiItemKind kind = match.Groups[1].Value == "武器" ? WikiItemKind.Weapon : WikiItemKind.Artifact;
                        Add(kind, match.Groups[2].Value);
                    }
                    else if (field.StartsWith("|辅助角色=", StringComparison.Ordinal))
                    {
                        foreach (string support in field[6..].Split('、', '，', ','))
                        {
                            Add(WikiItemKind.Character, support);
                        }
                    }
                }
                else
                {
                    // One recommendation can include several characters. Ignore incidental
                    // names mentioned later in its free-form explanation.
                    Match recommendation = RecommendedCharacters.Match(field);
                    if (recommendation.Success)
                    {
                        foreach (Match icon in CharacterIcon.Matches(recommendation.Groups[1].Value))
                        {
                            Add(WikiItemKind.Character, icon.Groups[1].Value);
                        }
                    }
                }
            }

            return result;

            void Add(WikiItemKind kind, string value)
            {
                WikiName item = new(kind, value.Trim());
                if (result.Count < 48 && IsName(item.Name) && seen.Add(item))
                {
                    result.Add(item);
                }
            }
        }

        return [];
    }

    public static List<WikiTeam> ReadTeams(JsonElement root, long now)
    {
        JsonElement rows = Property(Property(root, "query"), "results");
        if (rows.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        HashSet<WikiTeam> pairs = [];
        foreach (JsonProperty row in rows.EnumerateObject().Take(1000))
        {
            JsonElement fields = Property(row.Value, "printouts");
            string title = Text(row.Value, "fulltext", 128);
            string lead = Names(fields, "主C角色").FirstOrDefault() ?? string.Empty;
            if (lead.Length == 0 || !title.StartsWith($"{lead}/攻略#", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (string support in Names(fields, "辅助角色"))
            {
                if (lead != support)
                {
                    pairs.Add(new(lead, support));
                }
            }
        }

        return [.. pairs];

        static IEnumerable<string> Names(JsonElement fields, string key)
        {
            return PublicCalendarData.Array(fields, key).Take(32).Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!.Trim()).Where(IsName);
        }
    }

    public static IEnumerable<string> Teammates(IEnumerable<WikiTeam> teams, string current)
    {
        return teams.Where(pair => pair.Support == current || pair.Lead == current)
            .Select(pair => pair.Lead == current ? pair.Support : pair.Lead).Distinct(StringComparer.Ordinal);
    }

    public static List<KeyValuePair<uint, string>> ReadNames(JsonElement root, long now)
    {
        JsonElement items = Property(Property(root, "data"), "items");
        if (items.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        List<KeyValuePair<uint, string>> names = [];
        foreach (JsonProperty row in items.EnumerateObject().Take(1024))
        {
            long id = Number(row.Value, "id");
            string name = Text(row.Value, "name");
            if (id is > 0 and <= uint.MaxValue && IsName(name) && row.Name == id.ToString(System.Globalization.CultureInfo.InvariantCulture))
            {
                names.Add(new((uint)id, name));
            }
        }

        return names;
    }

    public static bool IsName(string value) => value.Length is > 0 and <= 48 &&
        !value.Any(c => char.IsControl(c) || c is '#' or '/' or '\\' or ':' or '?' or '&' or '|' or '<' or '>' or '{' or '}' or '[' or ']');

    private static string StripComments(string text)
    {
        System.Text.StringBuilder result = new(text.Length);
        int position = 0;
        int start;
        while ((start = text.IndexOf("<!--", position, StringComparison.Ordinal)) >= 0)
        {
            result.Append(text, position, start - position);
            int end = text.IndexOf("-->", start + 4, StringComparison.Ordinal);
            if (end < 0)
            {
                return result.ToString();
            }

            position = end + 3;
        }

        return result.Append(text, position, text.Length - position).ToString();
    }

    [GeneratedRegex(@"^\|\s*(?:毕业武器|可选武器|圣遗物)\d?\s*=\s*\{\{图标(?:/小)?\s*\|\s*(武器|圣遗物)\s*\|\s*([^|{}\r\n]{1,48})[|}]")]
    private static partial Regex BuildField { get; }

    [GeneratedRegex(@"^(?:\|角色推荐\s*=\s*)?\{\{角色推荐\s*\|\s*((?:\{\{图标/角色\|[^{}]{1,80}\}\}\s*){1,12})")]
    private static partial Regex RecommendedCharacters { get; }

    [GeneratedRegex(@"\{\{图标/角色\|([^|{}]{1,48})[|}]")]
    private static partial Regex CharacterIcon { get; }
}
