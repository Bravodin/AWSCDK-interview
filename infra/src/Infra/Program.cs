using Amazon.CDK;
using Amazon.CDK.AWS.Lambda;
using Infra.Stacks;

var app = new App();

// Path to the `dotnet publish` output of the API, relative to the infra/ folder.
// Override with: cdk synth -c lambdaAssetPath=<path>
var assetPath = app.Node.TryGetContext("lambdaAssetPath") as string ?? "../artifacts/lambda";
if (!Directory.Exists(assetPath))
{
    throw new DirectoryNotFoundException(
        $"Lambda package not found at '{Path.GetFullPath(assetPath)}'. " +
        "Run first: dotnet publish src/OrdersApi -c Release -r linux-arm64 --self-contained false -o artifacts/lambda");
}

_ = new ApiStack(app, "OrdersLabApi", new ApiStackProps
{
    LambdaCode = Code.FromAsset(assetPath),
    // Uses the account/region of the current AWS CLI profile.
    Env = new Amazon.CDK.Environment
    {
        Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
        Region = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_REGION")
    },
    Description = "Orders Lab: .NET 10 API on Lambda + HTTP API"
});

Tags.Of(app).Add("project", "orders-lab");

app.Synth();
