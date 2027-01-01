// Licensed under the MIT license.
using Microsoft.UI.Xaml;
using Snap.Hutao.Remastered.Service.Navigation;
using Snap.Hutao.Remastered.UI.Xaml.View.Page;

namespace Snap.Hutao.Remastered.UI.Xaml.Control;

public partial class ScopedPage
{
    [WinRT.DynamicWindowsRuntimeCast(typeof(global::Microsoft.UI.Xaml.Controls.Button))]
    public void OnMd3Navigate(object sender, RoutedEventArgs args)
    {
        if (scope is null || CancellationToken.IsCancellationRequested || sender is not global::Microsoft.UI.Xaml.Controls.Button { Tag: string route })
        {
            return;
        }

        Type? page = route switch
        {
            "Announcement" => typeof(AnnouncementPage),
            "LaunchGame" => typeof(LaunchGamePage),
            "DailyNote" => typeof(DailyNotePage),
            "GachaLog" => typeof(GachaLogPage),
            "Achievement" => typeof(AchievementPage),
            "AvatarProperty" => typeof(AvatarPropertyPage),
            "Cultivation" => typeof(CultivationPage),
            "Backpack" => typeof(BackpackPage),
            "SpiralAbyssRecord" => typeof(SpiralAbyssRecordPage),
            "RoleCombat" => typeof(RoleCombatPage),
            "HardChallenge" => typeof(HardChallengePage),
            "WikiAvatar" => typeof(WikiAvatarPage),
            "WikiWeapon" => typeof(WikiWeaponPage),
            "WikiMonster" => typeof(WikiMonsterPage),
            "Plugin" => typeof(PluginPage),
            "HutaoPassport" => typeof(HutaoPassportPage),
            "Feedback" => typeof(FeedbackPage),
            "Setting" => typeof(SettingPage),
            _ => null,
        };
        if (page is not null)
        {
            scope.ServiceProvider.GetRequiredService<INavigationService>().Navigate(page, NavigationExtraData.Default, true);
        }
    }
}
