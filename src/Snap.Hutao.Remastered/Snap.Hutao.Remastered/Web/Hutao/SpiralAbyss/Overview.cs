// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Text.Json.Serialization;

namespace Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;

public sealed class Overview
{
    public int ScheduleId { get; set; }

    public int RecordTotal { get; set; }

    public int SpiralAbyssTotal { get; set; }

    public int SpiralAbyssPassed { get; set; }

    [JsonIgnore]
    public string SpiralAbyssPassedPercent { get => SpiralAbyssTotal == 0 ? "—" : $"{(double)SpiralAbyssPassed / SpiralAbyssTotal:P2}"; }

    public int SpiralAbyssStarTotal { get; set; }

    [JsonIgnore]
    public string SpiralAbyssStarAverage { get => SpiralAbyssTotal == 0 ? "—" : $"{(double)SpiralAbyssStarTotal / SpiralAbyssTotal:F2}"; }

    public int SpiralAbyssFullStar { get; set; }

    [JsonIgnore]
    public string SpiralAbyssFullStarPercent { get => SpiralAbyssTotal == 0 ? "—" : $"{(double)SpiralAbyssFullStar / SpiralAbyssTotal:P2}"; }

    public long SpiralAbyssBattleTotal { get; set; }

    [JsonIgnore]
    public string SpiralAbyssBattleAverage { get => SpiralAbyssTotal == 0 ? "—" : $"{(double)SpiralAbyssBattleTotal / SpiralAbyssTotal:F2}"; }

    public long Timestamp { get; set; }

    [JsonIgnore]
    public string RefreshTime { get => Timestamp is <= 0 or > 253402300799999 ? "—" : $"{DateTimeOffset.FromUnixTimeMilliseconds(Timestamp).ToLocalTime():MM.dd HH:mm}"; }

    public double TimeTotal { get; set; }

    public double TimeAverage { get; set; }
}