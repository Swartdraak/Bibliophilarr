using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Bibliophilarr.Api.V1.RootFolders;
using FluentAssertions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using NUnit.Framework;
using NzbDrone.Common.Extensions;
using NzbDrone.SignalR;

namespace NzbDrone.Integration.Test.ApiTests
{
    [TestFixture]
    public class RootFolderFixture : IntegrationTest
    {
        [Test]
        public void should_have_no_root_folder_initially()
        {
            RootFolders.All().Should().BeEmpty();
        }

        [Test]
        public void should_list_the_created_root_folder_then_remove_it_by_id()
        {
            var path = GetTempDirectory("library");
            var created = RootFolders.Post(new RootFolderResource
            {
                Name = "Test Library",
                Path = path,
                DefaultMetadataProfileId = 1,
                DefaultQualityProfileId = 1,
                OutputProfile = "default"
            });

            var assertionsPassed = false;
            try
            {
                created.Id.Should().BePositive();
                var listed = RootFolders.All().Single(folder => folder.Id == created.Id);
                listed.Path.Should().Be(path);
                listed.Name.Should().Be(created.Name);
                assertionsPassed = true;
            }
            finally
            {
                if (created.Id > 0)
                {
                    try
                    {
                        RootFolders.Delete(created.Id);
                    }
                    catch (Exception cleanupError) when (!assertionsPassed)
                    {
                        TestContext.Error.WriteLine($"Root folder cleanup also failed: {cleanupError.Message}");
                    }
                }
            }

            RootFolders.All().Should().NotContain(folder => folder.Id == created.Id);
        }

        [Test]
        public async Task should_publish_the_created_root_folder_over_authenticated_signalr()
        {
            var path = GetTempDirectory("signalr-library");
            var hubUrl = new Uri(new Uri(RootUrl), "signalr/messages");
            await using var connection = new HubConnectionBuilder()
                .WithUrl(hubUrl, options =>
                {
                    options.Headers["X-Api-Key"] = ApiKey;
                    options.Transports = HttpTransportType.WebSockets;
                })
                .Build();
            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var broadcast = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            using var subscription = connection.On<SignalRMessage>("receiveMessage", message =>
            {
                if (message.Name == "version")
                {
                    ready.TrySetResult();
                }

                if (message.Name == "rootfolder" &&
                    message.Body is JsonElement { ValueKind: JsonValueKind.Object } body &&
                    body.TryGetProperty("action", out var action) && action.ValueKind == JsonValueKind.String &&
                    action.GetString() == "created" &&
                    body.TryGetProperty("resource", out var resource) && resource.ValueKind == JsonValueKind.Object &&
                    resource.TryGetProperty("path", out var resourcePath) && resourcePath.ValueKind == JsonValueKind.String &&
                    path.PathEquals(resourcePath.GetString()) &&
                    resource.TryGetProperty("id", out var resourceId) && resourceId.ValueKind == JsonValueKind.Number &&
                    resourceId.TryGetInt32(out var id))
                {
                    broadcast.TrySetResult(id);
                }
            });

            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
            {
                await connection.StartAsync(timeout.Token);
                await ready.Task.WaitAsync(timeout.Token);
            }

            var created = RootFolders.Post(new RootFolderResource
            {
                Name = "SignalR Test Library",
                Path = path,
                DefaultMetadataProfileId = 1,
                DefaultQualityProfileId = 1,
                OutputProfile = "default"
            });

            try
            {
                (await broadcast.Task.WaitAsync(TimeSpan.FromSeconds(10))).Should().Be(created.Id);
            }
            finally
            {
                RootFolders.Delete(created.Id);
            }
        }

        [TestCase("{}", "Enter an absolute path to the library folder.")]
        [TestCase("{\"path\":null}", "Enter an absolute path to the library folder.")]
        [TestCase("{\"path\":\"\"}", "Enter an absolute path to the library folder.")]
        [TestCase("{\"path\":\" \"}", "Enter an absolute path to the library folder.")]
        [TestCase("{\"path\":\"invalid_path\"}", "Invalid Path: 'invalid_path'")]
        public void invalid_path_should_explain_the_rejection_and_leave_root_folders_unchanged(string body, string expectedMessage)
        {
            var previousIds = RootFolders.All().Select(folder => folder.Id).ToArray();
            var request = RootFolders.BuildRequest();
            request.Method = HttpMethod.Post;
            request.Body = body;

            using var failures = JsonDocument.Parse(RootFolders.Execute(request, HttpStatusCode.BadRequest));
            var pathFailure = failures.RootElement.EnumerateArray().Single(failure =>
                string.Equals(failure.GetProperty("propertyName").GetString(), "path", StringComparison.OrdinalIgnoreCase));

            pathFailure.GetProperty("errorMessage").GetString().Should().Be(expectedMessage);
            RootFolders.All().Select(folder => folder.Id).Should().BeEquivalentTo(previousIds);
        }
    }
}
