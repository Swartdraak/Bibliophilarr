using System;
using System.Net;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Http;
using NzbDrone.Core.Download.Clients;
using NzbDrone.Core.Download.Clients.QBittorrent;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Download.DownloadClientTests.QBittorrentTests
{
    [TestFixture]
    public class QBittorrentProxyV2Fixture : TestBase<QBittorrentProxyV2>
    {
        private readonly QBittorrentSettings _settings = new QBittorrentSettings
        {
            Username = "test-user",
            Password = "test-password"
        };

        [SetUp]
        public void SetUp()
        {
            Mocker.SetConstant<ICacheManager>(new CacheManager());
        }

        [TestCase(HttpStatusCode.OK, "Ok.", "SID")]
        [TestCase(HttpStatusCode.NoContent, "", "QBT_SID_8080")]
        public void should_forward_login_session_cookie_to_version_request(HttpStatusCode status, string content, string cookieName)
        {
            GivenLoginResponse(status, content, $"{cookieName}=fixture-session; HttpOnly; Path=/");

            Mocker.GetMock<IHttpClient>()
                  .Setup(client => client.Execute(It.Is<HttpRequest>(request => request.Url.FullUri.EndsWith("/api/v2/app/webapiVersion"))))
                  .Returns<HttpRequest>(request =>
                  {
                      request.Cookies.Should().Contain(cookieName, "fixture-session");
                      return new HttpResponse(request, new HttpHeader(), "2.15.1");
                  });

            Subject.GetApiVersion(_settings).Should().Be(new Version(2, 15, 1));
        }

        [TestCase(HttpStatusCode.OK, "Fails.", null)]
        [TestCase(HttpStatusCode.NoContent, "", null)]
        [TestCase(HttpStatusCode.NoContent, "", "unrelated=fixture; Path=/")]
        [TestCase(HttpStatusCode.NoContent, "", "QBT_SID_8080=; Path=/")]
        public void should_reject_responses_without_an_authenticated_session(HttpStatusCode status, string content, string cookie)
        {
            GivenLoginResponse(status, content, cookie);

            Assert.Throws<DownloadClientAuthenticationException>(() => Subject.GetApiVersion(_settings));

            Mocker.GetMock<IHttpClient>()
                  .Verify(client => client.Execute(It.Is<HttpRequest>(request => request.Url.FullUri.EndsWith("/api/v2/app/webapiVersion"))), Times.Never);
        }

        private void GivenLoginResponse(HttpStatusCode status, string content, string cookie)
        {
            var headers = new HttpHeader();
            if (cookie != null)
            {
                headers["Set-Cookie"] = cookie;
            }

            Mocker.GetMock<IHttpClient>()
                  .Setup(client => client.Execute(It.Is<HttpRequest>(request => request.Url.FullUri.EndsWith("/api/v2/auth/login"))))
                  .Returns<HttpRequest>(request => new HttpResponse(request, headers, content, status));
        }
    }
}
