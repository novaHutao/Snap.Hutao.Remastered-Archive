// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Service.Hutao;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.ViewModel.Complex;

[WinRT.GeneratedBindableCustomProperty([nameof(Floor)], [])]
public sealed partial class TeamAppearanceView
{
    internal TeamAppearanceView(FloorTeams teamRank, ImmutableDictionary<AvatarId, Avatar> idAvatarMap)
    {
        Floor = SH.FormatModelBindingHutaoComplexRankFloor(teamRank.Floor);
        Up = Create(teamRank.First);
        Down = Create(teamRank.Second);

        ImmutableArray<Team> Create(List<Lineup> side) =>
            [.. side.Where(entry => entry.Members.All(id => idAvatarMap.ContainsKey(id)))
                .Select((entry, index) => new Team(entry, idAvatarMap, index + 1))];
    }

    public string Floor { get; }

    public ImmutableArray<Team> Up { get; }

    public ImmutableArray<Team> Down { get; }
}
