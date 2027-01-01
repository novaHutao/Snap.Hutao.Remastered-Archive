"""Check the installed WinUI resources, including on non-interactive workers."""
from pathlib import Path
import re
import struct
import sys

def xbf_nodes(pri, marker):
    name = marker.encode("utf-16le")
    assert pri.count(name) == 1
    start = pri.rindex(b"XBF\0", 0, pri.index(name))
    metadata, size = struct.unpack_from("<II", pri, start + 4)
    offset = start + 12 + metadata
    assert start < pri.index(name) < offset and offset + size <= len(pri)
    return pri[offset:offset+size]

def count_limits(data, high, low):
    # In the pinned XBF layout Maximum and Minimum are adjacent SetValueConstant
    # instructions. The two-byte property indices vary across resource builds.
    def constant(f):
        return b"\x1a..\x03" + re.escape(struct.pack("<f", f))
    return len(re.findall(constant(high) + constant(low), data, re.S))

def verify(pri):
    from md3 import ROUTES
    from md3_layouts import DOCKS, PANES
    for marker in ["Md3Launch", "EditionBanner", "Md3PrimaryAction", "Md3WallpaperSource", "Md3AddNote", "Md3Dialog",
                   *(f"Md3{page}Dock" for page in DOCKS), *(f"Md3{page}Panes" for page in PANES), *(f"Md3{page}Header" for page in ROUTES)]:
        assert marker.encode("utf-16le") in pri, f"Missing MD3 control {marker}"
    print("::notice::Verified compiled MD3 Home, route strip in every workspace and launch action")
    for marker in ("EditionBanner", "HomeNoticeLink", "DismissHomeNotice", "HomeGamePathPrompt", "HomeActivityCalendar", "HomeDashboard", "HomeBirthdayCalendar", "HomeBirthdayName", "HomeRedeemCodes",
                   "HomeGreeting", "GameAnnouncementPivot", "GameAnnouncementCard", "HomeEventsTab", "HomeGameNewsTab",
                   "HomeMiliastraTab", "HomeSignInStatus", "HomeSignInSummary", "HomeSignInGuest", "HomeSignInRetry",
                   "WikiAvatarPairings", "WikiWeaponPairings", "ViewPageSettingHomeAnnouncementRegionHeader",
                   "CommunityStatisticsSummary", "CommunityOrderUsage", "CommunityCharacters", "CommunityTeams",
                   "CommunitySwitchPeriod", "CommunityRefreshStatistics", "CommunityCharacterFilter",
                   "AbyssStatisticsSummary", "AbyssSwitchPeriod", "AbyssRefreshStatistics", "AbyssOverview",
                   "AbyssUsage", "AbyssAppearance", "AbyssTeams", "AbyssOwnership", "TheaterStatisticsSummary", "TheaterCharacterCount",
                   "GuestWishStatisticsTab", "WishTallySummary", "WishTallyPulls", "WishSwitchPeriod",
                   "WishStatisticsSummary", "LegacyCloudStatus", "PortableCheckUpdate", "WikiAvatarAbyss", "WikiWeaponAbyss"):
        assert marker.encode("utf-16le") in pri, f"Missing installed control {marker}"
    for marker in ("HutaoAnnouncementControl", "HutaoAnnouncementTemplate"):
        assert marker.encode("utf-16le") not in pri, f"Obsolete tool notice {marker}"
    print("::notice::Compiled public statistics, legacy status, wiki sample labels and period controls verified.")
    print("::notice::Compiled welcome, game tabs, calendar, check-in and wiki controls verified without temporary tool notices.")
    for marker, old, label in (
        ("TargetFpsTeachingTip", 2000, "foreground and background NumberBox inputs"),
        ("FrameRateStringConverter", 160, "both overlay sliders"),
    ):
        data = xbf_nodes(pri, marker)
        if count_limits(data, 240, 10) != 2 or count_limits(data, old, 1):
            raise ValueError(f"Wrong limits on {label}")
        print(f"::notice::Installed XAML has 10-240 FPS limits on {label}")
    for caption in ("FrameRateTab", "IndependentFpsSwitch", "BackgroundFpsSwitch", "ForegroundFpsTarget", "BackgroundFpsTarget", "LegacyMasterSwitch", "LegacyFovSwitch", "genshin-fps-unlock v3.6.1"):
        assert caption.encode("utf-16le") in pri
    print("::notice::Compiled independent FPS tab, background controls, separate legacy master and FOV found")
    assert "10–1000 FPS".encode("utf-16le") not in pri

if __name__ == "__main__":
    verify(Path(sys.argv[1]).read_bytes())
