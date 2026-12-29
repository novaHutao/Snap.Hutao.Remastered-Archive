// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.ExceptionService;
using Snap.Hutao.Remastered.Model.Intrinsic;
using Snap.Hutao.Remastered.Model.Metadata;
using Snap.Hutao.Remastered.Model.Metadata.Abstraction;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using Snap.Hutao.Remastered.ViewModel.GachaLog;
using Snap.Hutao.Remastered.Web.Hoyolab.Hk4e.Event.GachaInfo;
using Snap.Hutao.Remastered.Web.Hutao.GachaLog;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.Service.GachaLog.Factory;

public sealed class HutaoStatisticsFactory
{
    private readonly HutaoStatisticsFactoryMetadataContext context;
    private readonly GachaEvent avatarEvent;
    private readonly GachaEvent avatarEvent2;
    private readonly GachaEvent weaponEvent;
    private readonly GachaEvent? chronicledEvent;

    public HutaoStatisticsFactory(HutaoStatisticsFactoryMetadataContext context)
    {
        this.context = context;

        // Sort the events by time, make next action take O(n) in average
        ImmutableArray<GachaEvent> events = context.GachaEvents.Sort(static (x, y) => x.From.CompareTo(y.From));

        DateTimeOffset now = DateTimeOffset.UtcNow;

        // Fall back to the latest known event of each type if local metadata predates current wall-clock time.
        avatarEvent = events.LastOrDefault(g => g.From < now && g.To > now && g.Type is GachaType.ActivityAvatar)
            ?? events.Last(g => g.Type is GachaType.ActivityAvatar);
        avatarEvent2 = events.LastOrDefault(g => g.From < now && g.To > now && g.Type is GachaType.SpecialActivityAvatar)
            ?? events.Last(g => g.Type is GachaType.SpecialActivityAvatar);
        weaponEvent = events.LastOrDefault(g => g.From < now && g.To > now && g.Type is GachaType.ActivityWeapon)
            ?? events.Last(g => g.Type is GachaType.ActivityWeapon);
        chronicledEvent = events.LastOrDefault(g => g.From < now && g.To > now && g.Type is GachaType.ActivityCity)
            ?? events.LastOrDefault(g => g.Type is GachaType.ActivityCity);
    }

    public HutaoStatistics Create(GachaEventStatistics raw)
    {
        return new()
        {
            AvatarEvent = CreateWishSummary(avatarEvent, raw.AvatarEvent ?? []),
            AvatarEvent2 = CreateWishSummary(avatarEvent2, raw.AvatarEvent2 ?? []),
            WeaponEvent = CreateWishSummary(weaponEvent, raw.WeaponEvent ?? []),
            Chronicled = chronicledEvent is null || raw.Chronicled is not { Count: > 0 } ? null : CreateWishSummary(chronicledEvent, raw.Chronicled),
        };
    }

    private HutaoWishSummary CreateWishSummary(GachaEvent gachaEvent, List<ItemCount> items)
    {
        List<StatisticsItem> upItems = [];
        List<StatisticsItem> orangeItems = [];
        List<StatisticsItem> purpleItems = [];
        List<StatisticsItem> blueItems = [];

        foreach (ItemCount item in items)
        {
            IStatisticsItemConvertible? source = item.Item.StringLength switch
            {
                8U when context.IdAvatarMap.TryGetValue(item.Item, out Model.Metadata.Avatar.Avatar? avatar) => avatar,
                5U when context.IdWeaponMap.TryGetValue(item.Item, out Model.Metadata.Weapon.Weapon? weapon) => weapon,
                _ => null,
            };

            if (source is null)
            {
                continue;
            }

            StatisticsItem statisticsItem = source.ToStatisticsItem(unchecked((int)item.Count));

            // Put UP items to a separate list
            if (gachaEvent.UpOrangeList.Contains(item.Item) || gachaEvent.UpPurpleList.Contains(item.Item))
            {
                upItems.Add(statisticsItem);
            }
            else
            {
                List<StatisticsItem> list = statisticsItem.Quality switch
                {
                    QualityType.QUALITY_ORANGE => orangeItems,
                    QualityType.QUALITY_PURPLE => purpleItems,
                    QualityType.QUALITY_BLUE => blueItems,
                    _ => throw HutaoException.NotSupported("Unexpected item quality type."),
                };

                list.Add(statisticsItem);
            }
        }

        return new(
            gachaEvent,
            [.. upItems.OrderByDescending(i => i.Quality).ThenByDescending(i => i.Count)],
            [.. orangeItems.OrderByDescending(i => i.Count)],
            [.. purpleItems.OrderByDescending(i => i.Count)],
            [.. blueItems.OrderByDescending(i => i.Count)]);
    }
}
