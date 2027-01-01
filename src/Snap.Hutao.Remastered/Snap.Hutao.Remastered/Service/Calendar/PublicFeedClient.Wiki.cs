// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal sealed partial class PublicFeedClient
{
    private const string WikiApi = "https://wiki.biligame.com/ys/api.php?";

    public Task<List<WikiName>> GetGuideAsync(bool character, uint id, string name, string cacheRoot, CancellationToken token)
    {
        if (id == 0 || !PublicWikiData.IsName(name))
        {
            return Task.FromResult(new List<WikiName>());
        }

        string title = character ? $"{name}/攻略" : name;
        string category = character ? "avatar" : "weapon";
        string url = WikiApi + "action=query&format=json&prop=revisions&rvprop=content&titles=" + Uri.EscapeDataString(title);
        return ReadAsync(url, Path.Combine(cacheRoot, "Wiki", $"{category}-{id}.json"),
            TimeSpan.FromDays(3), TimeSpan.FromDays(30),
            (root, _) => PublicWikiData.ReadGuide(root, title, character), token);
    }

    public Task<List<WikiTeam>> GetTeamsAsync(string cacheRoot, CancellationToken token)
    {
        // One shared table also covers supports whose teammates are declared in a DPS guide.
        string query = Uri.EscapeDataString("[[主C角色::+]]|?主C角色|?辅助角色|limit=1000");
        return ReadAsync(WikiApi + "action=ask&format=json&query=" + query, Path.Combine(cacheRoot, "Wiki", "teams.json"),
            TimeSpan.FromDays(3), TimeSpan.FromDays(30), PublicWikiData.ReadTeams, token);
    }

    public Task<List<KeyValuePair<uint, string>>> GetWikiNamesAsync(WikiItemKind kind, string cacheRoot, CancellationToken token)
    {
        // Non-Chinese installations resolve page names by game ID, never by a translated substring.
        string resource = kind switch
        {
            WikiItemKind.Character => "avatar",
            WikiItemKind.Weapon => "weapon",
            WikiItemKind.Artifact => "reliquary",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        return ReadAsync($"https://gi.yatta.moe/api/v2/chs/{resource}", Path.Combine(cacheRoot, "Wiki", $"names-{resource}.json"),
            TimeSpan.FromDays(7), TimeSpan.FromDays(60), PublicWikiData.ReadNames, token);
    }
}
