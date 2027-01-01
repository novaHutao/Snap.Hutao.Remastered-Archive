import hashlib, json, os, shutil, subprocess, sys, zipfile
from pathlib import Path
from portable_tools import current_script, prepare_launcher
repo = 'novaHutao/Snap.Hutao.Remastered-Archive'
tag = '2.0.0'
cmd = 'Update-Portable.cmd'
exe = 'Snap.Hutao.Portable.exe'
def sha(p):
    with open(p,'rb') as f:
        return hashlib.file_digest(f,'sha256').hexdigest()

version = '2.0.0.101'
import re
assert re.fullmatch(r'2\.\d+\.\d+\.\d+', version) and tag == version.rsplit('.', 1)[0]
prev = '0.1.3.261225'
base = 'Snap.Hutao.Remastered-Archive-{}-Portable-{}-win-x64.zip'
source = Path(os.environ.get('RUNNER_TEMP', '.')) / 'gpt-src'
bundle = Path('package').resolve()
output = Path('release').resolve()

def replace(path, a, b):
    data = path.read_bytes()
    if data.count(a) != 1:
        raise ValueError(path.name)
    path.write_bytes(data.replace(a, b))

def apply_startup(app):
    # Overlay only the public startup code on the pinned application. Keep
    # the snapshot's extra settings page features and existing game controls.
    from fps_settings import edit
    public = Path(__file__).resolve().parents[2] / 'src/Snap.Hutao.Remastered/Snap.Hutao.Remastered'
    tests = app.with_name(app.name + '.Test')
    public_tests = public.with_name(public.name + '.Test')
    files = ['Core/PortableProfile.cs', 'Core/AppDataPaths.cs', 'Service/AppOptions.cs',
             'Core/LifeCycle/Startup/AdministratorRestart.cs', 'Core/LifeCycle/Startup/AdministratorRestart.Preference.cs']
    for item in files:
        shutil.copyfile(public / item, app / item)
    vm = 'ViewModel/Setting/SettingViewModel.cs'
    edit(app / vm, [
        ('using Snap.Hutao.Remastered.Core.Logging;', 'using Snap.Hutao.Remastered.Core.LifeCycle.Startup;\nusing Snap.Hutao.Remastered.Core.Logging;'),
        ('AppOptions?.AutoRestartAsAdmin?.Value ?? false', 'AppOptions?.AutoRestartAsAdmin?.Value ?? AdministratorRestart.IsEnabled'),
        ('        if (AutoRestartAsAdminEnabled && !IsStartupAsAdminEnabled)',
         '        // Loading the manual launch preference must not modify an existing Windows startup task.\n'
         '        if (!IsStartupEnabled && AutoRestartAsAdminEnabled && !IsStartupAsAdminEnabled)'),
    ])
    settings = (public / vm).read_text(encoding='utf-8')
    anchor = '        CheckUpdateResult result = await updateService.CheckUpdateAsync().ConfigureAwait(false);'
    first = settings.rindex('        if (RuntimeEnvironment.IsUnpackaged)', 0, settings.index(anchor))
    edit(app / vm, [(anchor, settings[first:settings.index(anchor)] + anchor)])
    assert (app / vm).read_text(encoding='utf-8').replace('        Storage.RefreshStaticResourceStatus();\n', '') == (public / vm).read_text(encoding='utf-8')
    picker = 'Command="{x:Bind DataContext.PickGamePathCommand, Mode=OneWay}"'
    edit(app / 'UI/Xaml/View/Page/LaunchGamePage.xaml', [
        (picker, 'AutomationProperties.AutomationId="GamePathPicker"\n                        ' + picker),
    ])
    test = 'RuntimeBehavior/AdministratorStartupTest.cs'
    shutil.copyfile(public_tests / test, tests / test)
    project = 'Snap.Hutao.Remastered.Test.csproj'
    links = (public_tests / project).read_text(encoding='utf-8').splitlines()
    anchor = next(line for line in links if 'Production/StartupPipeName.cs' in line)
    add = [line for line in links if any('Production/' + item in line for item in
           ('AdministratorRestart.Preference.cs', 'SettingKeys.cs', 'PortableProfile.cs'))]
    assert len(add) == 3
    edit(tests / project, [(anchor, '\n'.join([anchor] + add))])
    print('::notice::Prepared shared elevation preference and portable profile recovery with the standard Windows consent flow')

def prepare():
    commit = '89b2d3ce6f22aa0e49a3cf3824c8ec9941267091'
    repo_root = Path(__file__).resolve().parents[2]
    archive = Path('source.zip').resolve()
    if archive.exists():
        archive.unlink()
    subprocess.run(['git', 'archive', '--format=zip', '-o', str(archive), commit], cwd=repo_root, check=True)
    with zipfile.ZipFile(archive) as z:
        source.mkdir()
        for member in z.infolist():
            if member.is_dir():
                continue
            z.extract(member, source)
    archive.unlink()
    app = source / 'src/Snap.Hutao.Remastered/Snap.Hutao.Remastered'
    launcher = source / '.github/portable'
    numeric = lambda v: ', '.join(v.split('.')).encode()
    replace(app/'Core/HutaoRuntime.cs', numeric(prev), numeric(version))
    # Overlay only the public changelog provider, not the global service domains.
    provider = Path('UI/Xaml/View/Window/WebView2/UpdateLogContentProvider.cs')
    public = Path(__file__).resolve().parents[2] / 'src/Snap.Hutao.Remastered/Snap.Hutao.Remastered'
    shutil.copyfile(public / provider, app / provider)
    text = (app / provider).read_text(encoding='utf-8')
    assert f'https://github.com/{repo}/releases/tag/{tag}' in text
    assert 'CoreWebView2.Navigate(ReleaseNotesUrl)' in text and 'statements/latest.html' not in text
    assert 'IServerDomainService' not in text and 'OnInitialNavigationCompleted' in text
    print('::notice::Startup WebView2 changelog points to the installed MD3 release')
    # Use the same updater inside the two ZIPs and as a standalone download.
    updater = current_script()
    assert b'https://api.github.com/repositories/$RepositoryId/releases?per_page=50' in updater
    assert b"$RepositoryId = '1512115161'" in updater
    assert b'Merge-LocalContentDelivery' in updater and b'Get-PortableSha256' in updater
    (source/'scripts'/cmd).write_bytes(updater)
    prepare_launcher(launcher, version, updater)
    short = version.rsplit('.',1)[0]
    attrs = (f'<Version>{short}</Version><AssemblyVersion>{version}</AssemblyVersion>'
             f'<FileVersion>{version}</FileVersion><InformationalVersion>{version}</InformationalVersion>'
             '<Product>Snap.Hutao.Remastered-Archive</Product><AssemblyTitle>Snap.Hutao.Remastered-Archive</AssemblyTitle>'
             '<IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>')
    replace(app/'Snap.Hutao.Remastered.csproj', b'<OutputType>WinExe</OutputType>', b'<OutputType>WinExe</OutputType>'+attrs.encode())
    replace(app/'Package.appxmanifest', b'Version="2.1.0.0"', f'Version="{version}"'.encode())
    replace(app/'Package.appxmanifest', b'<DisplayName>Snap Hutao Remastered</DisplayName>', b'<DisplayName>Snap.Hutao.Remastered-Archive</DisplayName>')
    apply_startup(app)
    import home_calendar
    home_calendar.apply(app)
    import fps_settings
    fps_settings.apply(app)
    import independent_fps
    independent_fps.apply(app)
    import public_services
    public_services.apply(app)
    import md3
    md3.apply(app)
    # Keep extra language strings for the actual portable XAML in sync with the public files.
    from xml.etree import ElementTree as ET
    keys = {key for page in (app/'UI/Xaml/View/Page').glob('*Page.xaml')
            for key in re.findall(r'\{shuxm:ResourceString Name=(\w+)\}', page.read_text(encoding='utf-8'))}
    for name in ('SH.resx', 'SH.en.resx', 'SH.zh-Hant.resx'):
        relative = 'Resource/Localization/' + name
        existing = {value.get('name') for value in ET.parse(app/relative).findall('data')}
        missing = keys - existing
        translations = [ET.tostring(value, encoding='unicode').strip()
                        for value in ET.parse(public/relative).findall('data') if value.get('name') in missing]
        assert len(translations) == len(missing), name
        if translations:
            replace(app/relative,b'</root>', ('\n'.join(translations)+'\n</root>').encode())
        assert keys <= {value.get('name') for value in ET.parse(app/relative).findall('data')}
    print(f'::notice::Verified {len(keys)} page strings in English and Simplified and Traditional Chinese')


def run(*args, log='build.log'):
    # Keep private compiler diagnostics off public workflow logs.
    with open(source.parent/log,'wb') as f:
        result = subprocess.run(args, cwd=source, env=dict(os.environ,GITHUB_WORKSPACE=str(source)),
                                stdin=subprocess.DEVNULL,stdout=f,stderr=subprocess.STDOUT)
    if result.returncode:
        import re
        errors = (source.parent/log).read_text(errors='replace')
        codes = sorted(set(re.findall(r'\b(?:NETSDK|NU|CS|MSB|WMC|APPX|IL|LNK|PRI)\d{3,6}\b', errors)))
        print('::error::Build step failed: '+str(args[0:2])+' '+str(codes))
        # Only report locations of diagnostics in the release UI, never private logs.
        errors_seen = set()
        for location in re.finditer(r'((?:PublicStatistics|PublicServiceRoutes|PublicFeedClient\.(?:Statistics|Resources|Community|Wishes)|ServerDomainRedirectHandler|GachaLogHutaoCloudService|Hutao(?:WallpaperClient|InfrastructureClient|UserOptions|SpiralAbyssDatabaseViewModel|RoleCombatDatabaseViewModel|CloudStatisticsViewModel)|CommunityAbyssViewModel|FeedbackViewModel|SettingViewModel|BackgroundMediaPlayerService|StatisticsText|Team|TeamAppearanceView|ImageCacheDownloadOperation|AvatarStrategyService|SpiralAbyssViewModel|RoleCombatViewModel|Overview)\.cs|(?:GachaLog|SpiralAbyssRecord|RoleCombat|HutaoPassport|Feedback)Page\.xaml|AnnouncementPage\.xaml(?:\.cs)?|Public(?:FeedClient(?:\.Wiki|\.Home)?|CalendarData|GameData|WikiData)\.cs|LaunchGameCard\.xaml|LaunchGameViewModelSlim\.cs|SignInCard\.xaml|SignInViewModel\.cs|Wiki(?:Avatar|Weapon)Page\.xaml|Wiki(?:EquipmentGuide|AvatarStrategyComponent|AvatarViewModel|WeaponViewModel)\.cs|AnnouncementWebView2ContentProvider\.cs|Announcement\.cs|HomeActivity\.cs|HomeNotice(?:Feed|Client)\.cs|AnnouncementPage\.Notices\.cs|AnnouncementViewModel\.cs|CalendarViewModel\.cs|CalendarDay\.cs|CalendarCard\.xaml|GuideViewModel\.cs|SettingHomeViewModel\.cs|GuideView\.xaml|SettingPage\.xaml|UpdateLogContentProvider\.cs|LaunchGamePage\.xaml|OverlayView\.xaml|LaunchOptions\.FrameRate\.cs|FrameRatePreference\.cs|LaunchGamePresetSettings\.FrameRate\.cs)\((\d+),\s*(\d+)\)[^\r\n]*?\b((?:WMC|CS)\d{3,6})\b', errors):
            if ' error ' in location[0] and location.groups() not in errors_seen and len(errors_seen) < 8:
                errors_seen.add(location.groups())
                print(f'::error::{location[4]} in {location[1]} at {location[2]},{location[3]}')
        diagnostics = [line for line in errors.splitlines() if ' error ' in line.lower()]
        diagnostics.sort(key=lambda line: 'error CS' not in line)
        for line in diagnostics[:25]:
            print(line[:450])
        raise RuntimeError(log)

def tests():
    import xml.etree.ElementTree as ET
    results = source.parent/'results'
    run('dotnet','test','src/Snap.Hutao.Remastered/Snap.Hutao.Remastered.Test','-c','Release',
        '--logger','trx;LogFileName=release.trx','--results-directory', str(results),
        '--','RunConfiguration.TreatNoTestsAsError=true')
    tests = ET.parse(results/'release.trx').findall('.//{*}UnitTestResult')
    passed = sum(t.get('outcome')=='Passed' for t in tests)
    skipped = sum(t.get('outcome')=='NotExecuted' for t in tests)
    assert passed and passed+skipped==len(tests)
    notices = [t for t in tests if t.get('testName', '').startswith('HomeNotice')]
    assert len(notices) >= 8 and all(t.get('outcome') == 'Passed' for t in notices)
    print(f'::notice::Home notice selection, dismissal, links, cache and refresh checks: {len(notices)}')
    calendar = [t for t in tests if t.get('testName', '').startswith('Public')]
    assert len(calendar) >= 16 and all(t.get('outcome') == 'Passed' for t in calendar)
    services = [t for t in calendar if t.get('testName', '').startswith(('PublicStatistics', 'PublicServices'))]
    assert len(services) >= 21 and len(calendar) - len(services) >= 16
    assert {
        'PublicStatistics403FallbackPreservesSampleBoundaries',
        'PublicStatisticsTallyDirectoryUsesValidatedMirrorAfterBlockedOrMalformedResponse',
        'PublicStatisticsPreviousTheaterUsesOnlyMatchingRecentSnapshot',
        'PublicStatisticsRejectsShiftedBannersAndImplausibleTallyTotals',
        'PublicStatisticsWishTalliesUseOnlyPublicBannerIdsAndKeepOtherPoolsOnFailure',
    }.issubset({t.get('testName') for t in services})
    print(f'::notice::Public statistics and service checks: {len(services)}. Home and wiki checks: {len(calendar) - len(services)}')
    fps_cases = [t for t in tests if any(key in t.get('testName', '') for key in
        ('MissingPresetMembersMatchFreshProfile', 'ExistingPresetKeepsValidChoices',
         'LegacyPresetIsBoundedBeforeApplicationAndResave', 'FpsOnlyConfigurationDoesNotRequireLegacyIslandInjection',
         'FinalStateAlsoBoundsBothTargets', 'InvalidSettingsUseTheirOwnDefault',
         'IndependentSwitchesRoundTrip', 'PreviousSettingsPreserveEffectiveState', 'PreviousPresetWithOmittedChildDefaultsToOldMaster'))]
    assert len(fps_cases) >= 15 and all(t.get('outcome')=='Passed' for t in fps_cases)
    startup = [t for t in tests if t.get('testName', '') in {
        'FreshStartupRequestsConsentOnlyWhenNotAlreadyElevated', 'SavedAdminChoiceSurvivesRestartAndCanBeChanged',
        'UnreadableSettingDoesNotTriggerElevation', 'ElevatedRestartRecoversOnlyItsOwnPortableProfile',
        'RelativeProfileOverrideIsRejected'}]
    assert len(startup) == 5 and all(t.get('outcome') == 'Passed' for t in startup)
    print('::notice::All five administrator startup and portable data path tests passed')
    print(f'::notice::Release tests: total {len(tests)}, passed {passed}, not executed {skipped}')
    run('pwsh','-NoProfile','-File','scripts/Test-ViewModelBindingDeclarations.ps1')

def tools():
    run('dotnet','tool','restore')

def native():
    run('dotnet','cake','publish_signpath.cake','--publishAot=true','--target=BuildAndZip')

def validate():
    run('pwsh','-NoProfile','-File','scripts/Test-XamlCollectionBoundaries.ps1','-GeneratedDirectory','src/Snap.Hutao.Remastered/Snap.Hutao.Remastered/obj')
    (archive,) = (source/'src/output').glob('*-unsigned.zip')
    app = bundle/'App'
    with zipfile.ZipFile(archive) as z:
        for item in z.infolist():
            if not item.filename.lower().endswith('.pdb'):
                z.extract(item,app)
    binary = (app/'Snap.Hutao.Remastered.exe').read_bytes()
    assert f'https://github.com/{repo}/releases/tag/{tag}'.encode('utf-16le') in binary
    assert f'https://raw.githubusercontent.com/{repo}/main/announcements/home.json'.encode('utf-16le') in binary
    assert '/statements/latest.html'.encode('utf-16le') not in binary
    print('::notice::Verified GitHub release URL in Native AOT executable and absence of legacy changelog path')
    subprocess.run([sys.executable, 'Check-PackagedUI.py', str(app/'resources.pri')], check=True)
    run('pwsh','-NoProfile','-File','scripts/Test-NativePublish.ps1','-PublishDirectory',str(app))

def launcher_files():
    run('dotnet','publish','.github/portable/Portable.csproj','-c','Release','-r','win-x64','-o',str(bundle))
    launcher = (bundle/exe).read_bytes()
    assert sha(source/'scripts'/cmd).encode('utf-16le') in launcher
    assert repo.encode('utf-16le') in launcher and '1512115161'.encode('utf-16le') in launcher
    print('::notice::Verified launcher repository ID and exact bundled updater pin')
    shutil.copyfile(source/'LICENSE',bundle/'LICENSE.txt')
    for name in ['Prepare-OfflineContentDelivery.py',cmd]:
        shutil.copyfile(source/'scripts'/name,bundle/name)
    (bundle/'portable-version.txt').write_text(version,encoding='ascii')

def pack():
    output.mkdir()
    # Reuse archived offline resources and MIT FPS unlocker from Release 0.1.3 on this repository.
    seed_tag = '0.1.3'
    name = base.format(seed_tag,'Full')
    subprocess.run(['gh','release','download',seed_tag,'-R',repo,'-p',name],check=True)
    assert sha(name) == 'faa21dbd62d1c0d762a75ffe013e55fa7f7026bf8a6b8df9032affb0d47c2c2c'
    with zipfile.ZipFile(name) as seed:
        note = Path('README-PORTABLE.txt').read_text(encoding='utf-8')
        assert tag in note and '120 FPS' in note and '10–240 FPS' in note
        (bundle/'README-PORTABLE.txt').write_bytes(note.replace('\n', '\r\n').encode('utf-8'))
        shutil.copyfile(bundle/cmd,output/cmd)
        for kind, prefixes in [('Update',('App/FpsUnlocker/',)),('Full',('App/BundledMetadata/','App/BundledImages/'))]:
            for member in seed.infolist():
                if member.filename.startswith(prefixes):
                    seed.extract(member,bundle)
            if kind=='Full':
                assert len(list((bundle/'App/BundledMetadata').rglob('*.hutaobin')))==15
                assert (bundle/'App/BundledImages/manifest.json').is_file()
            path = output/base.format(tag,kind)
            subprocess.run(['7z','a','-tzip','-mx=5',str(path),'.'],cwd=bundle,stdout=subprocess.DEVNULL,check=True)
            assert path.stat().st_size < 2**31
            with zipfile.ZipFile(path) as check:
                assert check.testzip() is None and check.read(cmd)==(output/cmd).read_bytes()
                assert check.read('portable-version.txt')==version.encode()
                # Never ship the legacy runtime in either archive. The existing
                # standalone component and its license must match the pinned release.
                from pathlib import PurePosixPath
                for entry in check.namelist():
                    leaf = PurePosixPath(entry).name.lower()
                    assert not leaf.endswith('fulltrust.exe')
                    assert not ('unlockerisland_' in leaf and leaf.endswith('.dll'))
                    assert 'snap.contentdelivery' not in entry.lower().split('/')
                for part in ('Snap.Hutao.FpsUnlocker.exe','UnlockerStub.dll','LICENSE-genshin-fps-unlock.txt'):
                    name_in_zip = 'App/FpsUnlocker/' + part
                    assert check.read(name_in_zip) == seed.read(name_in_zip)
                assert check.read(exe)==(bundle/exe).read_bytes()
                assert ('App/BundledImages/manifest.json' in check.namelist())==(kind=='Full')
                assert not any('Snap.Hutao.Data/' in s or '.sentry-native/' in s for s in check.namelist())
                print(f'::notice::{kind}: {len(check.filelist)} entries validated')
    for file in ('App/Snap.Hutao.Remastered.exe', 'App/resources.pri', exe, cmd):
        print(f'::notice::Package SHA256 {file} {sha(bundle / file)}')
    sums = ''.join(sha(p)+'  '+p.name+'\r\n' for p in sorted(output.iterdir()))
    (output/'SHA256SUMS.txt').write_bytes(sums.encode())

def upload():
    # Never replace a tag or attach files to a previously published release.
    api = 'repos/' + repo + '/releases'
    files = list(output.iterdir())
    assert len(files) == 4 and tag == 'v' + version
    payload = dict(tag_name=tag, target_commitish=os.environ['GITHUB_SHA'],
                   name=os.environ['DISPLAY_TITLE'] + ' ' + tag, draft=True, make_latest='false')
    args = ['gh','api',api]
    upload_args = []
    if previous := os.environ.get('REPLACE_BUILD'):
        # Only replace our own unpublished failed candidate, pinned to its source and complete asset list.
        draft_id, expected = previous.split(':')
        assert draft_id.isdecimal() and re.fullmatch('[a-f0-9]{40}',expected)
        endpoint = api + '/' + draft_id
        prior = json.loads(subprocess.check_output(['gh','api',endpoint]))
        assert prior['draft'] and prior['tag_name'] == tag and prior['target_commitish'] == expected
        assert prior['name'] == payload['name'] and not prior['body']
        assert {a['name'] for a in prior['assets']} == {p.name for p in files}
        args = ['gh','api',endpoint,'-X','PATCH']
        upload_args = ['--clobber']
    draft = json.loads(subprocess.check_output([*args,'--input','-'],input=json.dumps(payload).encode()))
    assert draft['draft'] and draft['tag_name']==tag and draft['target_commitish']==payload['target_commitish']
    assert upload_args or not draft['assets']
    subprocess.run(['gh','release','upload',tag,'-R',repo,*upload_args,*map(str,files)],check=True)
    check = json.loads(subprocess.check_output(['gh','api',api+'/'+str(draft['id'])]))
    assert check['draft'] and check['target_commitish']==payload['target_commitish']
    assert {a['name']:a['digest'] for a in check['assets']}=={p.name:'sha256:'+sha(p) for p in files}

if __name__ == '__main__':
    try:
        {fn.__name__:fn for fn in (prepare,tests,tools,native,validate,launcher_files,pack,upload)}[sys.argv[1]]()
    except Exception as error:
        import traceback
        print('::error::',sys.argv[1],type(error).__name__,[x.lineno for x in traceback.extract_tb(error.__traceback__) if x.filename.endswith('build.py')])
        sys.exit(1)
