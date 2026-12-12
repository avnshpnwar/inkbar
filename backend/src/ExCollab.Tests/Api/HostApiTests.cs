namespace ExCollab.Tests.Api;

public sealed class HostApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task HealthEndpointsReportHealthyAsync(string path)
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task VersionUsesCamelCaseAndDefaultsWithoutBuildInfoAsync()
    {
        var client = factory.CreateClient();

        var version = await client.GetFromJsonAsync<JsonElement>("/api/version");

        Assert.Equal("N/A", version.GetProperty("version").GetString());

        Assert.Equal("N/A", version.GetProperty("commit").GetString());
    }

    [Fact]
    public async Task OpenApiDocumentIsServedUnderApiAsync()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("http://frontend.test", true)]
    [InlineData("http://evil.test", false)]
    public async Task CorsAllowsOnlyConfiguredOriginsAsync(string origin, bool allowed)
    {
        var client = factory.CreateClient();

        using HttpRequestMessage request = new(HttpMethod.Options, "/api/version");

        request.Headers.Add("Origin", origin);

        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await client.SendAsync(request);

        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));

        // SignalR's browser client sends credentials by default
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Credentials"));
    }
}
