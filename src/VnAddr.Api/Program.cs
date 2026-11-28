using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Amazon.Lambda.AspNetCoreServer.Hosting;
using VnAddr.Api;
using VnAddr.Core.Conversion;
using VnAddr.Core.Geo;
using VnAddr.Core.Model;
using VnAddr.Infrastructure;

var builder = WebApplication.CreateSlimBuilder(args);

// Chạy trong Lambda sau API Gateway REST API; chạy local thì là Kestrel bình thường.
builder.Services.AddAWSLambdaHosting(LambdaEventSource.RestApi);
builder.Services.AddProblemDetails();
// JSON sai định dạng / sai encoding → 400 (mặc định môi trường Development ném exception → 500)
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

var options = builder.Configuration.GetSection("VnAddr").Get<ApiOptions>() ?? new ApiOptions();
builder.Services.AddSingleton(options);
builder.Services.AddSingleton(sp =>
{
    var o = sp.GetRequiredService<ApiOptions>();
    var dataDir = o.DataDir is null
        ? Path.Combine(AppContext.BaseDirectory, "data")
        : Path.GetFullPath(o.DataDir, sp.GetRequiredService<IHostEnvironment>().ContentRootPath);
    var index = IndexStore.Load(Path.Combine(dataDir, "index.json.gz"));
    SplitWardResolver? resolver = null;
    if (o.GeocodingEnabled)
    {
        var locator = new WardLocator(WardPolygonStore.Load(Path.Combine(dataDir, "wards.wkb.bin")));
        resolver = new SplitWardResolver(locator, new AmazonLocationGeocoder(o.GeoRegion));
    }
    return new AddressConverter(index, resolver);
});

var app = builder.Build();
app.UseExceptionHandler();

// Nạp index + polygon ngay khi khởi động: với SnapStart, phần này nằm trong snapshot.
var sw = Stopwatch.StartNew();
var converter = app.Services.GetRequiredService<AddressConverter>();
app.Logger.LogInformation("Index loaded in {ElapsedMs} ms, dataset {DatasetVersion}, geocoding {Geocoding}",
    sw.ElapsedMilliseconds, converter.DatasetVersion, converter.SplitResolutionEnabled);

app.MapGet("/health", (AddressConverter c) => Results.Ok(new HealthResponse(
    "ok", c.DatasetVersion, c.SplitResolutionEnabled)));

var v1 = app.MapGroup("/v1");

v1.MapPost("/convert", async (ConvertRequest req, AddressConverter c, ILogger<Program> log, CancellationToken ct) =>
{
    if (Validate(req.Address) is { } problem) return problem;
    var result = await c.ConvertAsync(req.Address!, ct);
    LogResult(log, result);
    return Results.Ok(result);
});

v1.MapPost("/convert/batch", async (BatchConvertRequest req, AddressConverter c, ApiOptions o, ILogger<Program> log, CancellationToken ct) =>
{
    if (req.Addresses is not { Count: > 0 } addresses)
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["addresses"] = ["Cần ít nhất 1 địa chỉ."] });
    if (addresses.Count > o.MaxBatchSize)
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["addresses"] = [$"Tối đa {o.MaxBatchSize} địa chỉ mỗi lần."] });
    for (var i = 0; i < addresses.Count; i++)
    {
        if (Validate(addresses[i], $"addresses[{i}]") is { } problem) return problem;
    }

    // Chỉ địa chỉ thuộc phường bị chia mới gọi geocoder; giới hạn song song để không vượt rate limit.
    using var gate = new SemaphoreSlim(o.GeocodeConcurrency);
    var results = await Task.WhenAll(addresses.Select(async a =>
    {
        await gate.WaitAsync(ct);
        try { return await c.ConvertAsync(a, ct); }
        finally { gate.Release(); }
    }));
    foreach (var r in results) LogResult(log, r);
    return Results.Ok(new BatchConvertResponse(results));
});

app.Run();
return;

IResult? Validate(string? address, string field = "address")
{
    if (string.IsNullOrWhiteSpace(address))
        return Results.ValidationProblem(new Dictionary<string, string[]> { [field] = ["Địa chỉ không được rỗng."] });
    if (address.Length > options.MaxAddressLength)
        return Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [$"Tối đa {options.MaxAddressLength} ký tự."] });
    return null;
}

// Không log nội dung địa chỉ (dữ liệu của khách hàng), chỉ log kết quả xử lý.
static void LogResult(ILogger log, ConvertResult r) =>
    log.LogInformation("convert status={Status} tier={Tier} confidence={Confidence} split={Split}",
        r.Status, r.Trace?.Tier, r.Confidence, r.Trace?.Split?.Outcome);

public partial class Program;
