// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Model.Entity;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Service.Calendar;

namespace Snap.Hutao.Remastered.Service.Hutao;

[Service(ServiceLifetime.Singleton, typeof(IAvatarStrategyService))]
public sealed partial class AvatarStrategyService : IAvatarStrategyService
{
    private readonly IAvatarStrategyRepository repository;

    [GeneratedConstructor]
    public partial AvatarStrategyService(IServiceProvider serviceProvider);

    public async ValueTask<AvatarStrategy?> GetStrategyByAvatarId(AvatarId avatarId)
    {
        AvatarStrategy? local = repository.GetStrategyByAvatarId(avatarId);
        if (local is { ChineseStrategyId: > 0, OverseaStrategyId: > 0 })
        {
            return local;
        }

        // Keep any IDs already saved by the user. The public index only supplies
        // numeric IDs. The destination origins are still miHoYo and HoYoLAB.
        GuideIndex? guide = await PublicFeedClient.Shared.GuideForAsync(avatarId, HutaoRuntime.LocalCacheDirectory, XamlApplicationLifetime.ShutdownToken).ConfigureAwait(false);
        return guide is null ? local : new()
        {
            AvatarId = avatarId,
            ChineseStrategyId = local is { ChineseStrategyId: > 0 } ? local.ChineseStrategyId : guide.Chinese,
            OverseaStrategyId = local is { OverseaStrategyId: > 0 } ? local.OverseaStrategyId : guide.International,
        };
    }
}
