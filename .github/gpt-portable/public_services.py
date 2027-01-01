"""Apply public read-only feeds and controls without replacing unrelated portable features."""
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET
from fps_settings import edit
from home_calendar import PUBLIC

FILES = (
    'Core/Caching/ImageCacheDownloadOperation.cs',
    'Core/IO/Http/ServerDomainRedirectHandler.cs',
    'Service/BackgroundMediaPlayer/BackgroundMediaPlayerService.cs',
    'Service/Calendar/PublicFeedClient.Community.cs',
    'Service/Calendar/PublicFeedClient.Resources.cs',
    'Service/Calendar/Md3Feed.cs',
    'Service/Calendar/PublicFeedClient.Statistics.cs',
    'Service/Calendar/PublicFeedClient.Wishes.cs',
    'Service/DailyNote/DailyNoteTileImageCache.cs',
    'Service/GachaLog/GachaLogHutaoCloudService.cs',
    'Service/GachaLog/IGachaLogHutaoCloudService.cs',
    'Service/Git/BuiltInRepositoryCatalog.cs',
    'Service/Hutao/AvatarStrategyService.cs',
    'Service/Hutao/HutaoUserOptions.cs',
    'Service/Hutao/PublicStatistics.cs',
    'UI/Xaml/Control/Theme/Uri.xaml',
    'UI/Xaml/View/Page/FeedbackPage.xaml',
    'UI/Xaml/View/Page/HutaoPassportPage.xaml',
    'UI/Xaml/View/Page/RoleCombatPage.xaml',
    'UI/Xaml/View/Page/SpiralAbyssRecordPage.xaml',
    'ViewModel/Complex/CommunityAbyssViewModel.cs',
    'ViewModel/Complex/HutaoRoleCombatDatabaseViewModel.cs',
    'ViewModel/Complex/HutaoSpiralAbyssDatabaseViewModel.cs',
    'ViewModel/Complex/StatisticsText.cs',
    'ViewModel/Complex/Team.cs',
    'ViewModel/Complex/TeamAppearanceView.cs',
    'ViewModel/Feedback/FeedbackViewModel.cs',
    'ViewModel/GachaLog/HutaoCloudStatisticsViewModel.cs',
    'ViewModel/RoleCombat/RoleCombatViewModel.cs',
    'ViewModel/SpiralAbyss/SpiralAbyssViewModel.cs',
    'Web/Endpoint/Hutao/IHomaGachaLogEndpoints.cs',
    'Web/Endpoint/Hutao/IHomaRoleCombatEndpoints.cs',
    'Web/Endpoint/Hutao/IHomaSpiralAbyssEndpoints.cs',
    'Web/Endpoint/Hutao/IInfrastructureEndpoints.cs',
    'Web/Endpoint/Hutao/IInfrastructureMetadataEndpoints.cs',
    'Web/Endpoint/Hutao/PublicServiceRoutes.cs',
    'Web/Enka/EnkaClient.cs',
    'Web/Hutao/GachaLog/GachaEventStatistics.cs',
    'Web/Hutao/GachaLog/HomaGachaLogClient.cs',
    'Web/Hutao/HutaoInfrastructureClient.cs',
    'Web/Hutao/RoleCombat/HutaoRoleCombatClient.cs',
    'Web/Hutao/SpiralAbyss/HutaoSpiralAbyssClient.cs',
    'Web/Hutao/SpiralAbyss/Overview.cs',
    'Web/Hutao/Wallpaper/HutaoWallpaperClient.cs',
)

REMOVED = (
    'Core/LifeCycle/SentryIpAddressEnricher.cs',
    'Service/Hutao/HutaoRoleCombatService.cs',
    'Service/Hutao/HutaoRoleCombatStatisticsCache.cs',
    'Service/Hutao/HutaoSpiralAbyssService.cs',
    'Service/Hutao/HutaoSpiralAbyssStatisticsCache.cs',
    'Service/Hutao/IHutaoRoleCombatService.cs',
    'Service/Hutao/IHutaoRoleCombatStatisticsCache.cs',
    'Service/Hutao/IHutaoSpiralAbyssService.cs',
    'Service/Hutao/IHutaoSpiralAbyssStatisticsCache.cs',
    'Service/Hutao/ObjectCacheService.cs',
    'Web/Endpoint/Hutao/IInfrastructureEnkaEndpoints.cs',
    'Web/Endpoint/Hutao/IInfrastructureGitRepositoryEndpoints.cs',
    'Web/Endpoint/Hutao/IInfrastructureStrategyEndpoints.cs',
    'Web/Endpoint/Hutao/IInfrastructureWallpaperEndpoints.cs',
    'Web/Hutao/Strategy/HutaoStrategyClient.cs',
)

def window(app, path, start, end):
    def extract(root):
        text = (root / path).read_text(encoding='utf-8')
        left = text.index(start)
        return text[left:text.index(end, left + len(start))]

    edit(app / path, [(extract(app), extract(PUBLIC))])


def verify(app):
    for path in REMOVED:
        assert not (app / path).exists(), path
    for path in FILES:
        assert (app / path).read_bytes() == (PUBLIC / path).read_bytes(), path
    pages = app / 'UI/Xaml/View/Page'
    for path in ('SpiralAbyssRecord', 'RoleCombat', 'GachaLog', 'HutaoPassport', 'Setting', 'Feedback', 'WikiAvatar', 'WikiWeapon'):
        ET.parse(pages / (path + 'Page.xaml'))
    code = '\n'.join(path.read_text(encoding='utf-8') for path in app.rglob('*.cs') if 'obj' not in path.parts)
    for removed in ('SentryIpAddressEnricher', 'videoUriMapper', 'GetForwardPlayerInfoAsync', 'GetForwardDataAsync',
                    'GetCurrentEventStatisticsAsync', 'HutaoStrategyClient', 'IHutaoSpiralAbyssStatisticsCache',
                    'StatisticsAvatarAttendanceRate(', 'StatisticsTeamCombination(', 'GetAvatarCollocationsAsync(',
                    'GetWeaponCollocationsAsync(', 'GetGitRepositoryAsync('):
        assert removed not in code, removed
    public = '\n'.join((app / ('Service/Calendar/PublicFeedClient' + suffix + '.cs')).read_text(encoding='utf-8')
                       for suffix in ('', '.Statistics', '.Resources', '.Community', '.Wishes'))
    assert all(key in public for key in ('UseCookies = false', 'AllowAutoRedirect = false', 'Statistics/Overview',
                                        'Avatar/UtilizationRate', 'Avatar/AttendanceRate', 'Avatar/HoldingRate',
                                        'Team/Combination', 'RoleCombat/Statistics', 'GetWishStatisticsAsync', 'GetWishTalliesAsync'))
    assert not any(key in public for key in ('SetAccessToken', 'GetAccessTokenAsync', 'HutaoUserOptions', 'UploadRecord',
                                           'UserAndUid', 'PlayerUid', 'SendCookie', 'ServerCertificateCustomValidationCallback'))
    for filename in ('SpiralAbyssRecord', 'RoleCombat', 'GachaLog'):
        text = (pages / (filename + 'Page.xaml')).read_text(encoding='utf-8')
        assert 'StatisticsSummary' in text and 'RefreshStatisticsCommand' in text
    wishes = (pages / 'GachaLogPage.xaml').read_text(encoding='utf-8')
    assert 'GuestWishStatisticsTab' in wishes and wishes.count('ContentTemplate="{StaticResource PublicWishTemplate}"') == 2
    assert 'WishTallySummary' in wishes and 'WishSwitchPeriod' in wishes and 'WishTallyPulls' in wishes
    assert 'PublicServiceRoutes.Static' in (app / 'Web/Endpoint/Hutao/StaticResourcesEndpoints.cs').read_text(encoding='utf-8')
    assert 'GetPlayerInfoAsync' in (app / 'Service/User/ProfilePictureService.cs').read_text(encoding='utf-8')
    assert 'GetPortableVersionAsync' in (app / 'ViewModel/Setting/SettingViewModel.cs').read_text(encoding='utf-8')
    assert 'api.yshelper.com/ys/getAbyssRank.php' in public and 'CommunityStatisticsSummary' in (pages / 'SpiralAbyssRecordPage.xaml').read_text(encoding='utf-8')
    assert 'Md3Feed.Url' in public and 'repositories/1512115161/releases?per_page=50' in (app/'Service/Calendar/Md3Feed.cs').read_text(encoding='utf-8')
    assert 'UseCookies = false' in (app / 'Core/IO/Http/ServerDomainRedirectHandler.cs').read_text(encoding='utf-8')


def apply(app):
    verify(PUBLIC)
    for path in FILES:
        (app / path).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(PUBLIC / path, app / path)
    for path in REMOVED:
        (app / path).unlink()

    # The snapshot retains additional startup steps, portrait fallbacks and
    # archive settings. Edit only the affected statements and XAML sections.
    edit(app / 'Core/LifeCycle/AppActivation.cs', [
        (re.compile(r'        // Sentry IpAddress Traits.*?(?=        // Skip the first-run guide)', re.S), '')])
    edit(app / 'Service/User/ProfilePictureService.cs', [
        ('                await enkaClient.GetForwardPlayerInfoAsync(userGameRole, token).ConfigureAwait(false) ??\n', '')])
    edit(app / 'Web/Endpoint/Hutao/StaticResourcesEndpoints.cs', [
        ('ServerDomainService.Current.GetApiRoot()', 'PublicServiceRoutes.Static'),
        ('{Root}/static/size', '{PublicServiceRoutes.Api}/static/size')])
    path = 'UI/Xaml/View/Page/GachaLogPage.xaml'
    window(app, path, '        <Flyout', '        </Flyout>')
    page = (PUBLIC / path).read_text(encoding='utf-8')
    templates = page[page.index('        </Flyout>'):page.index('        </DataTemplate>', page.index('<DataTemplate x:Key="PublicWishTemplate"')) + len('        </DataTemplate>')]
    edit(app / path, [('        </Flyout>', templates)])
    window(app, path, '        <shuxc:StandardView.EmptyContent>', '        </shuxc:StandardView.EmptyContent>')
    window(app, 'UI/Xaml/View/Page/GachaLogPage.xaml', '            <PivotItem x:Name="PivotStatistics"', '            </PivotItem>')
    path = 'UI/Xaml/View/Page/SettingPage.xaml'
    target = app / path
    check = '                                    Command="{x:Bind DataContext.CheckUpdateCommand, Mode=OneWay}"'
    assert target.read_bytes().count(check.encode()) == 2
    newline = b'\r\n' if b'\r\n' in target.read_bytes() else b'\n'
    target.write_bytes(target.read_bytes().replace(check.encode(),
        b'                                    AutomationProperties.AutomationId="PortableCheckUpdate"' + newline + check.encode()))
    src = (PUBLIC / path).read_text(encoding='utf-8')
    i = src.rindex('<cwc:SettingsCard', 0, src.index('Name=ViewStatsServiceDescription}'))
    replacement = src[i:src.index('</cwc:SettingsCard>', i) + len('</cwc:SettingsCard>')]
    edit(app / path, [(re.compile(r'<cwc:SettingsCard\s+Description="\{shuxm:ResourceString Name=ViewPageSettingServerDomainModeDescription\}".*?</cwc:SettingsCard>', re.S), replacement)])

    locales = list((PUBLIC / 'Resource/Localization').glob('SH.*resx'))
    assert len(locales) == 15
    for source in locales:
        target = app / 'Resource/Localization' / source.name
        text = source.read_text(encoding='utf-8')
        labels = re.findall(r'<data name="ViewStats\w+".*?</data>', text, re.S)
        assert len(labels) == 34
        edits = [('</root>', '\n'.join(['  ' + label for label in labels] + ['</root>']))]
        for name in ('ViewSpiralAbyssAvatarUsageRankDescription', 'ViewSpiralAbyssAvatarAppearanceRankDescription',
                     'WebServerDomainModePrimary', 'WebServerDomainModeBackup'):
            pattern = re.compile(r'<data name="' + name + r'"[^>]*>.*?</data>', re.S)
            if match := pattern.search(text):
                edits.append((pattern, match.group()))
        edit(target, edits)
        ET.parse(target)
    tests = app.with_name(app.name + '.Test')
    origin = PUBLIC.with_name(PUBLIC.name + '.Test')
    for path in ('RuntimeBehavior/PublicStatisticsTest.cs', 'BaseClassLibrary/HttpClientTest.cs'):
        shutil.copyfile(origin / path, tests / path)
    project = tests.name + '.csproj'
    lines = (origin / project).read_text(encoding='utf-8').splitlines()
    services = [line for line in lines if 'Link="Production/Services/' in line]
    assert len(services) >= 10
    anchor = next(line for line in lines if 'Production/StartupPipeName.cs' in line)
    edit(tests / project, [(anchor, '\n'.join(services + [anchor]))])
    verify(app)
    print('::notice::Public statistics, service routes, localization and signed-out UI applied. Legacy cloud actions isolated.')


if __name__ == '__main__':
    verify(PUBLIC)
