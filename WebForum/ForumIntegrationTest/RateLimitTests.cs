using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace ForumIntegrationTest;

public sealed class RateLimitTests
{
    [Fact]
    public async Task Authentication_endpoints_limit_repeated_requests()
    {
        var factory = new ApiFactory(1);
        try
        {
            await factory.InitializeAsync().ConfigureAwait(false);
            using var client = factory.CreateClient();
            var first = await client.PostAsJsonAsync("/api/auth/login", new { email = "invalid", password = "short" }).ConfigureAwait(false);
            Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
            var second = await client.PostAsJsonAsync("/api/auth/login", new { email = "invalid", password = "short" }).ConfigureAwait(false);
            Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        }
        finally
        {
            await ((IAsyncLifetime)factory).DisposeAsync().ConfigureAwait(false);
        }
    }
}
