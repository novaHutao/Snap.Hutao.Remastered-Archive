"""Apply the MD3 layout after the portable feature overlays have finished."""
import re
import shutil
from md3_layouts import layout, surfaces
from pathlib import Path
from xml.etree import ElementTree as ET

PUBLIC = Path(__file__).resolve().parents[2] / 'src/Snap.Hutao.Remastered/Snap.Hutao.Remastered'
# Related destinations remain visible even when the main rail is collapsed.
ROUTES = {
    'LaunchGame': ('DailyNote', 'Setting'),
    'DailyNote': ('LaunchGame', 'Cultivation'),
    'GachaLog': ('AvatarProperty', 'WikiWeapon'),
    'Achievement': ('DailyNote', 'SpiralAbyssRecord'),
    'AvatarProperty': ('WikiAvatar', 'Cultivation'),
    'Cultivation': ('Backpack', 'WikiAvatar'),
    'Backpack': ('Cultivation', 'WikiWeapon'),
    'SpiralAbyssRecord': ('RoleCombat', 'HardChallenge'),
    'RoleCombat': ('SpiralAbyssRecord', 'HardChallenge'),
    'HardChallenge': ('SpiralAbyssRecord', 'RoleCombat'),
    'WikiAvatar': ('WikiWeapon', 'WikiMonster'),
    'WikiWeapon': ('WikiAvatar', 'WikiMonster'),
    'WikiMonster': ('WikiAvatar', 'WikiWeapon'),
    'Plugin': ('Setting', 'Feedback'),
    'PluginHost': ('Plugin', 'Setting'),
    'PluginSetting': ('Plugin', 'Feedback'),
    'HutaoPassport': ('Setting', 'Feedback'),
    'Feedback': ('Setting', 'Announcement'),
    'Setting': ('Feedback', 'Announcement'),
    'Test': ('Setting', 'Announcement'),
}


def caption(page):
    name = {'SpiralAbyssRecord':'SpiralAbyss', 'PluginHost':'Plugin',
            'PluginSetting':'Plugin', 'Test':'Tool'}.get(page, page)
    return '{shuxm:ResourceString Name=View' + name + 'Header}'


def workspace(page, text):
    if page == 'LaunchGame':
        # Keep the launch action in reach while scrolling through long option pages.
        start = text.index('        <Pivot Style="{ThemeResource CardPivotStyle}">')
        end = text.index('            </Pivot.RightHeader>', start) + len('            </Pivot.RightHeader>')
        actions = text[text.index('                <StackPanel',start):text.index('            </Pivot.RightHeader>',start)]
        actions = actions.replace('DefaultLabelPosition="Right"', 'DefaultLabelPosition="Collapsed"')
        actions = actions.replace('CornerRadius="{ThemeResource ControlCornerRadius}"', 'CornerRadius="24"')
        text = text[:start] + '''        <Grid>
            <Grid.RowDefinitions>
                <RowDefinition Height="*"/>
                <RowDefinition Height="Auto"/>
            </Grid.RowDefinitions>
            <Border Grid.Row="1" Padding="8,4" CornerRadius="24" Margin="16,4,16,12" Background="{ThemeResource Md3Surface}">
''' + actions + '''            </Border>
            <Pivot Style="{ThemeResource CardPivotStyle}">''' + text[end:]
        text = text.replace('        </Pivot>\n    </shuxc:StandardView>', '            </Pivot>\n        </Grid>\n    </shuxc:StandardView>')
    if page == 'Setting':
        # On compact windows, put Appearance above the large About and startup panels.
        a = text.index('                    <!--  关于  -->')
        b = text.index('                    <!--  外观  -->', a)
        c = text.index('                    <!--  服务器域名  -->', b)
        assert 'ScrollViewerTopPanel' in text[a:b] and 'DataContext.Appearance' in text[b:c]
        text = text[:a] + text[b:c] + text[a:b] + text[c:]
        # Keep wallpaper & theme within easy reach at the top of Appearance.
        start = text.index('                                <cwc:SettingsCard', a)
        mode = text.rindex('                                <cwc:SettingsCard', start, text.index('Name=ViewPageSettingThemeHeader}', start))
        after = text.index('                                <cwc:SettingsCard', mode + 1)
        picture = text.rindex('                                <cwc:SettingsExpander', after, text.index('Name=ViewPageSettingBackgroundImageHeader}', after))
        end = text.index('</cwc:SettingsExpander>', picture) + len('</cwc:SettingsExpander>\n')
        text = text[:start] + text[mode:after] + text[picture:end] + text[start:mode] + text[after:picture] + text[end:]
        text = text.replace('SelectedItem="{x:Bind DataContext.Appearance.SelectedBackgroundImageType,',
                            'AutomationProperties.AutomationId="Md3WallpaperSource" SelectedItem="{x:Bind DataContext.Appearance.SelectedBackgroundImageType,')
        text = text.replace('Width="400"', 'Width="360"').replace('Padding="48,28,48,28" ColumnSpacing="48"', 'Padding="24" ColumnSpacing="24"')
    if page.startswith('Wiki') or page in ('AvatarProperty', 'Cultivation'):
        text = text.replace(' Width="600"', ' Width="420"').replace('ColumnSpacing="4"', 'ColumnSpacing="8"')
    if page in ('Achievement', 'Backpack', 'Cultivation', 'AvatarProperty', 'GachaLog'):
        text = text.replace('MinWidth="480"', 'MinWidth="400"')
    if page in ('DailyNote', 'SpiralAbyssRecord', 'RoleCombat', 'HardChallenge'):
        text = text.replace('ColumnSpacing="8"', 'ColumnSpacing="12"').replace('RowSpacing="8"', 'RowSpacing="12"')
    if page in ('Plugin', 'PluginSetting', 'HutaoPassport', 'Feedback'):
        text = text.replace('Spacing="4"', 'Spacing="8"')
    text = layout(page, text)
    # The existing root retains its name, deferred content, visual states and bindings.
    root = list(re.finditer(r'^    <(?:Grid|shuxc:StandardView|ScrollViewer|Border)(?=[ >\n])', text, re.M))
    assert len(root) == 1, page
    start = root[0].start()
    end = text.rindex('</shuxc:ScopedPage>')
    controls = ''
    for column, target in enumerate(ROUTES[page],1):
        controls += f'''            <Button Grid.Column="{column}" Style="{{StaticResource Md3Action}}" Tag="{target}"
                    AutomationProperties.AutomationId="Related{target}" Click="OnMd3Navigate"
                    ToolTipService.ToolTip="{caption(target)}" AutomationProperties.Name="{caption(target)}">
                <TextBlock Text="{caption(target)}" MaxWidth="138" TextTrimming="CharacterEllipsis"/>
            </Button>
'''
    header = f'''        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
        </Grid.RowDefinitions>
        <Grid Margin="16,8,16,4" Padding="20,8,8,8" CornerRadius="28" ColumnSpacing="8"
              Background="{{ThemeResource Md3Surface}}" AutomationProperties.AutomationId="Md3{page}Header">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*"/>
                <ColumnDefinition Width="Auto"/>
                <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            <TextBlock VerticalAlignment="Center" FontSize="22" FontWeight="SemiBold"
                       Foreground="{{ThemeResource Md3Ink}}" Text="{caption(page)}" TextTrimming="CharacterEllipsis"/>
{controls}        </Grid>
'''
    if page == 'Setting':
        # WinUI realizes state triggers on the first visual child of the Page.
        # A wrapper would leave the compiled x:Bind target of ControlSizeTrigger
        # unconnected during Loading, even though the XAML compiles.
        grid = '    <Grid x:Name="SettingPageGrid">\n'
        assert text[start:].startswith(grid)
        body = text[start + len(grid):]
        body = body.replace('<ScrollViewer x:Name="RootScrollViewer"', '<ScrollViewer Grid.Row="1" x:Name="RootScrollViewer"')
        body = body.replace('<dev:GotoTop\n', '<dev:GotoTop Grid.Row="1"\n')
        output = text[:start] + grid + header + body
        root = ET.fromstring(output).find('{*}Grid')
        assert root is not None and root.find('{*}VisualStateManager.VisualStateGroups') is not None
        assert root.find('{*}ScrollViewer').get('Grid.Row') == root.find('{*}GotoTop').get('Grid.Row') == '1'
        assert output.index('Md3WallpaperSource') < output.index('x:Name="ScrollViewerTopPanel"')
        return output
    return text[:start] + '    <Grid>\n' + header + '''        <Grid Grid.Row="1">
''' + text[start:end] + '''        </Grid>
    </Grid>
''' + text[end:]


def apply(app):
    for name in ['App.xaml','UI/Xaml/Control/Panel/UniformPanel.cs','UI/Xaml/View/MainView.xaml','UI/Xaml/Control/ScopedPage.Md3.cs',
                 'Service/BackgroundImage/BackgroundImageService.cs','ViewModel/DailyNote/DailyNoteViewModel.cs',
                 *['UI/Xaml/Control/Theme/'+key+'.xaml' for key in ('Md3','CornerRadius','SettingsStyle','PivotOverride','Card')]]:
        shutil.copyfile(PUBLIC/name,app/name)
    # The portable snapshot uses LoadedDependentBehavior instead of BehaviorBase.
    # Preserve its load/unload lifecycle and only transplant the opacity expression.
    behavior = Path('UI/Xaml/Behavior/ServiceRecipientBackgroundImagePresenterBehavior.cs')
    pattern = r'double targetOpacity = backgroundImage is null[^;]+;'
    expression = re.search(pattern, (PUBLIC/behavior).read_text(encoding='utf-8'))[0]
    source = (app/behavior).read_text(encoding='utf-8')
    adjusted, count = re.subn(pattern, expression, source)
    assert count == 1 and 'LoadedDependentBehavior<Image>' in adjusted
    (app/behavior).write_text(adjusted, encoding='utf-8')
    for path in (app/'Resource/Localization').glob('SH.*resx'):
        text = path.read_text(encoding='utf-8')
        def brand(match):
            label = 'Snap.Hutao.Remastered-Archive'
            if 'Dev' in match[1]:
                label += ' Dev'
            if 'AndVersion' in match[1]:
                label += ' {0}'
            if 'Elevated' in match[1]:
                label += ' [管理员]' if path.name in ('SH.resx','SH.zh-Hant.resx') else ' [Admin]'
            return match[1]+label+match[2]
        text = re.sub(r'(<data name="App(?:Elevated)?(?:Dev)?Name(?:AndVersion)?"[^>]*>\s*<value>).*?(</value>)',brand,text)
        path.write_text(text, encoding='utf-8')
        ET.parse(path)
    surfaces(app/'UI/Xaml/View')
    pages = app/'UI/Xaml/View/Page'
    assert {p.stem[:-4] for p in pages.glob('*Page.xaml')} == set(ROUTES) | {'Announcement'}
    for name in ROUTES:
        path = pages/(name+'Page.xaml')
        text = workspace(name,path.read_text(encoding='utf-8'))
        path.write_text(text, encoding='utf-8')
    for path in (app/'UI/Xaml').rglob('*.xaml'):
        ET.parse(path)
    for destination in {p for links in ROUTES.values() for p in links}:
        assert f'"{destination}" =>' in (app/'UI/Xaml/Control/ScopedPage.Md3.cs').read_text()
    print('::notice::MD3 Home, 20 workspaces, localized resources and all related destinations checked')
