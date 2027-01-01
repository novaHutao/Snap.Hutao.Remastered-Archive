---
name: monochrom-precision-v1
version: 1.0.3
appearance: dark
platform: windows-winui3-desktop
---

## Project overrides

- **Target product**: `Snap.Hutao.Remastered-Archive` (`1.0.3`, Windows x64 Native AOT, WinUI 3 Desktop).
- **Strict IP & brand boundary**: Uses only the monochrome precision-instrument visual design language (glossy black-paint top plate, tactile matte leather body, warm-white engraved typography, rangefinder bright-line framing, engraved ruler ticks, single crimson identity dot). Contains zero third-party camera trademarks, logos, or original reference business assets.
- **Full functional preservation**: Retains 100% of existing Snap.Hutao capabilities, navigation routes, bindings, presets, wallpapers, plugins, local launch, standalone MIT `34736384/genshin-fps-unlock` (`v3.6.1`) FPS driver, and open-source telemetry-free `LOKOP10/FufuLauncher.UnlockerIsland-Lite` injection module.
- **Complete MD3 replacement**: Removes Material Design 3 pill buttons, rounded 20–28px card shadows, dynamic rainbow color seeds, and tonal container blobs across the entire shell, controls, pages, dialogs, and onboarding guide.
- **Desktop dual-appearance support**: Defaults to **Dark Matte Leather** (`ElementTheme.Dark`, `BackdropType.None`) and provides a faithful **Silver-Chrome Light** variant (`ElementTheme.Light`) so Windows theme switching stays coherent and meets WCAG AA >= 4.5:1 contrast.
- **Windows platform typography**: Uses bundled `MiSans` (`Light` headings, `Regular` body — never `SemiBold`+ on headings), Windows `Bahnschrift` / bundled `Cascadia Mono` for narrow/tabular numerals and scale ticks, and wide-tracked (`CharacterSpacing=160`) uppercase technical labels.

# Monochrom Precision Instrument Design System

## 1. Visual Architecture

1. **Chassis Structure**: Every window opens with a glossy black-paint **Top Plate** (`#1A1A1A` -> `#101010` vertical sheen) terminated by a `1px` specular **Chamfer** (`#3A3A38`) and a `1px` pure black **Seam** (`#000000`), cleanly separated from a finely grained matte **Leather Body** (`#0B0B0B` + subtle micro-grain overlay).
2. **Engraved Scales & Hairline Tables**: Prefer `1px` `#262626` hairline rules, engraved tick marks, and tabular numeric readouts over decorative floating cards.
3. **Monochrom Discipline**: Surfaces, chrome, inputs, toggles, and secondary indicators stay strictly achromatic monochrome so primary game artwork / framed focus subjects stand out cleanly.
4. **Rangefinder Bright-Line Frame**: Four crisp `18px` `1px` warm-white (`#ECEBE6` @ 70%) `L`-shaped corner brackets frame each screen's primary subject with a top-left technical index engraving (`№ 01`, `№ 02`, ...).
5. **Single Crimson Identity Dot**: Strictly **one** pure `#E3061A` circular dot per screen on the primary identity anchor (top-plate masthead title). Never used for buttons, badges, pills, or unread counters.
6. **Optical Front-Lens Ring**: Concentric chrome rings (`#EDEDEA` / `#7E7E7A`) surrounding dark glass with subtle anti-reflective optical coating reflection (`#3B2C6B` -> `#1D4A3E`) used strictly as the Passport / Account emblem.

## 2. Color Tokens

### Dark Monochrom (Default)

| Token | Hex | Role |
|---|---|---|
| `MonoLeather` | `#0B0B0B` | Matte leather body canvas (with micro-grain overlay) |
| `MonoPaintHi` | `#1A1A1A` | Top-plate upper black-paint highlight |
| `MonoPaint` | `#101010` | Top-plate lower black paint & navigation side plate |
| `MonoPaintDeep` | `#141414` | Primary flat technical panel / hairline card fill |
| `MonoPaintRaised` | `#1C1C1B` | Nested input / secondary row surface |
| `MonoPaintPopup` | `#1E1E1D` | Flyout, dropdown, and ContentDialog paint body |
| `MonoChamfer` | `#3A3A38` | `1px` top-plate chamfer highlight & active stroke |
| `MonoSeam` | `#000000` | `1px` chassis seam directly below chamfer |
| `MonoRule` | `#262626` | `1px` hairline dividers & card borders |
| `MonoEngrave` | `#ECEBE6` | Primary warm-white engraved ink (never harsh `#FFFFFF`) |
| `MonoEngrave2` | `#9A9A94` | Secondary body / caption ink |
| `MonoEngrave3` | `#5E5E59` | Micro-labels, unselected tabs, scale ticks |
| `MonoChromeHi` | `#EDEDEA` | Chrome rim highlight & focus accent |
| `MonoChromeLo` | `#7E7E7A` | Muted chrome ring & mechanical track border |
| `MonoCoating` | `#3B2C6B` -> `#1D4A3E` | Lens anti-reflective coating (strictly inside circular optical emblem) |
| `MonoRedDot` | `#E3061A` | Single identity dot per screen (never buttons/badges/unread dots) |

### Silver-Chrome Light Variant (`ElementTheme.Light`)

| Token | Hex | Role |
|---|---|---|
| `MonoLeather` | `#F2F1EC` | Warm archival paper / matte light body |
| `MonoPaintHi` / `MonoPaint` | `#EAE8E1` / `#DDDAD1` | Brushed silver-chrome top plate |
| `MonoPaintDeep` | `#F7F6F2` | Primary panel fill |
| `MonoPaintRaised` | `#EAE8E1` | Nested input / secondary fill |
| `MonoPaintPopup` | `#FAF9F6` | Flyout / dialog surface |
| `MonoChamfer` / `MonoSeam` | `#FFFFFF` / `#C5C2B8` | Silver top-plate chamfer & seam |
| `MonoRule` | `#D4D1C8` | `1px` hairline divider |
| `MonoEngrave` / `2` / `3` | `#161614` / `#595954` / `#73726B` | Engraved graphite inks (WCAG AA >= 4.5:1) |
| `MonoRedDot` | `#E3061A` | Single identity dot per screen |

## 3. Typography

- **CJK Headings**: `MiSans`, `FontWeight="Light"` (`32px` Display, `26px` Headline, `20px` Title, `16px` Subtitle). Never `SemiBold`+ on headings.
- **Body**: `MiSans`, `FontWeight="Normal"` (`14px` body, `12px` caption).
- **Numerals & Scales**: `Bahnschrift, Cascadia Mono`, `Light` for large KPIs (`28px–34px`), `Normal` `10px–11px` for tick marks and telemetry; numeric readouts always two contrast steps brighter than surrounding labels.
- **Technical Micro-Labels**: Uppercase Latin / index markers (`№ 01`, `FPS`, `UID`) with `FontSize="10"` and `CharacterSpacing="160"`.

## 4. Geometry & Prohibitions

- **Corner Radius**: Strictly `0px` right-angle corners on buttons, panels, cards, inputs, dialogs, flyouts, infobars, pivots, navigation items, and progress scales. Circular geometry is allowed exclusively on circular optical lenses / avatars and the `7px` masthead identity dot.
- **Shadows**: Disabled (`CompatShadowThemeOpacity = 0`). Spatial hierarchy comes from surface finish contrast (glossy paint vs. matte leather) and `1px` hairline borders.
- **Buttons**: Sharp `0px` right-angle outline buttons (`1px` `#ECEBE6` stroke for primary actions, `1px` `#3A3A38` stroke for secondary actions, transparent/matte fill, `#ECEBE6` ink, optional thin right arrow `->`).
- **Forbidden**: Capsule/pill buttons, rounded card drop shadows, colored tags/chips, solid red buttons, unread red notification dots, decorative gradients (except black-paint sheen, chrome bevel, and optical lens coating), and emoji.
