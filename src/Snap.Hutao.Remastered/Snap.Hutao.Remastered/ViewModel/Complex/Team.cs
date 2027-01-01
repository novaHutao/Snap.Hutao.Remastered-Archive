// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Service.Hutao;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.ViewModel.Complex;

public sealed partial class Team : ObservableCollection<AvatarView>
{
    internal Team(Lineup team, ImmutableDictionary<AvatarId, Avatar> idAvatarMap, int rank)
        : base()
    {
        foreach (uint id in team.Members)
        {
            Add(new(idAvatarMap[id], 0));
        }

        foreach (AvatarView avatar in new AvatarView[4 - Count]) Add(avatar);

        UpCount = SH.FormatModelBindingHutaoTeamUpCount(team.Count);
        Rank = rank;
    }

    public string UpCount { get; }

    public int Rank
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Rank)));
        }
    }
}
