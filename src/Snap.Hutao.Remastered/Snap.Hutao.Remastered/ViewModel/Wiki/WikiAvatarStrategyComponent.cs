// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.Logging;
using Snap.Hutao.Remastered.Model.Entity;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Service.Notification;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using System.Net.Http;
using Windows.System;

namespace Snap.Hutao.Remastered.ViewModel.Wiki;

[Service(ServiceLifetime.Scoped)]
public sealed partial class WikiAvatarStrategyComponent
{
    private const string ObcCharacterListUrl = "https://api-static.mihoyo.com/common/blackboard/ys_obc/v1/home/content/list?app_sn=ys_obc&channel_id=25";
    private static readonly Lock ObcCacheLock = new();
    private static string? cachedObcJson;
    private static DateTimeOffset cachedObcExpireAt;

    private readonly IAvatarStrategyService avatarStrategyService;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly CultureOptions cultureOptions;
    private readonly IMessenger messenger;

    [GeneratedConstructor]
    public partial WikiAvatarStrategyComponent(IServiceProvider serviceProvider);

    public bool IsBilibiliAvailable { get => cultureOptions.LocaleName is LocaleNames.CHS; }

    [Command("BilibiliStrategyCommand")]
    private static async Task OpenBilibiliStrategyWebsiteAsync(Avatar? avatar)
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory2.CreateUI("Open strategy website", "WikiAvatarStrategyComponent.Command", [("target", "bilibili")]));

        if (avatar is null)
        {
            return;
        }

        Uri targetUri = $"https://wiki.biligame.com/ys/{Uri.EscapeDataString(avatar.Name)}/攻略".ToUri();
        await Launcher.LaunchUriAsync(targetUri);
    }

    [Command("ChineseStrategyCommand")]
    private async Task OpenChineseStrategyWebsiteAsync(Avatar? avatar)
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory2.CreateUI("Open strategy website", "WikiAvatarStrategyComponent.Command", [("target", "miyoushe")]));

        if (avatar is null)
        {
            return;
        }

        AvatarStrategy? strategy = await avatarStrategyService.GetStrategyByAvatarId(avatar.Id).ConfigureAwait(false);
        if (strategy?.ChineseStrategyUrl is { OriginalString.Length: > 0 } existingUri)
        {
            await Launcher.LaunchUriAsync(existingUri);
            return;
        }

        string? obcJson = await TryGetObcCharacterListJsonAsync().ConfigureAwait(false);
        if (obcJson is not null && PublicDataParsers.TryFindObcContentId(obcJson, avatar.Name, out string? contentId) && !string.IsNullOrEmpty(contentId))
        {
            await Launcher.LaunchUriAsync($"https://bbs.mihoyo.com/ys/obc/content/{contentId}/detail?bbs_presentation_style=no_header".ToUri());
            return;
        }

        await Launcher.LaunchUriAsync($"https://wiki.biligame.com/ys/{Uri.EscapeDataString(avatar.Name)}/攻略".ToUri());
    }

    [Command("OverseaStrategyCommand")]
    private async Task OpenOverseaStrategyWebsiteAsync(Avatar? avatar)
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory2.CreateUI("Open strategy website", "WikiAvatarStrategyComponent.Command", [("target", "hoyolab")]));

        if (avatar is null)
        {
            return;
        }

        AvatarStrategy? strategy = await avatarStrategyService.GetStrategyByAvatarId(avatar.Id).ConfigureAwait(false);
        if (strategy?.OverseaStrategyUrl is { OriginalString.Length: > 0 } existingUri)
        {
            await Launcher.LaunchUriAsync(existingUri);
            return;
        }

        await Launcher.LaunchUriAsync($"https://gi.yatta.moe/en/archive/avatar/{avatar.Id.Value}".ToUri());
    }

    private async ValueTask<string?> TryGetObcCharacterListJsonAsync()
    {
        lock (ObcCacheLock)
        {
            if (cachedObcJson is not null && DateTimeOffset.UtcNow < cachedObcExpireAt)
            {
                return cachedObcJson;
            }
        }

        try
        {
            using HttpClient client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(8);
            string json = await client.GetStringAsync(ObcCharacterListUrl).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(json))
            {
                lock (ObcCacheLock)
                {
                    cachedObcJson = json;
                    cachedObcExpireAt = DateTimeOffset.UtcNow.AddHours(6);
                }

                return json;
            }
        }
        catch
        {
            // Fall back to BWIKI below.
        }

        return null;
    }
}