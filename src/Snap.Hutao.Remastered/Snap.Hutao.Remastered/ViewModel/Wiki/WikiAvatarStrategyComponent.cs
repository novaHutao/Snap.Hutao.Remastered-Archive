// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.Logging;
using Snap.Hutao.Remastered.Model.Entity;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.Hutao;
using Windows.System;

namespace Snap.Hutao.Remastered.ViewModel.Wiki;

[Service(ServiceLifetime.Scoped)]
public sealed partial class WikiAvatarStrategyComponent
{
    private readonly IAvatarStrategyService strategies;
    private readonly CultureOptions cultureOptions;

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

        AvatarStrategy? strategy = await strategies.GetStrategyByAvatarId(avatar.Id);
        Uri targetUri = strategy is { ChineseStrategyId: > 0 }
            ? strategy.ChineseStrategyUrl
            : new Uri($"https://www.miyoushe.com/ys/search?keyword={Uri.EscapeDataString(avatar.Name)}");
        await Launcher.LaunchUriAsync(targetUri);
    }

    [Command("OverseaStrategyCommand")]
    private async Task OpenOverseaStrategyWebsiteAsync(Avatar? avatar)
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory2.CreateUI("Open strategy website", "WikiAvatarStrategyComponent.Command", [("target", "hoyolab")]));

        if (avatar is null)
        {
            return;
        }

        AvatarStrategy? strategy = await strategies.GetStrategyByAvatarId(avatar.Id);
        Uri targetUri = strategy is { OverseaStrategyId: > 0 }
            ? strategy.OverseaStrategyUrl
            : new Uri($"https://www.hoyolab.com/search?keyword={Uri.EscapeDataString(avatar.Name)}");
        await Launcher.LaunchUriAsync(targetUri);
    }
}