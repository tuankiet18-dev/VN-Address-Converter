using Amazon.CDK;
using VnAddr.Infra;

var app = new App();
new ApiStack(app, "VnAddrApi", new StackProps
{
    Env = new Amazon.CDK.Environment
    {
        Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
        Region = "ap-southeast-1",
    },
    Description = "VN Address Converter API (Lambda + API Gateway)",
    Tags = new Dictionary<string, string> { ["project"] = "vn-address-converter" },
});
app.Synth();
