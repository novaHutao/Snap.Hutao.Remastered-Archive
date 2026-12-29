// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.DependencyInjection.Abstraction;
using Snap.Hutao.Remastered.Core.DependencyInjection.Annotation.HttpClient;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.ViewModel.User;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using Snap.Hutao.Remastered.Web.Hoyolab;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.GameRecord;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.GameRecord.Avatar;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using Snap.Hutao.Remastered.Web.Hutao.Response;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss.Post;
using Snap.Hutao.Remastered.Web.Request.Builder;
using Snap.Hutao.Remastered.Web.Request.Builder.Abstraction;
using Snap.Hutao.Remastered.Web.Response;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;

[HttpClient(HttpClientConfiguration.Default)]
public sealed partial class HutaoSpiralAbyssClient
{
    private readonly IHttpRequestMessageBuilderFactory httpRequestMessageBuilderFactory;
    private readonly IHutaoEndpointsFactory hutaoEndpointsFactory;
    private readonly PublicSpiralAbyssProvider publicSpiralAbyssProvider;
    private readonly IServiceProvider serviceProvider;
    private readonly HttpClient httpClient;

    [GeneratedConstructor]
    public partial HutaoSpiralAbyssClient(IServiceProvider serviceProvider, HttpClient httpClient);

    public async ValueTask<HutaoResponse<bool>> CheckRecordUploadedAsync(PlayerUid uid, CancellationToken token = default)
    {
        HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
            .SetRequestUri(hutaoEndpointsFactory.Create().RecordCheck(uid.Value))
            .Get();

        HutaoResponse<bool>? resp = await builder
            .SendAsync<HutaoResponse<bool>>(httpClient, token)
            .ConfigureAwait(false);

        return Web.Response.Response.DefaultIfNull(resp);
    }

    public async ValueTask<HutaoResponse<RankInfo>> GetRankAsync(PlayerUid uid, CancellationToken token = default)
    {
        HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
            .SetRequestUri(hutaoEndpointsFactory.Create().RecordRank(uid.Value))
            .Get();

        HutaoResponse<RankInfo>? resp = await builder
            .SendAsync<HutaoResponse<RankInfo>>(httpClient, token)
            .ConfigureAwait(false);

        return Web.Response.Response.DefaultIfNull(resp);
    }

    public async ValueTask<HutaoResponse<Overview>> GetOverviewAsync(bool last = false, CancellationToken token = default)
    {
        Overview? data = await publicSpiralAbyssProvider.GetOverviewAsync(last, token).ConfigureAwait(false);
        return data is not null
            ? new(0, "OK", data, null)
            : Web.Response.Response.DefaultIfNull<HutaoResponse<Overview>>(null);
    }

    public async ValueTask<HutaoResponse<List<AvatarAppearanceRank>>> GetAvatarAttendanceRatesAsync(bool last = false, CancellationToken token = default)
    {
        List<AvatarAppearanceRank>? data = await publicSpiralAbyssProvider.GetAvatarAppearanceRanksAsync(last, token).ConfigureAwait(false);
        return data is not null
            ? new(0, "OK", data, null)
            : Web.Response.Response.DefaultIfNull<HutaoResponse<List<AvatarAppearanceRank>>>(null);
    }

    public async ValueTask<HutaoResponse<List<AvatarUsageRank>>> GetAvatarUtilizationRatesAsync(bool last = false, CancellationToken token = default)
    {
        List<AvatarUsageRank>? data = await publicSpiralAbyssProvider.GetAvatarUsageRanksAsync(last, token).ConfigureAwait(false);
        return data is not null
            ? new(0, "OK", data, null)
            : Web.Response.Response.DefaultIfNull<HutaoResponse<List<AvatarUsageRank>>>(null);
    }

    public async ValueTask<HutaoResponse<List<AvatarCollocation>>> GetAvatarCollocationsAsync(bool last = false, CancellationToken token = default)
    {
        List<AvatarCollocation>? data = await publicSpiralAbyssProvider.GetAvatarCollocationsAsync(last, token).ConfigureAwait(false);
        return data is not null
            ? new(0, "OK", data, null)
            : Web.Response.Response.DefaultIfNull<HutaoResponse<List<AvatarCollocation>>>(null);
    }

    public async ValueTask<HutaoResponse<List<WeaponCollocation>>> GetWeaponCollocationsAsync(bool last = false, CancellationToken token = default)
    {
        List<WeaponCollocation>? data = await publicSpiralAbyssProvider.GetWeaponCollocationsAsync(last, token).ConfigureAwait(false);
        return data is not null
            ? new(0, "OK", data, null)
            : Web.Response.Response.DefaultIfNull<HutaoResponse<List<WeaponCollocation>>>(null);
    }

    public async ValueTask<HutaoResponse<List<AvatarConstellationInfo>>> GetAvatarHoldingRatesAsync(bool last = false, CancellationToken token = default)
    {
        List<AvatarConstellationInfo>? data = await publicSpiralAbyssProvider.GetAvatarHoldingRatesAsync(last, token).ConfigureAwait(false);
        return data is not null
            ? new(0, "OK", data, null)
            : Web.Response.Response.DefaultIfNull<HutaoResponse<List<AvatarConstellationInfo>>>(null);
    }

    public async ValueTask<HutaoResponse<List<TeamAppearance>>> GetTeamCombinationsAsync(bool last = false, CancellationToken token = default)
    {
        List<TeamAppearance>? data = await publicSpiralAbyssProvider.GetTeamCombinationsAsync(last, token).ConfigureAwait(false);
        return data is not null
            ? new(0, "OK", data, null)
            : Web.Response.Response.DefaultIfNull<HutaoResponse<List<TeamAppearance>>>(null);
    }

    public async ValueTask<SimpleRecord?> GetPlayerRecordAsync(UserAndUid userAndUid, CancellationToken token = default)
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

        Response<ListWrapper<Character>> listResponse = await gameRecordClient
            .GetCharacterListAsync(userAndUid, token)
            .ConfigureAwait(false);

        if (!ResponseValidator.TryValidate(listResponse, serviceProvider, out ListWrapper<Character>? charactersWrapper))
        {
            return default;
        }

        Response<ListWrapper<DetailedCharacter>> detailResponse = await gameRecordClient
            .GetCharacterDetailAsync(userAndUid, charactersWrapper.List.SelectAsArray(static c => c.Id), token)
            .ConfigureAwait(false);

        if (!ResponseValidator.TryValidate(detailResponse, serviceProvider, out ListWrapper<DetailedCharacter>? detailsWrapper))
        {
            return default;
        }

        Response<Hoyolab.Takumi.GameRecord.SpiralAbyss.SpiralAbyss> spiralAbyssResponse = await gameRecordClient
            .GetSpiralAbyssAsync(userAndUid, ScheduleType.Current, token)
            .ConfigureAwait(false);

        if (ResponseValidator.TryValidate(spiralAbyssResponse, serviceProvider, out Hoyolab.Takumi.GameRecord.SpiralAbyss.SpiralAbyss? spiralAbyss))
        {
            HutaoUserOptions options = serviceProvider.GetRequiredService<HutaoUserOptions>();
            string? userName = await options.GetActualUserNameAsync().ConfigureAwait(false);
            return new(userAndUid.Uid.Value, detailsWrapper.List, spiralAbyss, userName);
        }

        return default;
    }

    public async ValueTask<HutaoResponse> UploadRecordAsync(SimpleRecord playerRecord, CancellationToken token = default)
    {
        HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
            .SetRequestUri(hutaoEndpointsFactory.Create().RecordUpload())
            .PostJson(playerRecord);

        HutaoResponse? resp = await builder
            .SendAsync<HutaoResponse>(httpClient, token)
            .ConfigureAwait(false);

        return Web.Response.Response.DefaultIfNull(resp);
    }
}