// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.DependencyInjection.Abstraction;
using Snap.Hutao.Remastered.Core.DependencyInjection.Annotation.HttpClient;
using Snap.Hutao.Remastered.Core.IO.Http;
using Snap.Hutao.Remastered.Model.Entity;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Service.RoleCombat;
using Snap.Hutao.Remastered.Service.User;
using Snap.Hutao.Remastered.ViewModel.User;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.GameRecord;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.GameRecord.RoleCombat;
using Snap.Hutao.Remastered.Web.Hutao.Response;
using Snap.Hutao.Remastered.Web.Hutao.RoleCombat.Post;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;
using Snap.Hutao.Remastered.Web.Request.Builder;
using Snap.Hutao.Remastered.Web.Request.Builder.Abstraction;
using Snap.Hutao.Remastered.Web.Response;
using System.Collections.Frozen;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hutao.RoleCombat;

[HttpClient(HttpClientConfiguration.Default)]
public sealed partial class HutaoRoleCombatClient
{
    private readonly IHttpRequestMessageBuilderFactory httpRequestMessageBuilderFactory;
    private readonly IHutaoEndpointsFactory hutaoEndpointsFactory;
    private readonly IServiceProvider serviceProvider;
    private readonly HttpClient httpClient;

    [GeneratedConstructor]
    public partial HutaoRoleCombatClient(IServiceProvider serviceProvider, HttpClient httpClient);

    public async ValueTask<HutaoResponse<RoleCombatStatisticsItem>> GetStatisticsAsync(bool last = false, CancellationToken token = default)
    {
        // Probe the configured server with a short timeout and no retries.
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
                .SetOptions(RetryHttpHandler.DisableRetry, true)
                .SetRequestUri(hutaoEndpointsFactory.Create().RoleCombatStatistics(last))
                .Get();

            HutaoResponse<RoleCombatStatisticsItem>? resp = await builder
                .SendAsync<HutaoResponse<RoleCombatStatisticsItem>>(httpClient, timeout.Token)
                .ConfigureAwait(false);

            if (resp is { ReturnCode: 0, Data.RecordTotal: > 0 })
            {
                return resp;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
        {
            // No public unauthenticated global Imaginarium Theater statistics API is currently available.
        }

        // Fall back honestly to local saved Role Combat history for the active UID (if any), else empty.
        RoleCombatStatisticsItem localFallback = await TryBuildLocalStatisticsAsync(token).ConfigureAwait(false);
        return new(0, "OK", localFallback, null);
    }

    private async ValueTask<RoleCombatStatisticsItem> TryBuildLocalStatisticsAsync(CancellationToken token)
    {
        try
        {
            IUserService userService = serviceProvider.GetRequiredService<IUserService>();
            if (await userService.GetCurrentUserAndUidAsync().ConfigureAwait(false) is not { } userAndUid)
            {
                return new() { RecordTotal = 0, BackupAvatarRates = [] };
            }

            IRoleCombatRepository repository = serviceProvider.GetRequiredService<IRoleCombatRepository>();
            FrozenDictionary<uint, RoleCombatEntry> entries = repository.GetRoleCombatEntryMapByUid(userAndUid.Uid.Value);
            if (entries.Count == 0)
            {
                return new() { RecordTotal = 0, BackupAvatarRates = [] };
            }

            int validRecords = 0;
            Dictionary<AvatarId, int> counts = [];
            foreach (RoleCombatEntry entry in entries.Values)
            {
                if (entry.RoleCombatData is not { HasData: true, Detail.BackupAvatars: { IsDefaultOrEmpty: false } backups })
                {
                    continue;
                }

                validRecords++;
                HashSet<AvatarId> seen = [];
                foreach (RoleCombatAvatar avatar in backups)
                {
                    if (seen.Add(avatar.AvatarId))
                    {
                        counts[avatar.AvatarId] = counts.GetValueOrDefault(avatar.AvatarId) + 1;
                    }
                }
            }

            if (validRecords == 0)
            {
                return new() { RecordTotal = 0, BackupAvatarRates = [] };
            }

            return new()
            {
                RecordTotal = validRecords,
                BackupAvatarRates = [.. counts.OrderByDescending(static kv => kv.Value).Select(kv => new ItemRate<AvatarId, double>(kv.Key, (double)kv.Value / validRecords))],
            };
        }
        catch
        {
            return new() { RecordTotal = 0, BackupAvatarRates = [] };
        }
    }

    public async ValueTask<SimpleRoleCombatRecord?> GetPlayerRecordAsync(UserAndUid userAndUid, CancellationToken token = default)
    {
        IGameRecordClient gameRecordClient = serviceProvider
            .GetRequiredService<IOverseaSupportFactory<IGameRecordClient>>()
            .Create(userAndUid.IsOversea);

        // Reduce risk verify chance.
        Response<PlayerInfo> playerInfoResponse = await gameRecordClient
            .GetPlayerInfoAsync(userAndUid, token)
            .ConfigureAwait(false);

        if (!ResponseValidator.TryValidate(playerInfoResponse, serviceProvider))
        {
            return default;
        }

        Response<Hoyolab.Takumi.GameRecord.RoleCombat.RoleCombat> roleCombatResponse = await gameRecordClient
            .GetRoleCombatAsync(userAndUid, token)
            .ConfigureAwait(false);

        if (!ResponseValidator.TryValidate(roleCombatResponse, serviceProvider, out Hoyolab.Takumi.GameRecord.RoleCombat.RoleCombat? roleCombat))
        {
            return default;
        }

        if (roleCombat.Data.FirstOrDefault() is { HasData: true } data)
        {
            return new(userAndUid.Uid.Value, data.Detail.BackupAvatars.SelectAsArray(static a => a.AvatarId.Value), data.Schedule.ScheduleId.Value);
        }

        return default;
    }

    public async ValueTask<HutaoResponse> UploadRecordAsync(SimpleRoleCombatRecord record, CancellationToken token = default)
    {
        HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
            .SetRequestUri(hutaoEndpointsFactory.Create().RoleCombatRecordUpload())
            .PostJson(record);

        HutaoResponse? resp = await builder
            .SendAsync<HutaoResponse>(httpClient, token)
            .ConfigureAwait(false);

        return Web.Response.Response.DefaultIfNull(resp);
    }
}