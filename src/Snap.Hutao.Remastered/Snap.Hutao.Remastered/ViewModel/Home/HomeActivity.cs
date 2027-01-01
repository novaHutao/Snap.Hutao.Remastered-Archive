// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Model;
using Snap.Hutao.Remastered.Model.Intrinsic;
using Snap.Hutao.Remastered.Model.Metadata.Converter;
using Snap.Hutao.Remastered.Model.Metadata.Item;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.ViewModel.Calendar;
using System.Collections.Immutable;
using System.Globalization;

namespace Snap.Hutao.Remastered.ViewModel.Home;

[WinRT.GeneratedBindableCustomProperty([nameof(Name), nameof(Status), nameof(Countdown), nameof(Duration)], [])]
public sealed partial class HomeActivity : ObservableObject
{
    private readonly PublicActivity activity;

    internal HomeActivity(PublicActivity activity, CalendarMetadataContext? metadata, long now)
    {
        this.activity = activity;
        Name = activity.IsWish && activity.Version.Length > 0 ? $"{activity.Version}  {activity.Name}" : activity.Name;
        Items = [.. activity.Items.Select(item => new HomeActivityItem(item, metadata, activity.IsWish))];
        if (activity.IsScheduled)
        {
            // A locale does not select a server. This feed uses the Asia schedule.
            Duration = $"{Format(activity.Start)} – {Format(activity.End)}  (UTC+8)";
        }

        Refresh(now);
    }

    public string Name { get; }

    public string Status { get; private set => SetProperty(ref field, value); } = string.Empty;

    public string Duration { get; } = string.Empty;

    public string Countdown { get; private set => SetProperty(ref field, value); } = string.Empty;

    public ImmutableArray<HomeActivityItem> Items { get; }

    internal bool Refresh(long now)
    {
        if (!activity.IsVisible(now, includePreviews: true))
        {
            return false;
        }

        bool upcoming = !activity.IsScheduled || now < activity.Start;
        Status = upcoming ? SH.WebHoyolabGameRecordActCalendarActStatusUpcoming : SH.WebHoyolabGameRecordActCalendarActStatusOngoing;
        if (activity.IsScheduled)
        {
            TimeSpan span = TimeSpan.FromSeconds((upcoming ? activity.Start : activity.End) - now);
            Countdown = span.Days > 0
                ? SH.FormatWebHoyolabGameRecordActCalendarCountdownDaysAndHours(span.Days, span.Hours)
                : span.Hours > 0 ? SH.FormatWebHoyolabGameRecordActCalendarCountdownHours(span.Hours) : $"{Math.Max(1, (int)Math.Ceiling(span.TotalMinutes))} min";
        }

        return true;
    }

    private static string Format(long value) => DateTimeOffset.FromUnixTimeSeconds(value)
        .ToOffset(TimeSpan.FromHours(8)).ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
}

[WinRT.GeneratedBindableCustomProperty]
public sealed partial class HomeActivityItem
{
    internal HomeActivityItem(PublicReward reward, CalendarMetadataContext? metadata, bool isWish)
    {
        Name = reward.Name;
        Rarity = (QualityType)reward.Rank;
        Quantity = reward.Amount > 0 ? reward.Amount.ToString(CultureInfo.CurrentCulture) : string.Empty;
        Uri? icon = null;
        if (metadata is not null)
        {
            if (isWish)
            {
                Item? item = metadata.Avatars.FirstOrDefault(a => (uint)a.Id == reward.Id)?.ToItem<Item>()
                    ?? metadata.Weapons.FirstOrDefault(w => (uint)w.Id == reward.Id)?.ToItem<Item>();
                icon = item?.Icon;
            }
            else if (metadata.IdMaterialMap.TryGetValue(reward.Id, out Material? material))
            {
                icon = ItemIconConverter.IconNameToUri(material.Icon);
            }
        }

        Icon = icon ?? InstalledLocation.ToAbsoluteUri("ms-appx:///Resource/ItemIcon/UI_ImgSign_ItemIcon.png");
    }

    public string Name { get; }

    public string Quantity { get; }

    public Uri Icon { get; }

    public QualityType Rarity { get; }
}
