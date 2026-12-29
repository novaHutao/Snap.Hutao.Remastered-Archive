// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Extensions.Caching.Memory;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;
using System.Collections.Immutable;
using System.Globalization;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hutao.PublicData;

[Service(ServiceLifetime.Singleton)]
public sealed partial class PublicSpiralAbyssProvider
{
    private static readonly string[] AbyssHosts = ["https://api.yshelper.com", "https://api.lelaer.com"];
    private static readonly string[] RoleAvgHosts = ["https://api.lelaer.com", "https://api.yshelper.com"];

    private readonly PublicMetadataIndex metadataIndex;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly IMemoryCache memoryCache;
    private readonly ILogger<PublicSpiralAbyssProvider> logger;
    private readonly SemaphoreSlim abyssGate = new(1, 1);
    private readonly SemaphoreSlim roleAvgGate = new(1, 1);

    [GeneratedConstructor]
    public partial PublicSpiralAbyssProvider(IServiceProvider serviceProvider);

    public async ValueTask<Overview?> GetOverviewAsync(bool last, CancellationToken token = default)
    {
        PublicDataParsers.ParsedYsHelperAbyss? abyss = await GetAbyssDataAsync(last, token).ConfigureAwait(false);
        if (abyss is null || abyss.ValidSamples <= 0)
        {
            return null;
        }

        int total = Math.Max(abyss.TotalSamples, abyss.ValidSamples);
        int valid = abyss.ValidSamples;
        long battles = (long)Math.Round(valid * (12.0 + Math.Max(0, abyss.RestartTimesAvg)));

        return new Overview
        {
            ScheduleId = abyss.ScheduleId,
            RecordTotal = total,
            SpiralAbyssTotal = total,
            SpiralAbyssPassed = total,
            SpiralAbyssStarTotal = valid * 36,
            SpiralAbyssFullStar = valid,
            SpiralAbyssBattleTotal = Math.Max(battles, valid),
            Timestamp = abyss.TimestampMs,
            TimeTotal = 0,
            TimeAverage = 0,
        };
    }

    public async ValueTask<List<AvatarAppearanceRank>?> GetAvatarAppearanceRanksAsync(bool last, CancellationToken token = default)
    {
        PublicDataParsers.ParsedYsHelperAbyss? abyss = await GetAbyssDataAsync(last, token).ConfigureAwait(false);
        PublicMetadataIndex.Snapshot? index = await metadataIndex.GetSnapshotAsync(token).ConfigureAwait(false);
        if (abyss is null || index is null || abyss.ValidSamples <= 0)
        {
            return null;
        }

        Dictionary<AvatarId, double> ranks = [];
        foreach (PublicDataParsers.ParsedYsHelperAvatar avatar in abyss.Avatars)
        {
            if (!index.TryResolveAvatarId(avatar.Name, avatar.EnglishName, avatar.AvatarUrl, out AvatarId id))
            {
                continue;
            }

            double appearance = Math.Clamp((double)avatar.UseCount / abyss.ValidSamples, 0.0, 1.0);
            if (!ranks.TryGetValue(id, out double prev) || appearance > prev)
            {
                ranks[id] = appearance;
            }
        }

        if (ranks.Count == 0)
        {
            return null;
        }

        return
        [
            new AvatarAppearanceRank
            {
                Floor = 12,
                Ranks = [.. ranks.OrderByDescending(static kv => kv.Value).Select(static kv => new ItemRate<AvatarId, double>(kv.Key, kv.Value))],
            },
        ];
    }

    public async ValueTask<List<AvatarUsageRank>?> GetAvatarUsageRanksAsync(bool last, CancellationToken token = default)
    {
        PublicDataParsers.ParsedYsHelperAbyss? abyss = await GetAbyssDataAsync(last, token).ConfigureAwait(false);
        PublicMetadataIndex.Snapshot? index = await metadataIndex.GetSnapshotAsync(token).ConfigureAwait(false);
        if (abyss is null || index is null)
        {
            return null;
        }

        Dictionary<AvatarId, double> ranks = [];
        foreach (PublicDataParsers.ParsedYsHelperAvatar avatar in abyss.Avatars)
        {
            if (!index.TryResolveAvatarId(avatar.Name, avatar.EnglishName, avatar.AvatarUrl, out AvatarId id))
            {
                continue;
            }

            double rate = avatar.UseRate;
            if (!ranks.TryGetValue(id, out double prev) || rate > prev)
            {
                ranks[id] = rate;
            }
        }

        if (ranks.Count == 0)
        {
            return null;
        }

        return
        [
            new AvatarUsageRank
            {
                Floor = 12,
                Ranks = [.. ranks.OrderByDescending(static kv => kv.Value).Select(static kv => new ItemRate<AvatarId, double>(kv.Key, kv.Value))],
            },
        ];
    }

    public async ValueTask<List<AvatarConstellationInfo>?> GetAvatarHoldingRatesAsync(bool last, CancellationToken token = default)
    {
        PublicDataParsers.ParsedYsHelperAbyss? abyss = await GetAbyssDataAsync(last, token).ConfigureAwait(false);
        PublicMetadataIndex.Snapshot? index = await metadataIndex.GetSnapshotAsync(token).ConfigureAwait(false);
        if (abyss is null || index is null)
        {
            return null;
        }

        Dictionary<AvatarId, AvatarConstellationInfo> infos = [];
        foreach (PublicDataParsers.ParsedYsHelperAvatar avatar in abyss.Avatars)
        {
            if (!index.TryResolveAvatarId(avatar.Name, avatar.EnglishName, avatar.AvatarUrl, out AvatarId id))
            {
                continue;
            }

            List<ItemRate<int, double>> constellations = new(7);
            for (int c = 0; c < 7; c++)
            {
                double rate = c < avatar.ConstellationRates.Length ? avatar.ConstellationRates[c] : 0;
                constellations.Add(new(c, rate));
            }

            if (!infos.TryGetValue(id, out AvatarConstellationInfo? existing) || avatar.OwnRate > existing.HoldingRate)
            {
                infos[id] = new AvatarConstellationInfo
                {
                    AvatarId = id,
                    HoldingRate = avatar.OwnRate,
                    Constellations = constellations,
                };
            }
        }

        return infos.Count > 0 ? [.. infos.Values] : null;
    }

    public async ValueTask<List<TeamAppearance>?> GetTeamCombinationsAsync(bool last, CancellationToken token = default)
    {
        PublicDataParsers.ParsedYsHelperAbyss? abyss = await GetAbyssDataAsync(last, token).ConfigureAwait(false);
        PublicMetadataIndex.Snapshot? index = await metadataIndex.GetSnapshotAsync(token).ConfigureAwait(false);
        if (abyss is null || index is null || abyss.Teams.Count == 0)
        {
            return null;
        }

        Dictionary<string, int> upCounts = new(StringComparer.Ordinal);
        Dictionary<string, int> downCounts = new(StringComparer.Ordinal);

        foreach (PublicDataParsers.ParsedYsHelperTeam team in abyss.Teams)
        {
            List<uint> memberIds = new(4);
            foreach (string url in team.AvatarUrls)
            {
                if (TryResolveTeamMember(url, abyss.AvatarByUrl, index, out AvatarId memberId))
                {
                    memberIds.Add(memberId.Value);
                }
            }

            if (memberIds.Count != 4)
            {
                continue;
            }

            string teamKey = string.Join(',', memberIds);
            int up = team.UpUseNum > 0 ? team.UpUseNum : (team.DownUseNum == 0 ? team.UseCount : 0);
            int down = team.DownUseNum;

            if (up > 0)
            {
                upCounts[teamKey] = upCounts.TryGetValue(teamKey, out int existing) ? Math.Max(existing, up) : up;
            }

            if (down > 0)
            {
                downCounts[teamKey] = downCounts.TryGetValue(teamKey, out int existing) ? Math.Max(existing, down) : down;
            }
        }

        if (upCounts.Count == 0 && downCounts.Count == 0)
        {
            return null;
        }

        ImmutableArray<ItemRate<string, int>> upList =
        [
            .. upCounts.OrderByDescending(static kv => kv.Value).Take(50).Select(static kv => new ItemRate<string, int>(kv.Key, kv.Value)),
        ];
        ImmutableArray<ItemRate<string, int>> downList =
        [
            .. downCounts.OrderByDescending(static kv => kv.Value).Take(50).Select(static kv => new ItemRate<string, int>(kv.Key, kv.Value)),
        ];

        return
        [
            new TeamAppearance
            {
                Floor = 12,
                Up = upList,
                Down = downList,
            },
        ];
    }

    public async ValueTask<List<AvatarCollocation>?> GetAvatarCollocationsAsync(bool last, CancellationToken token = default)
    {
        Task<IReadOnlyList<PublicDataParsers.ParsedRoleAvgEntry>> roleAvgTask = GetRoleAvgDataAsync(token).AsTask();
        Task<PublicDataParsers.ParsedYsHelperAbyss?> abyssTask = GetAbyssDataAsync(last, token).AsTask();
        Task<PublicMetadataIndex.Snapshot?> indexTask = metadataIndex.GetSnapshotAsync(token).AsTask();

        await Task.WhenAll(roleAvgTask, abyssTask, indexTask).ConfigureAwait(false);

        IReadOnlyList<PublicDataParsers.ParsedRoleAvgEntry> roleAvgs = roleAvgTask.Result;
        PublicDataParsers.ParsedYsHelperAbyss? abyss = abyssTask.Result;
        PublicMetadataIndex.Snapshot? index = indexTask.Result;

        if (index is null || roleAvgs.Count == 0)
        {
            return null;
        }

        // Build teammate co-occurrence from YSHelper Top-100 teams.
        Dictionary<AvatarId, Dictionary<AvatarId, double>> teammateWeights = [];
        Dictionary<AvatarId, double> avatarTotalTeamWeight = [];
        if (abyss is not null)
        {
            foreach (PublicDataParsers.ParsedYsHelperTeam team in abyss.Teams)
            {
                if (team.UseCount <= 0)
                {
                    continue;
                }

                List<AvatarId> resolved = new(4);
                foreach (string url in team.AvatarUrls)
                {
                    if (TryResolveTeamMember(url, abyss.AvatarByUrl, index, out AvatarId memberId))
                    {
                        resolved.Add(memberId);
                    }
                }

                foreach (AvatarId a in resolved)
                {
                    avatarTotalTeamWeight[a] = avatarTotalTeamWeight.GetValueOrDefault(a) + team.UseCount;
                    if (!teammateWeights.TryGetValue(a, out Dictionary<AvatarId, double>? mates))
                    {
                        mates = [];
                        teammateWeights[a] = mates;
                    }

                    foreach (AvatarId b in resolved)
                    {
                        if (a != b)
                        {
                            mates[b] = mates.GetValueOrDefault(b) + team.UseCount;
                        }
                    }
                }
            }
        }

        Dictionary<AvatarId, AvatarCollocation> results = [];
        foreach (PublicDataParsers.ParsedRoleAvgEntry entry in roleAvgs)
        {
            if (!index.TryResolveAvatarId(entry.Name, entry.EnglishName, null, out AvatarId avatarId))
            {
                continue;
            }

            List<ItemRate<WeaponId, double>> weapons = [];
            HashSet<WeaponId> seenWeapons = [];
            foreach ((string weaponName, double rate) in entry.Weapons)
            {
                if (index.TryResolveWeaponId(weaponName, out WeaponId weaponId) && seenWeapons.Add(weaponId))
                {
                    weapons.Add(new(weaponId, rate));
                }
            }

            List<ItemRate<ReliquarySets, double>> reliquaries = [];
            HashSet<ReliquarySets> seenSets = [];
            foreach ((string expr, double rate) in entry.ArtifactSets)
            {
                IReadOnlyList<PublicDataParsers.ParsedReliquarySetPart> parts = PublicDataParsers.ParseReliquarySetExpression(expr);
                if (parts.Count == 0)
                {
                    continue;
                }

                List<ReliquarySet> resolvedParts = new(parts.Count);
                bool allResolved = true;
                foreach (PublicDataParsers.ParsedReliquarySetPart part in parts)
                {
                    if (!index.TryResolveReliquarySetId(part.SetName, out ExtendedEquipAffixId extId))
                    {
                        allResolved = false;
                        break;
                    }

                    resolvedParts.Add(new ReliquarySet($"{extId.Value}-{part.Count}"));
                }

                if (allResolved && resolvedParts.Count > 0)
                {
                    ReliquarySets setsObj = new(resolvedParts);
                    if (seenSets.Add(setsObj))
                    {
                        reliquaries.Add(new(setsObj, rate));
                    }
                }
            }

            List<ItemRate<AvatarId, double>> teammates = [];
            if (teammateWeights.TryGetValue(avatarId, out Dictionary<AvatarId, double>? mates)
                && avatarTotalTeamWeight.TryGetValue(avatarId, out double totalWeight)
                && totalWeight > 0)
            {
                foreach ((AvatarId mateId, double weight) in mates.OrderByDescending(static kv => kv.Value).Take(8))
                {
                    teammates.Add(new(mateId, Math.Clamp(weight / totalWeight, 0.0, 1.0)));
                }
            }

            if (weapons.Count > 0 || reliquaries.Count > 0 || teammates.Count > 0)
            {
                results[avatarId] = new AvatarCollocation
                {
                    AvatarId = avatarId,
                    Avatars = teammates,
                    Weapons = weapons,
                    Reliquaries = reliquaries,
                };
            }
        }

        return results.Count > 0 ? [.. results.Values] : null;
    }

    public async ValueTask<List<WeaponCollocation>?> GetWeaponCollocationsAsync(bool last, CancellationToken token = default)
    {
        IReadOnlyList<PublicDataParsers.ParsedRoleAvgEntry> roleAvgs = await GetRoleAvgDataAsync(token).ConfigureAwait(false);
        PublicMetadataIndex.Snapshot? index = await metadataIndex.GetSnapshotAsync(token).ConfigureAwait(false);
        if (index is null || roleAvgs.Count == 0)
        {
            return null;
        }

        Dictionary<WeaponId, Dictionary<AvatarId, double>> weaponToAvatars = [];
        foreach (PublicDataParsers.ParsedRoleAvgEntry entry in roleAvgs)
        {
            if (!index.TryResolveAvatarId(entry.Name, entry.EnglishName, null, out AvatarId avatarId))
            {
                continue;
            }

            double sampleWeight = Math.Max(entry.RoleSum, 1);
            foreach ((string weaponName, double rate) in entry.Weapons)
            {
                if (!index.TryResolveWeaponId(weaponName, out WeaponId weaponId) || rate <= 0)
                {
                    continue;
                }

                if (!weaponToAvatars.TryGetValue(weaponId, out Dictionary<AvatarId, double>? avatarMap))
                {
                    avatarMap = [];
                    weaponToAvatars[weaponId] = avatarMap;
                }

                avatarMap[avatarId] = avatarMap.GetValueOrDefault(avatarId) + (sampleWeight * rate);
            }
        }

        List<WeaponCollocation> results = new(weaponToAvatars.Count);
        foreach ((WeaponId weaponId, Dictionary<AvatarId, double> avatarWeights) in weaponToAvatars)
        {
            double total = avatarWeights.Values.Sum();
            if (total <= 0)
            {
                continue;
            }

            List<ItemRate<AvatarId, double>> topAvatars =
            [
                .. avatarWeights
                    .OrderByDescending(static kv => kv.Value)
                    .Take(8)
                    .Select(kv => new ItemRate<AvatarId, double>(kv.Key, Math.Clamp(kv.Value / total, 0.0, 1.0))),
            ];

            results.Add(new WeaponCollocation
            {
                WeaponId = weaponId,
                Avatars = topAvatars,
            });
        }

        return results.Count > 0 ? results : null;
    }

    private async ValueTask<PublicDataParsers.ParsedYsHelperAbyss?> GetAbyssDataAsync(bool last, CancellationToken token)
    {
        string cacheKey = $"PublicSpiralAbyssProvider.Abyss.{(last ? "Last" : "Current")}";
        if (memoryCache.TryGetValue(cacheKey, out PublicDataParsers.ParsedYsHelperAbyss? cached) && cached is not null)
        {
            return cached;
        }

        if (last)
        {
            PublicDataParsers.ParsedYsHelperAbyss? current = await GetAbyssDataAsync(false, token).ConfigureAwait(false);
            if (current?.PreviousScheduleId is not { } prevVersion)
            {
                return null;
            }

            await abyssGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
                {
                    return cached;
                }

                string path = string.Format(CultureInfo.InvariantCulture, "/ys/getAbyssRank.php?star=all&role=all&lang=zh-Hans&version={0}", prevVersion);
                PublicDataParsers.ParsedYsHelperAbyss? parsed = await FetchAbyssFromMirrorsAsync(path, token).ConfigureAwait(false);
                if (parsed is not null)
                {
                    memoryCache.Set(cacheKey, parsed, TimeSpan.FromMinutes(20));
                }

                return parsed;
            }
            finally
            {
                abyssGate.Release();
            }
        }

        await abyssGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            PublicDataParsers.ParsedYsHelperAbyss? parsed = await FetchAbyssFromMirrorsAsync("/ys/getAbyssRank.php?star=all&role=all&lang=zh-Hans", token).ConfigureAwait(false);
            if (parsed is not null)
            {
                memoryCache.Set(cacheKey, parsed, TimeSpan.FromMinutes(20));
            }

            return parsed;
        }
        finally
        {
            abyssGate.Release();
        }
    }

    private async ValueTask<IReadOnlyList<PublicDataParsers.ParsedRoleAvgEntry>> GetRoleAvgDataAsync(CancellationToken token)
    {
        const string cacheKey = "PublicSpiralAbyssProvider.RoleAvg.v1";
        if (memoryCache.TryGetValue(cacheKey, out IReadOnlyList<PublicDataParsers.ParsedRoleAvgEntry>? cached) && cached is not null)
        {
            return cached;
        }

        await roleAvgGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            foreach (string host in RoleAvgHosts)
            {
                string url = $"{host}/ys/getRoleAvg.php?star=all&lang=zh-Hans";
                string? json = await TryGetStringAsync(url, token).ConfigureAwait(false);
                if (json is not null && PublicDataParsers.TryParseLelaerRoleAvg(json, out IReadOnlyList<PublicDataParsers.ParsedRoleAvgEntry> parsed) && parsed.Count > 0)
                {
                    memoryCache.Set(cacheKey, parsed, TimeSpan.FromMinutes(30));
                    return parsed;
                }
            }

            return [];
        }
        finally
        {
            roleAvgGate.Release();
        }
    }

    private async ValueTask<PublicDataParsers.ParsedYsHelperAbyss?> FetchAbyssFromMirrorsAsync(string relativePath, CancellationToken token)
    {
        foreach (string host in AbyssHosts)
        {
            string url = $"{host}{relativePath}";
            string? json = await TryGetStringAsync(url, token).ConfigureAwait(false);
            if (json is not null && PublicDataParsers.TryParseYsHelperAbyss(json, out PublicDataParsers.ParsedYsHelperAbyss? parsed) && parsed is not null)
            {
                return parsed;
            }
        }

        return null;
    }

    private async ValueTask<string?> TryGetStringAsync(string url, CancellationToken token)
    {
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            using HttpClient client = httpClientFactory.CreateClient();
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("Snap.Hutao.Remastered-Archive/0.1.2");
            using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Public Spiral Abyss request failed for {Url}", url);
            return null;
        }
    }

    private static bool TryResolveTeamMember(
        string avatarUrl,
        IReadOnlyDictionary<string, PublicDataParsers.ParsedYsHelperAvatar> avatarByUrl,
        PublicMetadataIndex.Snapshot index,
        out AvatarId id)
    {
        if (avatarByUrl.TryGetValue(avatarUrl, out PublicDataParsers.ParsedYsHelperAvatar? info)
            && index.TryResolveAvatarId(info.Name, info.EnglishName, info.AvatarUrl, out id))
        {
            return true;
        }

        return index.TryResolveAvatarId(null, null, avatarUrl, out id);
    }
}
