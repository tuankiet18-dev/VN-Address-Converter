using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using VnAddr.Core.Conversion;
using VnAddr.Core.Model;

namespace VnAddr.Api.Tests;

public class ApiTests(ApiTests.Factory factory) : IClassFixture<ApiTests.Factory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_reports_dataset_version()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/health");
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal("api-test", body.GetProperty("datasetVersion").GetString());
    }

    [Fact]
    public async Task Convert_returns_new_address()
    {
        var res = await _client.PostAsJsonAsync("/v1/convert", new { address = "123 nguyen trai p2 q5 hcm" });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("resolved", body.GetProperty("status").GetString());
        Assert.Equal(27301, body.GetProperty("result").GetProperty("wardCode").GetInt32());
        Assert.Equal("Phường Chợ Quán", body.GetProperty("result").GetProperty("ward").GetString());
    }

    [Theory]
    [InlineData("""{"address":""}""")]
    [InlineData("""{}""")]
    [InlineData("""{"address": 42}""")]
    [InlineData("""not json""")]
    public async Task Invalid_body_is_400(string json)
    {
        var res = await _client.PostAsync("/v1/convert", new StringContent(json, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Too_long_address_is_400()
    {
        var res = await _client.PostAsJsonAsync("/v1/convert", new { address = new string('a', 301) });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Batch_converts_in_order()
    {
        var res = await _client.PostAsJsonAsync("/v1/convert/batch",
            new { addresses = new[] { "P.2, Q.5, TP.HCM", "lorem ipsum" } });
        res.EnsureSuccessStatusCode();
        var results = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("results");

        Assert.Equal(2, results.GetArrayLength());
        Assert.Equal("resolved", results[0].GetProperty("status").GetString());
        Assert.Equal("unresolved", results[1].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Batch_over_limit_is_400()
    {
        var res = await _client.PostAsJsonAsync("/v1/convert/batch",
            new { addresses = Enumerable.Repeat("P.2, Q.5, TP.HCM", 4).ToArray() });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("VnAddr:MaxBatchSize", "3");
            builder.ConfigureTestServices(s => s.AddSingleton(new AddressConverter(SmallIndex())));
        }

        private static AddressIndex SmallIndex() => new(
            "api-test", DateTimeOffset.UnixEpoch, [],
            [new(79, "Thành phố Hồ Chí Minh", "Hồ Chí Minh", ["hcm"])],
            [new(774, 79, "Quận", "Quận 5", "5")],
            [new(27307, 774, 79, "Phường", "Phường 2", "2", 0, 0, [new(27301, true)])],
            [new(79, "Thành phố Hồ Chí Minh", "Hồ Chí Minh")],
            [new(27301, 79, "Phường", "Phường Chợ Quán", "Chợ Quán", 0, 0)]);
    }
}
