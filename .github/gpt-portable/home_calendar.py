"""Apply the public Home and wiki code to the pinned portable build."""
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET
from fps_settings import edit

PUBLIC = Path(__file__).resolve().parents[2] / 'src/Snap.Hutao.Remastered/Snap.Hutao.Remastered'
FILES = (
    'Service/Announcement/HomeNoticeClient.cs', 'Service/Announcement/HomeNoticeFeed.cs',
    'UI/Xaml/View/Page/AnnouncementPage.Notices.cs',
    'Service/Calendar/PublicFeedClient.cs', 'Service/Calendar/PublicCalendarData.cs',
    'Service/Calendar/PublicFeedClient.Home.cs', 'Service/Calendar/PublicGameData.cs',
    'Service/Calendar/PublicFeedClient.Wiki.cs', 'Service/Calendar/PublicWikiData.cs',
    'ViewModel/Home/AnnouncementViewModel.cs', 'ViewModel/Home/HomeActivity.cs',
    'UI/Xaml/View/Page/AnnouncementPage.xaml', 'UI/Xaml/View/Page/AnnouncementPage.xaml.cs',
    'ViewModel/Calendar/CalendarDay.cs', 'ViewModel/Calendar/CalendarViewModel.cs',
    'UI/Xaml/View/Card/CalendarCard.xaml', 'UI/Xaml/View/GuideView.xaml',
    'ViewModel/Guide/GuideViewModel.cs', 'ViewModel/Setting/SettingHomeViewModel.cs',
    'UI/Xaml/View/Card/LaunchGameCard.xaml', 'ViewModel/Game/LaunchGameViewModelSlim.cs',
    'UI/Xaml/View/Card/SignInCard.xaml', 'ViewModel/Sign/SignInViewModel.cs',
    'Web/Hoyolab/Hk4e/Common/Announcement/Announcement.cs',
    'UI/Xaml/View/Window/WebView2/AnnouncementWebView2ContentProvider.cs',
    'ViewModel/Wiki/WikiEquipmentGuide.cs', 'ViewModel/Wiki/WikiAvatarStrategyComponent.cs',
    'ViewModel/Wiki/WikiAvatarViewModel.cs', 'ViewModel/Wiki/WikiWeaponViewModel.cs',
    'UI/Xaml/View/Page/WikiAvatarPage.xaml', 'UI/Xaml/View/Page/WikiWeaponPage.xaml',
)
REMOVED = (
    'Service/Announcement/AnnouncementRegex.cs', 'Service/Announcement/AnnouncementService.cs',
    'Service/Announcement/IAnnouncementService.cs', 'Service/Hutao/HutaoAsAService.cs',
    'Service/Hutao/IHutaoAsAService.cs', 'ViewModel/Home/ActivityTemplateSelector.cs',
)
FORBIDDEN = ('HutaoAnnouncementControl', 'HutaoAnnouncementTemplate', 'GetHutaoAnnouncementCollectionAsync',
             'GetAnnouncementWrapperAsync', 'GetActCalendarAsync', 'HutaoRetryKey', 'InGameRetryKey',
             'announcementTimer', 'InitializeForWikiAvatarViewAsync', 'InitializeForWikiWeaponViewAsync',
             'GetAvatarCollocationsAsync', 'GetWeaponCollocationsAsync', 'homa.hutaorp.org')


def verify(app):
    home = '\n'.join((app / name).read_text(encoding='utf-8') for name in FILES)
    for name in FORBIDDEN:
        assert name not in home, name
    for name in ('HomeGamePathPrompt', 'HomeDashboard', 'HomeActivityCalendar', 'HomeBirthdayCalendar', 'HomeBirthdayName',
                 'EditionBanner', 'HomeNoticeLink', 'DismissHomeNotice', 'WatchHomeNoticesAsync', 'HomeGreeting', 'HomeEventsTab', 'HomeGameNewsTab', 'HomeMiliastraTab', 'GameAnnouncementCard',
                 'HomeSignInSummary', 'HomeSignInGuest', 'HomeSignInStatus', 'GetRewardPreviewAsync',
                 'WikiAvatarPairings', 'WikiWeaponPairings', 'wiki.biligame.com/ys/api.php', 'GetNoticesAsync',
                 'GetScheduleAsync', 'GetBirthdaysAsync', 'HomeAnnouncementActPreviewEnabled',
                 'IsHomeAnnouncementActivityCalendarPresented', 'UseCookies = false', 'AllowAutoRedirect = false'):
        assert name in home, name
    page = (app / 'UI/Xaml/View/Page/AnnouncementPage.xaml').read_text(encoding='utf-8')
    assert page.index('HomeGreeting') < page.index('HomeDashboard') < page.index('GameAnnouncementPivot') < page.index('HomeActivityCalendar')
    # A collapsed CommandBar on Home can fire Loaded without an OverflowPopup.
    assert '<CommandBar' not in page and '<AppBarButton' not in page
    assert 'x:Load="{x:Bind DataContext.HasRedeemCodes, Mode=OneWay}"' in page
    assert 'OnCopyCodeLoaded' in page and 'OnCopyCodeUnloaded' in page
    assert not any((app / path).exists() for path in REMOVED)
    for name in (*FILES, 'UI/Xaml/View/Page/SettingPage.xaml'):
        if name.endswith('.xaml'):
            ET.parse(app / name)
    settings = (app / 'UI/Xaml/View/Page/SettingPage.xaml').read_text(encoding='utf-8')
    assert 'ViewPageSettingHomeAnnouncementRegionHeader' in settings and 'SelectedCalendarServerTimeZoneOffset' in settings
    assert 'SelectedCalendarServerTimeZoneOffset' in (app / 'UI/Xaml/View/GuideView.xaml').read_text(encoding='utf-8')


def apply(app):
    verify(PUBLIC)
    for path in FILES:
        (app / path).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(PUBLIC / path, app / path)
    for path in REMOVED:
        (app / path).unlink()

    # The snapshot already has a region selector plus unrelated settings.
    # Preserve those settings and all translations outside the changed controls.
    locales = list((PUBLIC / 'Resource/Localization').glob('SH.*resx'))
    assert len(locales) == 15
    for path in locales:
        target = app / 'Resource/Localization' / path.name
        text = path.read_text(encoding='utf-8')
        old = target.read_text(encoding='utf-8')
        changes = []
        append = []
        names = re.findall(r'<data name="(ViewPageHome\w+|ViewCardSignIn(?:Preview|Guest|Unavailable)|ViewWiki(?:Compatible|Recommendations)|ViewPageSettingHomeAnnouncementRegion\w+)"', text)
        assert 'ViewPageHomeGreetingTextDefault' in names and 'ViewWikiCompatible' in names
        for name in names + ['ViewPageSettingHomeAnnouncementAct'+key for key in ('PreviewHeader', 'PreviewDescription', 'IsEnableDescription')]:
            pattern = re.compile(r'<data name="'+name+r'"[^>]*>.*?</data>', re.S)
            label = pattern.search(text).group()
            if pattern.search(old):
                changes.append((pattern, label))
            else:
                append.append('  '+label)
        if append:
            changes.append(('</root>', '\n'.join(append+['</root>'])))
        edit(target, changes)
        ET.parse(target)

    tests = app.with_name(app.name + '.Test')
    public_tests = PUBLIC.with_name(PUBLIC.name + '.Test')
    for name in ('RuntimeBehavior/PublicCalendarTest.cs', 'RuntimeBehavior/PublicGameFeedTest.cs', 'RuntimeBehavior/HomeNoticeTest.cs'):
        shutil.copyfile(public_tests / name, tests / name)
    project = tests.name + '.csproj'
    lines = (public_tests / project).read_text(encoding='utf-8').splitlines()
    calendar = [line for line in lines if 'Link="Production/Calendar/' in line]
    assert len(calendar) == 6
    notices = [line for line in lines if 'Link="Production/Notices/' in line]
    assert len(notices) == 2
    anchor = next(line for line in lines if 'Production/StartupPipeName.cs' in line)
    edit(tests / project, [(anchor, '\n'.join(calendar + notices + [anchor]))])
    verify(app)
    print('::notice::Verified welcome, dashboard, official game tabs, signed-out check-in and optional wiki guides. Independent Home notices enabled.')


if __name__ == '__main__':
    verify(PUBLIC)
