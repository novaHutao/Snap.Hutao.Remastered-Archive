// Copyright (c) Snap Hutao RP. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Web.Hutao;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.Service.Git;

public static class BuiltInRepositoryCatalog
{
    // Fixed HTTPS mirrors. External catalogues cannot supply executable components.
    private const string Snapshot = """
        {"data":[
          {"Id":1,"name":"Snap.Metadata","https_url":"https://github.com/wangdage12/Snap.Metadata.git","web_url":"https://github.com/wangdage12/Snap.Metadata","type":"Public"},
          {"Id":2,"name":"Snap.Metadata","https_url":"https://github.com/SnapHutaoExtended/Snap.Metadata.git","web_url":"https://github.com/SnapHutaoExtended/Snap.Metadata","type":"Public"},
          {"Id":4,"name":"Snap.ContentDelivery","friendly_name":"Gitcode","https_url":"https://gitcode.com/JWJUN233233/Snap.ContentDelivery.git","web_url":"https://gitcode.com/JWJUN233233/Snap.ContentDelivery/","type":"Public","CreatedAt":"2007-01-06T17:04:46","UpdatedAt":"2006-05-10T15:47:46"},
          {"Id":11,"name":"Snap.ContentDelivery","friendly_name":"","https_url":"https://github.com/SnapHutaoRemasteringProject/Snap.ContentDelivery.git","web_url":"https://github.com/SnapHutaoRemasteringProject/Snap.ContentDelivery.git","type":"Public","CreatedAt":"2007-01-06T17:04:46","UpdatedAt":"2006-05-10T15:47:46"}
        ],"retcode":0,"code":0,"message":"OK"}
        """;

    public static ImmutableArray<GitRepository> Create()
    {
        return JsonSerializer.Deserialize(Snapshot, InfrastructureJsonContext.Wire.GitRepositoriesResponse)!.Data;
    }
}
