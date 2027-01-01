// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.IO.Http;
using Snap.Hutao.Remastered.Web;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Snap.Hutao.Remastered.Test.BaseClassLibrary
{
    [TestClass]
    public sealed class HttpClientTest
    {
        [TestMethod]
        public async Task PublicServicesBlockOldHostsAndCredentialForwarding()
        {
            Sink sink = new();
            using HttpMessageInvoker assets = new(sink, disposeHandler: false);
            using HttpClient client = new(new ServerDomainRedirectHandler(new Domains(), assets) { InnerHandler = sink });
            using HttpResponseMessage old = await client.GetAsync("https://homa.snaphutaorp.org/Passport/v2/UserInfo");
            Assert.AreEqual(HttpStatusCode.Gone, old.StatusCode);
            using HttpResponseMessage backup = await client.GetAsync("https://api.hutaorp.org/ip");
            Assert.AreEqual(HttpStatusCode.Gone, backup.StatusCode);
            using HttpResponseMessage post = await client.PostAsync(PublicServiceRoutes.Api + "/Record/Upload", new StringContent("{}"));
            Assert.AreEqual(HttpStatusCode.Gone, post.StatusCode);
            using HttpRequestMessage cookie = new(HttpMethod.Get, PublicServiceRoutes.Static + "/static/raw/Icon/Test.png");
            cookie.Headers.Add("Cookie", "session=fake");
            using HttpResponseMessage refused = await client.SendAsync(cookie);
            Assert.AreEqual(HttpStatusCode.Gone, refused.StatusCode);
            using HttpRequestMessage auth = new(HttpMethod.Get, PublicServiceRoutes.ImageMirror + "/static/raw/Icon/Test.png");
            auth.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "fake");
            using HttpResponseMessage denied = await client.SendAsync(auth);
            Assert.AreEqual(HttpStatusCode.Gone, denied.StatusCode);
            Assert.AreEqual(0, sink.Count);

            using HttpResponseMessage ok = await client.GetAsync(PublicServiceRoutes.Static + "/static/raw/Icon/Test.png");
            Assert.AreEqual(HttpStatusCode.OK, ok.StatusCode);
            Assert.AreEqual(1, sink.Count);
        }

        [TestMethod]
        public async Task PublicServicesConstrainRedirectsWithoutChangingOtherTraffic()
        {
            Sink sink = new() { Redirect = new("https://homa.hutaorp.org/Passport/v2/Verify") };
            using HttpMessageInvoker assets = new(sink, disposeHandler: false);
            using HttpClient client = new(new ServerDomainRedirectHandler(new Domains(), assets) { InnerHandler = sink });
            using HttpResponseMessage old = await client.GetAsync("https://example.org/first");
            Assert.AreEqual(HttpStatusCode.Gone, old.StatusCode);
            Assert.AreEqual(1, sink.Count);
            sink.Redirect = new(PublicServiceRoutes.Api + "/Statistics/Overview");
            using HttpResponseMessage stats = await client.GetAsync("https://example.org/first");
            Assert.AreEqual(HttpStatusCode.Gone, stats.StatusCode);
            Assert.AreEqual(2, sink.Count);
            sink.Redirect = new("https://example.org/second");
            using HttpResponseMessage image = await client.GetAsync(PublicServiceRoutes.Static + "/static/raw/Icon/Test.png");
            Assert.AreEqual(HttpStatusCode.Redirect, image.StatusCode);
            Assert.AreEqual(3, sink.Count);
            using HttpResponseMessage other = await client.GetAsync("https://example.org/first");
            Assert.AreEqual(HttpStatusCode.OK, other.StatusCode);
            Assert.AreEqual(5, sink.Count);
        }

        [TestMethod]
        public async Task PublicServicesIsolateStaticDownloadsAndKeepOnlyValidators()
        {
            Sink sink = new();
            Sink downloads = new();
            using HttpMessageInvoker assets = new(downloads);
            using HttpClient client = new(new ServerDomainRedirectHandler(new Domains(), assets) { InnerHandler = sink });
            client.DefaultRequestHeaders.Add("x-hutao-device-id", "test");
            client.DefaultRequestHeaders.Add("x-hutao-device-name", "test");
            client.DefaultRequestHeaders.Add("x-rpc-device_id", "test");
            client.DefaultRequestHeaders.Add("sentry-trace", "test");
            client.DefaultRequestHeaders.IfNoneMatch.Add(new EntityTagHeaderValue("\"sample\""));
            using HttpResponseMessage ok = await client.GetAsync(PublicServiceRoutes.Static + "/static/metadata/GenshinMetadata.EN.hutaobin");
            Assert.AreEqual(HttpStatusCode.OK, ok.StatusCode);
            Assert.AreEqual(0, sink.Count);
            Assert.AreEqual(1, downloads.Count);
            CollectionAssert.AreEquivalent(new[] { "If-None-Match" }, downloads.Headers);
            foreach (string address in new[] { "http://hutao.dakang233.com/static/size",
                "https://user@hutao.dakang233.com/static/size", PublicServiceRoutes.Api + "/Passport",
                PublicServiceRoutes.Static + ":1234/static/metadata/test" })
            {
                using HttpResponseMessage rejected = await client.GetAsync(address);
                Assert.AreEqual(HttpStatusCode.Gone, rejected.StatusCode);
            }

            Assert.AreEqual(0, sink.Count);
            Assert.AreEqual(1, downloads.Count);
            using HttpResponseMessage normal = await client.GetAsync("https://example.org/test");
            Assert.AreEqual(1, sink.Count);
            Assert.IsTrue(sink.Headers.Contains("x-hutao-device-id"));
        }

        private sealed class Sink : HttpMessageHandler
        {
            public int Count { get; private set; }

            public string[] Headers { get; private set; } = [];

            public Uri? Redirect { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Count++;
                Headers = [.. request.Headers.Select(pair => pair.Key)];
                if (Redirect is not null && request.RequestUri != Redirect)
                {
                    HttpResponseMessage result = new(HttpStatusCode.Redirect);
                    result.Headers.Location = Redirect;
                    return Task.FromResult(result);
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            }
        }

        private sealed class Domains : IServerDomainService
        {
            public bool IsBackupMode() => false;

            public void SetMode(ServerDomainMode mode) => throw new NotSupportedException();

            public string GetHomaRoot() => throw new NotSupportedException();

            public string GetApiRoot() => throw new NotSupportedException();

            public string GetRootDomain() => throw new NotSupportedException();

            public void TryAutoFallback() => throw new NotSupportedException();

            public Uri? RewriteHostToCurrentMode(Uri? uri) => throw new NotSupportedException();
        }
    }
}

// Stub only app-specific registration metadata for the source-linked handler.
namespace Snap.Hutao.Remastered.Core.IO.Http
{
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class ServiceAttribute(ServiceLifetime lifetime) : Attribute;
}

namespace Snap.Hutao.Remastered.Web
{
    public enum ServerDomainMode { Primary, Backup }
}
