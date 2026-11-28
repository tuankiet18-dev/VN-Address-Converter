using Amazon.CDK;
using Amazon.CDK.AWS.APIGateway;
using Amazon.CDK.AWS.IAM;
using Amazon.CDK.AWS.Lambda;
using Amazon.CDK.AWS.Logs;
using Constructs;

namespace VnAddr.Infra;

public sealed class ApiStack : Stack
{
    /// <summary>Thư mục `dotnet publish` của VnAddr.Api, đã kèm data/index.json.gz và data/wards.wkb.bin (xem scripts/deploy.ps1).</summary>
    private const string ApiArtifact = "../artifacts/api";

    /// <summary>Spike S1: Geocode của Amazon Location không có ở ap-southeast-1.</summary>
    private const string GeoRegion = "ap-northeast-1";

    public ApiStack(Construct scope, string id, IStackProps props) : base(scope, id, props)
    {
        var logGroup = new LogGroup(this, "ApiLogs", new LogGroupProps
        {
            Retention = RetentionDays.TWO_WEEKS,
            RemovalPolicy = RemovalPolicy.DESTROY,
        });

        var fn = new Function(this, "ApiFunction", new FunctionProps
        {
            Runtime = Runtime.DOTNET_10,
            Architecture = Architecture.X86_64,
            Handler = "VnAddr.Api", // ASP.NET Core hosting: handler là tên assembly
            Code = Code.FromAsset(ApiArtifact),
            MemorySize = 1024,       // heap ~140 MB cho polygon + index (spike S2); thêm CPU cho init
            Timeout = Duration.Seconds(29),
            SnapStart = SnapStartConf.ON_PUBLISHED_VERSIONS,
            // Mỗi version còn tồn tại thì snapshot SnapStart còn bị tính phí cache → xóa version cũ khi deploy mới
            CurrentVersionOptions = new VersionOptions { RemovalPolicy = RemovalPolicy.DESTROY },
            Tracing = Tracing.ACTIVE,
            LoggingFormat = LoggingFormat.JSON,
            LogGroup = logGroup,
            Environment = new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = "Production",
                ["VnAddr__GeocodingEnabled"] = "true",
                ["VnAddr__GeoRegion"] = GeoRegion,
            },
        });

        fn.AddToRolePolicy(new PolicyStatement(new PolicyStatementProps
        {
            Actions = ["geo-places:Geocode"],
            Resources = [$"arn:aws:geo-places:{GeoRegion}::provider/default"],
        }));

        // SnapStart chỉ áp dụng cho version đã publish → API gọi qua alias trỏ tới version mới nhất
        var alias = new Alias(this, "LiveAlias", new AliasProps
        {
            AliasName = "live",
            Version = fn.CurrentVersion,
        });

        var api = new LambdaRestApi(this, "Api", new LambdaRestApiProps
        {
            Handler = alias,
            RestApiName = "vn-address-converter",
            Description = "Chuyển địa chỉ cũ (63 tỉnh) sang mới (34 tỉnh)",
            DefaultMethodOptions = new MethodOptions { ApiKeyRequired = true },
            DeployOptions = new StageOptions
            {
                StageName = "prod",
                TracingEnabled = true,
                MetricsEnabled = true,
                ThrottlingRateLimit = 20,
                ThrottlingBurstLimit = 40,
            },
            EndpointTypes = [EndpointType.REGIONAL],
        });

        var key = api.AddApiKey("DemoKey", new ApiKeyOptions { ApiKeyName = "vnaddr-demo" });
        var plan = api.AddUsagePlan("FreePlan", new UsagePlanProps
        {
            Name = "free",
            Throttle = new ThrottleSettings { RateLimit = 5, BurstLimit = 10 },
            Quota = new QuotaSettings { Limit = 1000, Period = Period.DAY },
        });
        plan.AddApiKey(key);
        plan.AddApiStage(new UsagePlanPerApiStage { Api = api, Stage = api.DeploymentStage });

        _ = new CfnOutput(this, "ApiUrl", new CfnOutputProps { Value = api.Url });
        _ = new CfnOutput(this, "ApiKeyId", new CfnOutputProps
        {
            Value = key.KeyId,
            Description = "aws apigateway get-api-key --api-key <id> --include-value --query value --output text",
        });
        _ = new CfnOutput(this, "FunctionName", new CfnOutputProps { Value = fn.FunctionName });
    }
}
