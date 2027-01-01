// Licensed under the MIT license.

using System;

namespace Snap.Hutao.Remastered.Web.Endpoint.Hutao;

// Public reads are selected by feature. In particular these addresses are never
// supplied to IHomaRootAccess, its token handlers or any upload/management route.
internal static class PublicServiceRoutes
{
    internal const string Kirara = "https://homa.snapgenshin.cn";
    internal const string Api = "https://hutao.dakang233.com";
    internal const string Static = "https://static-hutao.dakang233.com";
    internal const string ImageMirror = "https://htserver.wdg12.work";

    internal static bool Retired(Uri? uri)
    {
        if (uri is not { IsAbsoluteUri: true })
        {
            return false;
        }

        string host = uri.IdnHost.TrimEnd('.');
        return host is "snaphutaorp.org" or "hutaorp.org"
            || host.EndsWith(".snaphutaorp.org", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".hutaorp.org", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsPublicOrigin(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.IdnHost.TrimEnd('.') is
            "hutao.dakang233.com" or "static-hutao.dakang233.com" or "htserver.wdg12.work" or
            "homa.snapgenshin.cn" or "api.paimon.moe";

    internal static bool IsPublicAsset(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0)
        {
            return false;
        }

        return uri.GetLeftPart(UriPartial.Authority) switch
        {
            Api => uri.AbsolutePath == "/static/size",
            Static => uri.AbsolutePath.StartsWith("/static/", StringComparison.Ordinal),
            ImageMirror => uri.AbsolutePath.StartsWith("/static/raw/", StringComparison.Ordinal),
            _ => false,
        };
    }

    internal static bool TryGetImageMirror(Uri uri, out Uri mirror)
    {
        const string prefix = "/static/raw/";
        mirror = uri;
        if (!uri.IsAbsoluteUri || uri.GetLeftPart(UriPartial.Authority) != Static ||
            !uri.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal) || uri.Query.Length != 0 ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0)
        {
            return false;
        }

        string[] parts = uri.AbsolutePath[prefix.Length..].Split('/');
        if (parts.Length != 2 || parts[0].Length is 0 or > 64 || parts[1].Length is 0 or > 190 ||
            !parts[1].EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (string part in parts)
        {
            if (part.Contains("..", StringComparison.Ordinal) || part[0] == '.')
            {
                return false;
            }

            foreach (char c in part)
            {
                if (!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.'))
                {
                    return false;
                }
            }
        }

        mirror = new(ImageMirror + uri.AbsolutePath);
        return true;
    }
}
