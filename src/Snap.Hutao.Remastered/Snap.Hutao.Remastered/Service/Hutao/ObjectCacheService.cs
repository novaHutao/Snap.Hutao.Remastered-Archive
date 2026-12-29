// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Extensions.Caching.Memory;
using Snap.Hutao.Remastered.Core.Abstraction;
using Snap.Hutao.Remastered.Web.Hutao.Response;
using Snap.Hutao.Remastered.Web.Hutao.RoleCombat;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;
using Snap.Hutao.Remastered.Web.Response;
using System.Collections;

namespace Snap.Hutao.Remastered.Service.Hutao;

public abstract partial class ObjectCacheService : ITypeName
{
    private static readonly TimeSpan CacheExpireTime = TimeSpan.FromHours(2);
    private static readonly TimeSpan EmptyCacheExpireTime = TimeSpan.FromMinutes(2);

    private readonly IObjectCacheRepository objectCacheRepository;
    private readonly IMemoryCache memoryCache;

    [GeneratedConstructor]
    public partial ObjectCacheService(IServiceProvider serviceProvider);

    public abstract string TypeName { get; }

    protected partial IServiceProvider ServiceProvider { get; }

    protected async ValueTask<T> FromCacheOrWebAsync<T>(string typeName, bool last, Func<bool, CancellationToken, ValueTask<HutaoResponse<T>>> taskFunc, CancellationToken token = default)
        where T : class, new()
    {
        string key = $"{TypeName}.Cache.v2.{typeName}.{(last ? "Last" : "Current")}";
        if (memoryCache.TryGetValue(key, out object? cache))
        {
            T? t = cache as T;
            ArgumentNullException.ThrowIfNull(t);
            return t;
        }

        if (await objectCacheRepository.GetObjectOrDefaultAsync<T>(key).ConfigureAwait(false) is { } value && !IsEmptyPayload(value))
        {
            return memoryCache.Set(key, value, CacheExpireTime);
        }

        Response<T> webResponse = await taskFunc(last, token).ConfigureAwait(false);
        T? data = webResponse.Data;

        if (data is not null && !IsEmptyPayload(data))
        {
            await objectCacheRepository.AddObjectCacheAsync(key, CacheExpireTime, data).ConfigureAwait(false);
            return memoryCache.Set(key, data, CacheExpireTime);
        }

        return memoryCache.Set(key, data ?? new(), EmptyCacheExpireTime);
    }

    private static bool IsEmptyPayload<T>(T value)
    {
        return value switch
        {
            ICollection collection => collection.Count == 0,
            Overview overview => overview.RecordTotal <= 0,
            RoleCombatStatisticsItem roleCombat => roleCombat.RecordTotal <= 0,
            _ => false,
        };
    }
}
