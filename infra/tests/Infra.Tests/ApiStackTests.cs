using Amazon.CDK;
using Amazon.CDK.Assertions;
using Amazon.CDK.AWS.Lambda;
using Infra.Stacks;

namespace Infra.Tests;

/// <summary>
/// Synthesizes the stack in memory and asserts on the CloudFormation template.
/// No AWS account needed: this is how infra changes get reviewed in CI.
/// </summary>
public class ApiStackTests : IDisposable
{
    private readonly string _fakeAssetDir;
    private readonly Template _template;

    public ApiStackTests()
    {
        _fakeAssetDir = Directory.CreateTempSubdirectory("orders-lab-asset").FullName;
        File.WriteAllText(Path.Combine(_fakeAssetDir, "OrdersApi.dll"), "fake");

        var app = new App();
        var stack = new ApiStack(app, "TestStack", new ApiStackProps
        {
            LambdaCode = Code.FromAsset(_fakeAssetDir)
        });
        _template = Template.FromStack(stack);
    }

    [Fact]
    public void Lambda_uses_dotnet10_on_arm64_with_tracing_and_json_logs()
    {
        _template.ResourceCountIs("AWS::Lambda::Function", 1);
        _template.HasResourceProperties("AWS::Lambda::Function", new Dictionary<string, object>
        {
            ["Runtime"] = "dotnet10",
            ["Handler"] = "OrdersApi",
            ["Architectures"] = new[] { "arm64" },
            ["MemorySize"] = 512,
            ["Timeout"] = 15,
            ["TracingConfig"] = new Dictionary<string, object> { ["Mode"] = "Active" },
            ["LoggingConfig"] = Match.ObjectLike(new Dictionary<string, object> { ["LogFormat"] = "JSON" })
        });
    }

    [Fact]
    public void Log_group_has_two_week_retention_and_is_deleted_with_stack()
    {
        _template.HasResource("AWS::Logs::LogGroup", new Dictionary<string, object>
        {
            ["Properties"] = new Dictionary<string, object> { ["RetentionInDays"] = 14 },
            ["DeletionPolicy"] = "Delete"
        });
    }

    [Fact]
    public void Lambda_role_can_only_be_assumed_by_lambda()
    {
        _template.HasResourceProperties("AWS::IAM::Role", new Dictionary<string, object>
        {
            ["AssumeRolePolicyDocument"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["Statement"] = new[]
                {
                    Match.ObjectLike(new Dictionary<string, object>
                    {
                        ["Action"] = "sts:AssumeRole",
                        ["Principal"] = new Dictionary<string, object> { ["Service"] = "lambda.amazonaws.com" }
                    })
                }
            })
        });
    }

    [Fact]
    public void Http_api_default_stage_is_throttled()
    {
        _template.ResourceCountIs("AWS::ApiGatewayV2::Api", 1);
        _template.HasResourceProperties("AWS::ApiGatewayV2::Stage", new Dictionary<string, object>
        {
            ["StageName"] = "$default",
            ["AutoDeploy"] = true,
            ["DefaultRouteSettings"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["ThrottlingRateLimit"] = 10,
                ["ThrottlingBurstLimit"] = 20
            })
        });
    }

    [Fact]
    public void Errors_alarm_fires_on_first_error()
    {
        _template.HasResourceProperties("AWS::CloudWatch::Alarm", new Dictionary<string, object>
        {
            ["MetricName"] = "Errors",
            ["Namespace"] = "AWS/Lambda",
            ["Threshold"] = 1,
            ["TreatMissingData"] = "notBreaching"
        });
    }

    [Fact]
    public void Exposes_api_url_output()
    {
        _template.HasOutput("ApiUrl", Match.AnyValue());
    }

    public void Dispose()
    {
        try { Directory.Delete(_fakeAssetDir, recursive: true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }
}
