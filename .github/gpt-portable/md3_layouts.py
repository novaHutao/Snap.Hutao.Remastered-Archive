"""Content layouts for the pinned WinUI pages. Keep all view-model bindings intact."""
from collections import Counter
import re
from xml.etree import ElementTree as ET


# Minimum, maximum and proportional widths for a list next to its detail pane.
PANES = {
    'WikiAvatar': (188, 280, 26), 'WikiWeapon': (188, 280, 26),
    'WikiMonster': (216, 336, 30), 'AvatarProperty': (194, 288, 26),
    'Achievement': (240, 336, 31), 'GachaLog': (300, 440, 39),
    'SpiralAbyssRecord': (220, 308, 27), 'RoleCombat': (220, 308, 27),
    'HardChallenge': (220, 308, 27), 'Feedback': (304, 420, 36),
}
DOCKS = ('Backpack', 'GachaLog', 'Cultivation', 'SpiralAbyssRecord', 'RoleCombat', 'HardChallenge')


def pane_layout(page, text):
    """Replace fixed, always-open inline SplitViews with proportional list/detail grids."""
    match = re.search(r'<SplitView\s+([^>]+)>\s*<SplitView.Pane>(.*?)</SplitView.Pane>\s*(.*?)\s*</SplitView>', text, re.S)
    assert match and text.count('<SplitView\n') == 1 and 'DisplayMode="Inline"' in match[1]
    assert 'IsPaneOpen="True"' in match[1] and 'x:Bind' not in match[1] and 'x:Name' not in match[1]
    minimum, maximum, percent = PANES[page]
    pane = f'<ColumnDefinition Width="{percent}*" MinWidth="{minimum}" MaxWidth="{maximum}"/>'
    content = f'<ColumnDefinition Width="{100 - percent}*"/>'
    # Feedback has its help panel on the trailing edge.
    trailing = 'PanePlacement="Right"' in match[1]
    detail = match[3].removeprefix('<SplitView.Content>').removesuffix('</SplitView.Content>')
    layout = f'''<Grid Padding="8" ColumnSpacing="12" AutomationProperties.AutomationId="Md3{page}Panes">
        <Grid.ColumnDefinitions>
            {content if trailing else pane}
            {pane if trailing else content}
        </Grid.ColumnDefinitions>
        <Border Grid.Column="{int(trailing)}" CornerRadius="16" Background="{{ThemeResource Md3Layer}}">
{match[2]}
        </Border>
        <Grid Grid.Column="{int(not trailing)}" CornerRadius="16" Background="{{ThemeResource Md3Surface}}">
{detail}
        </Grid>
    </Grid>'''
    return text[:match.start()] + layout + text[match.end():]


def command_dock(page, text):
    """Give the outer pivot its full width. Nested filters remain with their tab."""
    commands = re.search(r'<Pivot.RightHeader>\s*(<CommandBar\b.*?</CommandBar>)\s*</Pivot.RightHeader>', text, re.S)
    assert commands, page
    start = list(re.finditer(r'<Pivot\s', text[:commands.start()]))[-1].start()
    depth = 1
    for token in re.finditer(r'</?Pivot(?=[\s>])[^>]*>', text[commands.end():]):
        depth += -1 if token[0].startswith('</') else 1
        if depth == 0:
            end = commands.end() + token.end()
            break
    else:
        raise ValueError(page)
    pivot = text[start:commands.start()] + text[commands.end():end]
    row = ''
    if page == 'Backpack':
        assert 'Grid.Row="1"' in pivot[:120]
        row = ' Grid.Row="1"'
        pivot = pivot.replace('Grid.Row="1"', '', 1).replace('Margin="0,-24"', '', 1)
    dock = f'''<Grid{row}>
        <Grid.RowDefinitions>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>
        {pivot}
        <Border Grid.Row="1" Margin="16,0,16,12" Padding="8,4" CornerRadius="24"
                Background="{{ThemeResource Md3Layer}}" AutomationProperties.AutomationId="Md3{page}Dock">
            {commands[1]}
        </Border>
    </Grid>'''
    return text[:start] + dock + text[end:]


def notes(text):
    # Keep all six actions reachable in the footer. Provide a direct way to get started.
    start = text.index('    <Grid x:Name="ViewContent">')
    toolbar = text.index('        <Border Margin="16,16,16,0"', start)
    scroll = text.index('        <ScrollView Grid.Row="1">', toolbar)
    end = text.index('        </ScrollView>', scroll) + len('        </ScrollView>')
    top = text[start:toolbar].replace('<RowDefinition Height="auto"/>\n            <RowDefinition/>',
                                    '<RowDefinition Height="*"/>\n            <RowDefinition Height="Auto"/>')
    assert 'Height="*"' in top
    actions = text[toolbar:scroll].replace('Margin="16,16,16,0"', 'Grid.Row="1" Margin="16,0,16,12"', 1)
    content = text[scroll:end].replace('<ScrollView Grid.Row="1">', '<ScrollView>', 1)
    add = '''
        <Border HorizontalAlignment="Center" VerticalAlignment="Center" Margin="16"
                Padding="36,28" CornerRadius="28" Background="{ThemeResource Md3Surface}"
                Visibility="{x:Bind ViewModel.DailyNoteEntries.Count, FallbackValue=Collapsed, Converter={StaticResource Int32ToVisibilityRevertConverter}, Mode=OneWay}">
            <StackPanel Spacing="16">
                <Image Width="80" Height="80" Source="ms-appx:///Resource/Navigation/DailyNote.png"/>
                <TextBlock Text="{shuxm:ResourceString Name=ViewDailyNoteHeader}" HorizontalAlignment="Center"
                           FontSize="22" Foreground="{ThemeResource Md3Ink}"/>
                <Button Style="{StaticResource Md3PrimaryAction}" HorizontalAlignment="Center"
                        AutomationProperties.AutomationId="Md3AddNote"
                        Command="{x:Bind ViewModel.TrackCurrentUserAndUidCommand, Mode=OneWay}"
                        Content="{shuxm:ResourceString Name=ViewPageDailyNoteAddEntry}"/>
            </StackPanel>
        </Border>
'''
    return text[:start] + top + content + add + actions + text[end:]


def launcher(text):
    # Both status text and action overflow must yield space to the primary button.
    start = text.index('                <StackPanel', text.index('<Border Grid.Row="1" Padding="8,4"'))
    commands = text.index('                    <CommandBar ', start)
    end = text.index('                </StackPanel>\n            </Border>', commands)
    bar = text[commands:end].replace('<dev:FillButton\n', '<dev:FillButton Grid.Column="1" MinHeight="44"\n', 1)
    assert 'Grid.Column="1" MinHeight="44"' in bar
    text = text[:start] + '''                <Grid ColumnSpacing="8">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*"/>
                        <ColumnDefinition Width="Auto"/>
                    </Grid.ColumnDefinitions>
''' + bar + '                </Grid>' + text[end + len('                </StackPanel>'):]
    text = text.replace('Margin="128,0"\n                Padding="16"',
                        'MaxWidth="720" Margin="16" CornerRadius="28"\n                Padding="24"')
    assert 'MaxWidth="720" Margin="16"' in text
    # With no saved paths, explaining how to switch between them is misleading.
    text = text.replace('Text="{shuxm:ResourceString Name=ViewPageLaunchGameSelectGamePathHint}"',
        '''Visibility="{x:Bind DataContext.LaunchOptions.GamePathEntries.Value.Length, Converter={StaticResource Int32ToVisibilityConverter}, Mode=OneWay}"
                        Text="{shuxm:ResourceString Name=ViewPageLaunchGameSelectGamePathHint}"''')
    a = text.index('<shuxc:StandardView.EmptyContent>')
    b = text.index('</shuxc:StandardView.EmptyContent>', a)
    setup = text[a:b].replace('Foreground="{ThemeResource SystemErrorTextColor}"',
                               'Foreground="{ThemeResource Md3Primary}" TextWrapping="Wrap"')
    setup = setup.replace('Text="{shuxm:ResourceString Name=ViewPageLaunchGameSelectGamePath}"',
                          'Padding="0,0,0,12" Text="{shuxm:ResourceString Name=ViewPageLaunchGameSelectGamePath}"')
    text = text[:a] + setup + text[b:]
    return text


def backpack_filter(text):
    # Use the remaining width of the star column after the sort action is measured.
    start = text.index('<shuxca:AutoSuggestTokenBox', text.index('<!--  Filter bar  -->'))
    end = text.index('AvailableTokens=', start)
    assert 'Width="800"' in text[start:end]
    return text[:start] + """<shuxca:AutoSuggestTokenBox
                            Height="44"
                            Margin="6,-2,6,6"
                            HorizontalAlignment="Stretch"
                            AutomationProperties.AutomationId="Md3BackpackFilter"
                            """ + text[end:]


def weapon_captions(text):
    # Make the two ascension states readable beside the weapon preview.
    for state in ('Before', 'After'):
        label = '{shuxm:ResourceString Name=ViewPageWiKiWeapon'+state+'AscensionTitle}'
        i = text.index(label)
        a, b = text.rindex('<TextBlock', 0, i), text.index('/>', i) + 2
        assert 'MaxWidth="80"' in text[a:b]
        text = text[:a] + f"""<TextBlock MaxWidth="80" FontSize="12" TextAlignment="Center"
                                                                                 Text="{label}" ToolTipService.ToolTip="{label}"
                                                                                 MaxLines="2" TextTrimming="CharacterEllipsis"
                                                                                 TextWrapping="Wrap"/>""" + text[b:]
    return text


def wiki(text):
    # A dedicated icon column keeps long localized names out of item artwork.
    icon = '<shuxc:ItemIcon\n                            Width="40"'
    i = text.index(icon)
    a = text.rindex('            <Grid>', 0, i)
    b = text.index('            </Grid>', i) + len('            </Grid>')
    assert text[a:b].count('<shuxcc:HorizontalCard>') == 1 and 'Text="{x:Bind Name, Mode=OneWay}"' in text[a:b]
    material = """            <Grid ColumnSpacing="8" Padding="4,4,8,4" MinHeight="48" CornerRadius="14"
                  Background="{ThemeResource Md3Layer}" ToolTipService.ToolTip="{x:Bind Name, Mode=OneWay}">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="40"/>
                    <ColumnDefinition Width="*"/>
                </Grid.ColumnDefinitions>
                <shuxc:ItemIcon Width="40" Height="40"
                    Icon="{x:Bind Icon, Converter={StaticResource ItemIconConverter}, Mode=OneWay}"
                    Quality="{x:Bind RankLevel, Mode=OneWay}"/>
                <TextBlock Grid.Column="1" VerticalAlignment="Center" FontSize="13"
                    MaxLines="2" TextWrapping="Wrap" TextTrimming="CharacterEllipsis"
                    Text="{x:Bind Name, Mode=OneWay}"/>
            </Grid>"""
    text = text[:a] + material + text[b:]
    label = """                    Margin="12,0,0,0"
                    VerticalAlignment="Center"
                    Text="{x:Bind Name, Mode=OneWay}"/>"""
    assert label in text
    return text.replace(label, """                    Margin="2,0,8,0" MaxLines="2" TextWrapping="Wrap" TextTrimming="CharacterEllipsis"
                    ToolTipService.ToolTip="{x:Bind Name, Mode=OneWay}" VerticalAlignment="Center"
                    Text="{x:Bind Name, Mode=OneWay}"/>""", 1)


def first_run(text):
    # Keep the call to action and the illustration visible together at laptop heights.
    def adjust(match):
        card = match[0]
        if 'MinWidth="400"' not in card:
            return card
        card = card.replace('MinWidth="400"', 'MinWidth="380" MaxWidth="680" CornerRadius="28"')
        card = card.replace('Padding="16"', 'Padding="24"', 1)
        card = card.replace('Width="120"', 'Width="88"').replace('Height="120"', 'Height="88"')
        card = card.replace('Margin="0,24,0,0"', 'Margin="0,16,0,0"')
        card = card.replace('Style="{StaticResource SubtitleTextBlockStyle}"',
                            'TextAlignment="Center" TextWrapping="Wrap" Style="{StaticResource SubtitleTextBlockStyle}"')
        if 'AddArchiveCommand' in card:
            card = card.replace('<wl:LiquidGlassButton\n', '<wl:LiquidGlassButton Style="{StaticResource Md3PrimaryAction}"\n', 1)
        return card
    return re.sub(r'<shuxc:StandardView.EmptyContent>.*?</shuxc:StandardView.EmptyContent>', adjust, text, flags=re.S)


def plugins(text):
    # Keep plugin navigation above settings. Install/refresh actions follow the list.
    start = text.index('<Grid Margin="16">', text.index('<Grid x:Name="Root"'))
    end = text.index('<Border Grid.Row="2" cw:Effects.Shadow=', start)
    area = text[start:end]
    area = area.replace('Padding="16"', 'Padding="12"', 1)
    if 'DataContext.InstallPluginCommand' in area:
        area = area.replace('Style="{StaticResource AccentButtonStyle}"', 'Style="{StaticResource Md3PrimaryAction}"')
        area = area.replace('<RowDefinition Height="Auto"/>\n                    <RowDefinition Height="*"/>',
                            '<RowDefinition Height="*"/>\n                    <RowDefinition Height="Auto"/>')
        area = area.replace('Grid.Row="0"', 'Grid.Row="2"', 1).replace('Margin="0,0,0,16"', 'Margin="0,12,0,0"', 1)
        area = area.replace('Grid.Row="1"', 'Grid.Row="0"', 1)
        assert '<RowDefinition Height="*"/>\n                    <RowDefinition Height="Auto"/>' in area
        text = text[:end] + text[end:].replace('Grid.Row="2"', 'Grid.Row="1"', 1)
    return text[:start] + area + text[end:]


def layout(page, text):
    old = text
    if page == 'Backpack':
        text = backpack_filter(text)
    if page == 'WikiWeapon':
        text = weapon_captions(text)
    if page.startswith('Wiki'):
        text = wiki(text)
    if page in DOCKS:
        text = command_dock(page, text)
    if page in PANES:
        text = pane_layout(page, text)
    if page in ('Achievement', 'AvatarProperty', 'Backpack', 'Cultivation', 'GachaLog'):
        text = first_run(text)
    if page == 'DailyNote':
        text = notes(text)
    if page == 'LaunchGame':
        text = launcher(text)
    if page in ('Plugin', 'PluginSetting'):
        text = plugins(text)
    if page == 'HutaoPassport':
        text = text.replace('<ScrollViewer>\n        <Border Margin="16" Padding="20" VerticalAlignment="Top"',
            '''<ScrollViewer VerticalContentAlignment="Center">
        <Border Margin="24" MaxWidth="680" Padding="28" CornerRadius="28" VerticalAlignment="Center"''')
        text = text.replace('<StackPanel HorizontalAlignment="Left" Spacing="12">',
            '''<StackPanel Spacing="16">
                <Image HorizontalAlignment="Left" Width="56" Height="56" Source="ms-appx:///Resource/Navigation/Passport.png"/>''')
        text = text.replace('MaxWidth="760"', 'MaxWidth="624"')
    if page in ('Setting', 'LaunchGame', 'Cultivation', 'GachaLog', 'AvatarProperty'):
        # Preserve explicit shapes inside expanding groups.
        text = re.sub(r'<cwc:SettingsCard(?=\s)(?![^>]*\bCornerRadius=)',
                      '<cwc:SettingsCard CornerRadius="14"', text)
    # Enforce the original commands, event handlers and compiled binding paths
    # while allowing new affordances to reference the same commands.
    def bindings(source):
        return Counter(value for node in ET.fromstring(source).iter() for key, value in node.attrib.items()
                       if '{x:Bind' in value or key in ('Command', 'Click', 'SelectionChanged', 'Tapped', 'NavigateUri'))
    assert not (bindings(old) - bindings(text)), page
    return text

def surfaces(view):
    # Leave any local button styles (e.g. countdown confirmations) higher priority.
    dialogs = list((view/'Dialog').glob('*.xaml'))
    assert len(dialogs) == 40
    for path in dialogs:
        source = path.read_text(encoding='utf-8')
        pattern = 'Style="{StaticResource DefaultContentDialogStyle}"'
        assert source.count(pattern) == 1
        path.write_text(source.replace(pattern, 'Style="{StaticResource Md3Dialog}"'), encoding='utf-8')
    edits = {
        'GuideView': [
            ('MaterialBackground.NativeBrush="{ThemeResource CardBackgroundFillColorSecondaryBrush}"',
             'MaterialBackground.NativeBrush="{ThemeResource Md3Base}"'),
            ('MaxWidth="480"', 'MaxWidth="420"'),
            ('Opacity="0.20"', 'Opacity="0.14"'),
            ('EffectFontSize="36"', 'EffectFontSize="32"'),
            ('CornerRadius="8"', 'CornerRadius="16"'),
        ],
        'UserView': [
            ('<Grid Grid.Column="1" Width="280">', '<Grid Grid.Column="1" Width="304" Padding="8" Background="{ThemeResource Md3Surface}">'),
            ('Padding="0,2"', 'Padding="6,4"'),
            ('NativeBrush="{ThemeResource CardBackgroundFillColorDefaultBrush}"', 'NativeBrush="{ThemeResource Md3Layer}"'),
            ('Margin="10,6,0,6"', 'Margin="12,8,0,8"'),
        ],
        'InfoBarView': [
            ('Background="{ThemeResource SystemControlAcrylicElementBrush}"', 'Background="{ThemeResource Md3Layer}"'),
            ('CornerRadius="{ThemeResource ControlCornerRadius}"', 'CornerRadius="24"'),
            ('Margin="16"\n            HorizontalAlignment="Right"', 'Margin="16,16,24,88"\n            HorizontalAlignment="Right"'),
            ('<Border Padding="16" Style="{ThemeResource AcrylicBorderCardStyle}">', '<Border Padding="20" CornerRadius="24" Style="{ThemeResource AcrylicBorderCardStyle}">'),
        ],
        'OverlayView': [
            ('Background="{ThemeResource SolidBackgroundFillColorBaseBrush}"', 'Background="{ThemeResource Md3Layer}"'),
            ('CornerRadius="{ThemeResource OverlayCornerRadius}"', 'CornerRadius="20"'),
        ],
        'Page/PluginHostPage': [
            ('    <Grid>\n        <ContentControl', '    <Grid Margin="16" Padding="12" CornerRadius="24" Background="{ThemeResource Md3Surface}">\n        <ContentControl'),
        ],
    }
    for name, replacements in edits.items():
        path = view/(name+'.xaml')
        text = path.read_text(encoding='utf-8')
        for old, new in replacements:
            assert old in text, (name, old)
            text = text.replace(old, new)
        path.write_text(text, encoding='utf-8')
    print(f'::notice::Applied MD3 surfaces to {len(dialogs)} dialogs, guide, account, notifications and overlay')
