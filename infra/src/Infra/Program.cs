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

// Uses the account/region of the current AWS CLI profile (or the CI role).
var env = new Amazon.CDK.Environment
{
    Account = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_ACCOUNT"),
    Region = System.Environment.GetEnvironmentVariable("CDK_DEFAULT_REGION")
};

_ = new ApiStack(app, "OrdersLabApi", new ApiStackProps
{
    LambdaCode = Code.FromAsset(assetPath),
    Env = env,
    Description = "Orders Lab: .NET 10 API on Lambda + HTTP API"
});

// One-time, admin-deployed: lets GitHub Actions assume a deploy role via OIDC.
_ = new GitHubOidcStack(app, "OrdersLabGitHubOidc", new GitHubOidcStackProps
{
    // GitHub "immutable subject" format: owner@ownerId/repo@repoId. A deleted and
    // re-created repo with the same name gets a new id, so it can't reuse this trust.
    // Check with: gh api repos/<owner>/<repo>/actions/oidc/customization/sub
    Repository = "Bravodin@3421781/AWSCDK-interview@1495350521",
    Env = env,
    Description = "Orders Lab: GitHub Actions OIDC deploy role"
});

Tags.Of(app).Add("project", "orders-lab");

app.Synth();
