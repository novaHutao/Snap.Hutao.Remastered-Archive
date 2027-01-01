// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Web.Response;

namespace Snap.Hutao.Remastered.Web.Hutao.Wallpaper;

[Service(ServiceLifetime.Transient)]
public sealed class HutaoWallpaperClient
{
    public ValueTask<Response<Wallpaper>> GetBingWallpaperAsync(CancellationToken token = default) =>
        GetWallpaperAsync(true, false, token);

    public ValueTask<Response<Wallpaper>> GetLauncherWallpaperAsync(CancellationToken token = default) =>
        GetWallpaperAsync(false, false, token);

    public ValueTask<Response<Wallpaper>> GetTodayWallpaperAsync(CancellationToken token = default) =>
        GetWallpaperAsync(false, true, token);

    private static async ValueTask<Response<Wallpaper>> GetWallpaperAsync(bool bing, bool rotate, CancellationToken token)
    {
        PublicPicture? photo = await PublicFeedClient.Shared.GetPictureAsync(bing, rotate, HutaoRuntime.LocalCacheDirectory, token).ConfigureAwait(false);
        return photo is null ? new(Web.Response.Response.publicFailure, SH.ViewStatsUnavailable, null) :
            new(0, string.Empty, new Wallpaper { Url = photo.Image, SourceUrl = photo.Source, Author = photo.Credit, Uploader = photo.Publisher });
    }
}
