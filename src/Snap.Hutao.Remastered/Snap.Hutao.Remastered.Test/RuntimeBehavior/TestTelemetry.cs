// Copyright (c) Snap Hutao AGY. All rights reserved.
// Licensed under the MIT license.

namespace Snap.Hutao.Remastered.Core.Setting
{
    public static class LocalSetting
    {
        public static Dictionary<string, object> Values { get; } = [];

        public static Action<string, object>? BeforeWrite { get; set; }

        public static T Get<T>(string key, T defaultValue = default!)
            => Values.TryGetValue(key, out object? value) ? (T)value : defaultValue;

        public static void Set<T>(string key, T value)
        {
            BeforeWrite?.Invoke(key, value!);
            Values[key] = value!;
        }
    }
}

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior
{
    public static class TestTelemetry
    {
        public static List<Exception> Exceptions { get; } = [];

        public static void CaptureException(Exception exception)
        {
            CaptureException(exception, static _ => { });
        }

        public static void CaptureException(Exception exception, Action<TestTelemetryScope> configure)
        {
            configure(new());
            Exceptions.Add(exception);
        }

        public static void AddBreadcrumb(Sentry.Breadcrumb breadcrumb)
        {
        }
    }

    public sealed class TestTelemetryScope
    {
        public void SetExtra(string key, string value)
        {
        }
    }
}
