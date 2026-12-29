// Copyright (c) Snap Hutao RP. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Web.Hutao;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.Service.Git;

public static class BuiltInRepositoryCatalog
{
    // Snapshot supplied for emergency use only after the live catalogue fails.
    private const string Snapshot = """
        {"data":[
          {"Id":1,"name":"Snap.Metadata","friendly_name":"GitHub (wangdage12)","https_url":"https://github.com/wangdage12/Snap.Metadata.git","web_url":"https://github.com/wangdage12/Snap.Metadata","type":"Public","CreatedAt":"2026-04-07T17:12:48","UpdatedAt":"2026-12-26T10:36:51"},
          {"Id":2,"name":"Snap.Metadata","friendly_name":"CDN (wangdage12)","https_url":"https://htgit.wdg12.work/wdg1122/Snap.Metadata.git","web_url":"https://htgit.wdg12.work/wdg1122/Snap.Metadata","type":"Public","CreatedAt":"2026-04-07T17:12:48","UpdatedAt":"2026-12-26T10:36:51"},
          {"Id":3,"name":"Snap.Metadata","friendly_name":"Gitcode","https_url":"https://gitcode.com/SnapHutaoRemasteringProject/Snap.Metadata.git","web_url":"https://gitcode.com/SnapHutaoRemasteringProject/Snap.Metadata","type":"Public","CreatedAt":"2026-04-07T17:12:48","UpdatedAt":"2026-04-07T17:12:52"},
          {"Id":4,"name":"Snap.ContentDelivery","friendly_name":"Gitcode","https_url":"https://gitcode.com/SnapHutaoRemasteringProject/Snap.ContentDelivery.git","web_url":"https://gitcode.com/SnapHutaoRemasteringProject/Snap.ContentDelivery","type":"Public","CreatedAt":"2007-01-06T17:04:46","UpdatedAt":"2006-05-10T15:47:46"}
        ],"retcode":0,"code":0,"message":"OK"}
        """;

    public static ImmutableArray<GitRepository> Create()
    {
        return JsonSerializer.Deserialize(Snapshot, InfrastructureJsonContext.Wire.GitRepositoriesResponse)!.Data;
    }
}
