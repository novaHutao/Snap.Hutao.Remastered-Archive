// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

namespace Snap.Hutao.Remastered.Web.Endpoint.Hutao;

public interface IHomaRoleCombatEndpoints : IHomaRootAccess
{
    string RoleCombatRecordUpload()
    {
        return $"{Root}/RoleCombat/Upload";
    }
}
