// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Model.Intrinsic;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Model.Metadata.Converter;
using Snap.Hutao.Remastered.Model.Metadata.Reliquary;
using Snap.Hutao.Remastered.Model.Metadata.Weapon;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.Hutao;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.ViewModel.Wiki;

// This state belongs to the open view, never to the shared metadata objects.
[WinRT.GeneratedBindableCustomProperty([nameof(Header), nameof(Source), nameof(IsGuide), nameof(Pairings)], [])]
public sealed partial class WikiEquipmentGuide : ObservableObject
{
    private CancellationTokenSource? pending;

    [ObservableProperty]
    public partial ImmutableArray<WikiEquipmentItem> Items { get; set; } = [];

    [ObservableProperty]
    public partial string Header { get; set; } = SH.ViewWikiCompatible;

    [ObservableProperty]
    public partial Uri? Source { get; set; }

    [ObservableProperty]
    public partial bool IsGuide { get; set; }

    [ObservableProperty]
    public partial string? Pairings { get; set; }

    internal void Show(HutaoSpiralAbyssStatisticsMetadataContext? context, Avatar? avatar, Weapon? weapon,
        bool chinese, ITaskContext dispatcher, CancellationToken token)
    {
        Cancel();
        Header = SH.ViewWikiCompatible;
        Source = null;
        Pairings = null;
        IsGuide = false;
        if (context is null || (avatar is null && weapon is null))
        {
            Items = [];
            return;
        }

        // Always show a usable local result before starting optional network work.
        Items = avatar is not null
            ? [.. context.IdWeaponMap.Values.Where(w => w.WeaponType == avatar.Weapon).OrderByDescending(w => w.Sort)
                .Take(9).Select(WikiEquipmentItem.FromWeapon)]
            : [.. context.IdAvatarMap.Values.Where(a => a.Weapon == weapon!.WeaponType).DistinctBy(a => a.Id)
                .OrderByDescending(a => a.BeginTime).ThenByDescending(a => a.Sort).Take(9).Select(WikiEquipmentItem.FromCharacter)];

        pending = CancellationTokenSource.CreateLinkedTokenSource(token);
        LoadAsync(context, avatar, weapon, chinese, dispatcher, pending.Token).SafeForget();
    }

    internal void Cancel()
    {
        pending?.Cancel();
        pending?.Dispose();
        pending = null;
    }

    private async Task DisplayPairingsAsync(PublicFeedClient client, string cache,
        HutaoSpiralAbyssStatisticsMetadataContext context, Avatar? avatar, Weapon? weapon, uint id, ITaskContext dispatcher, CancellationToken token)
    {
        try
        {
            PairingSample? sample = await client.GetPairingsAsync(avatar is not null, cache, token).ConfigureAwait(false);
            if (sample is null || sample.Entries.Find(row => row.Id == id) is not { } row)
            {
                return;
            }

            List<string> names = [];
            foreach ((uint key, double rate) in row.Weapons.OrderByDescending(item => item.Value))
            {
                if (avatar is not null && context.IdWeaponMap.TryGetValue(key, out var equip) &&
                    equip.WeaponType == avatar.Weapon && rate > 0)
                {
                    names.Add(equip.Name);
                    if (names.Count == 2)
                    {
                        break;
                    }
                }
            }

            foreach ((uint key, double rate) in row.Avatars.OrderByDescending(item => item.Value))
            {
                if (key != id && rate > 0 && context.IdAvatarMap.TryGetValue(key, out var teammate) &&
                    (weapon is null || teammate.Weapon == weapon.WeaponType))
                {
                    names.Add(teammate.Name);
                    if (names.Count == 6)
                    {
                        break;
                    }
                }
            }

            await dispatcher.SwitchToMainThreadAsync();
            if (!token.IsCancellationRequested && !XamlApplicationLifetime.Exiting && names.Count > 0)
            {
                Pairings = $"{Complex.StatisticsText.Source(sample.Provider)} · {SH.ViewSpiralAbyssHeader} #{sample.Info.Season} · {SH.FormatViewStatsSamples(sample.Info.Total)} · {string.Join(" / ", names)}";
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Selection changed during this optional lookup.
        }
    }

    private async Task LoadAsync(HutaoSpiralAbyssStatisticsMetadataContext context, Avatar? avatar, Weapon? weapon,
        bool chinese, ITaskContext dispatcher, CancellationToken token)
    {
        try
        {
            // Keyboard navigation and fast scrolling must not download every page in the list.
            await Task.Delay(450, token).ConfigureAwait(false);
            string cache = HutaoRuntime.LocalCacheDirectory;
            PublicFeedClient client = PublicFeedClient.Shared;
            bool character = avatar is not null;
            uint id = character ? (uint)avatar!.Id : (uint)weapon!.Id;
            DisplayPairingsAsync(client, cache, context, avatar, weapon, id, dispatcher, token).SafeForget();
            Dictionary<uint, string> names = [];
            if (!chinese)
            {
                List<KeyValuePair<uint, string>>[] lookups = await Task.WhenAll(
                    client.GetWikiNamesAsync(WikiItemKind.Character, cache, token),
                    client.GetWikiNamesAsync(WikiItemKind.Weapon, cache, token),
                    client.GetWikiNamesAsync(WikiItemKind.Artifact, cache, token)).ConfigureAwait(false);
                foreach (KeyValuePair<uint, string> item in lookups.SelectMany(group => group))
                {
                    names.TryAdd(item.Key, item.Value);
                }
            }

            string Name(uint key, string local) => chinese ? local : names.GetValueOrDefault(key, string.Empty);

            string selected = Name(id, avatar?.Name ?? weapon!.Name);
            if (!PublicWikiData.IsName(selected))
            {
                return;
            }

            Uri link = new($"https://wiki.biligame.com/ys/{Uri.EscapeDataString(selected)}{(character ? "/攻略" : string.Empty)}");
            Task<List<WikiName>> guide = client.GetGuideAsync(character, id, selected, cache, token);
            Task<List<WikiTeam>> teams = character ? client.GetTeamsAsync(cache, token) : Task.FromResult(new List<WikiTeam>());
            await Task.WhenAll(guide, teams).ConfigureAwait(false);

            List<WikiName> references = await guide.ConfigureAwait(false);
            if (character)
            {
                references.AddRange(PublicWikiData.Teammates(await teams.ConfigureAwait(false), selected)
                    .Select(name => new WikiName(WikiItemKind.Character, name)));
            }

            // Accept a suggestion only when the local game data recognizes the exact name
            // and, for either direction of an equipment lookup, the weapon type agrees.
            List<WikiEquipmentItem> resolved = [];
            int characterCount = 0;
            int weaponCount = 0;
            int setCount = 0;
            foreach (WikiName reference in references.Distinct())
            {
                token.ThrowIfCancellationRequested();
                switch (reference.Kind)
                {
                    case WikiItemKind.Character when characterCount < (character ? 6 : 12):
                        Avatar? other = context.IdAvatarMap.Values.FirstOrDefault(a =>
                            (avatar is null || a.Id != avatar.Id) && (weapon is null || a.Weapon == weapon.WeaponType) &&
                            Name(a.Id, a.Name) == reference.Name);
                        if (other is not null)
                        {
                            resolved.Add(WikiEquipmentItem.FromCharacter(other));
                            characterCount++;
                        }

                        break;
                    case WikiItemKind.Weapon when avatar is not null && weaponCount < 6:
                        Weapon? equip = context.IdWeaponMap.Values.FirstOrDefault(w =>
                            w.WeaponType == avatar.Weapon && Name(w.Id, w.Name) == reference.Name);
                        if (equip is not null)
                        {
                            resolved.Add(WikiEquipmentItem.FromWeapon(equip));
                            weaponCount++;
                        }

                        break;
                    case WikiItemKind.Artifact when avatar is not null && setCount < 3:
                        ReliquarySet? set = context.ExtendedIdReliquarySetMap.Values.FirstOrDefault(s => Name(s.SetId, s.Name) == reference.Name);
                        if (set is not null)
                        {
                            resolved.Add(WikiEquipmentItem.FromSet(set));
                            setCount++;
                        }

                        break;
                }
            }

            await dispatcher.SwitchToMainThreadAsync();
            if (token.IsCancellationRequested || XamlApplicationLifetime.Exiting)
            {
                return;
            }

            Source = link;
            if (resolved.Count != 0)
            {
                Header = SH.ViewWikiRecommendations;
                IsGuide = true;
                Items = [.. resolved];
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Selection was changed or the page closed.
        }
    }
}

[WinRT.GeneratedBindableCustomProperty]
public sealed partial class WikiEquipmentItem
{
    private WikiEquipmentItem(string name, string category, Uri icon, QualityType quality)
    {
        Name = name;
        Category = category;
        Icon = icon;
        Quality = quality;
    }

    public string Name { get; }

    public string Category { get; }

    public Uri Icon { get; }

    public QualityType Quality { get; }

    internal static WikiEquipmentItem FromCharacter(Avatar a) =>
        new(a.Name, SH.ViewPageWiKiAvatarTeamCombinationHeader, AvatarIconConverter.IconNameToUri(a.Icon), a.Quality);

    internal static WikiEquipmentItem FromWeapon(Weapon w) =>
        new(w.Name, SH.ViewPageWiKiAvatarWeaponCombinationHeader, EquipIconConverter.IconNameToUri(w.Icon), w.Quality);

    internal static WikiEquipmentItem FromSet(ReliquarySet s) =>
        new(s.Name, SH.ViewPageWiKiAvatarArtifactSetCombinationHeader, RelicIconConverter.IconNameToUri(s.Icon), QualityType.QUALITY_ORANGE);
}
