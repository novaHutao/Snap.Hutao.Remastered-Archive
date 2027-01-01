// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

namespace Snap.Hutao.Remastered.Web.Endpoint.Hutao;

public interface IHomaSpiralAbyssEndpoints : IHomaRootAccess
{
    string RecordCheck(string uid)
    {
        return $"{Root}/Record/Check?Uid={uid}";
    }

    string RecordRank(string uid)
    {
        return $"{Root}/Record/Rank?Uid={uid}";
    }

    string RecordUpload()
    {
        return $"{Root}/Record/Upload";
    }
}
