using Amazon.CDK;
using Amazon.CDK.AWS.Apigatewayv2;
using Amazon.CDK.AwsApigatewayv2Integrations;
using Amazon.CDK.AWS.CloudWatch;
using Amazon.CDK.AWS.Lambda;
using Amazon.CDK.AWS.Logs;
using Constructs;

namespace Infra.Constructs;

public sealed class DotnetLambdaApiProps
{
    /// <summary>Deployment package (output of `dotnet publish`).</summary>
    public required Code Code { get; init; }

    /// <summary>For executable assemblies using AddAWSLambdaHosting, the handler is the assembly name.</summary>
    public required string Handler { get; init; }

    public double MemorySize { get; init; } = 512;
    public Duration Timeout { get; init; } = Duration.Seconds(15);
    public IDictionary<string, string>? Environment { get; init; }

    /// <summary>Steady-state requests per second allowed by API Gateway before throttling (429).</summary>
    public double ThrottleRateLimit { get; init; } = 10;
    public double ThrottleBurstLimit { get; init; } = 20;
}

/// <summary>
/// L3 construct: an opinionated ".NET API on Lambda behind an HTTP API" with
/// logging, tracing, throttling and an error alarm baked in.
/// This mirrors how a platform/cloud team ships templates: app teams get the
/// guardrails for free and only pass what's specific to their service.
/// </summary>
public sealed class DotnetLambdaApi : Construct
{
    public Function Function { get; }
    public HttpApi Api { get; }
    public string Url { get; }
    public Alarm ErrorsAlarm { get; }

    public DotnetLambdaApi(Construct scope, string id, DotnetLambdaApiProps props) : base(scope, id)
    {
        // Explicit log group: we own the retention and it's deleted with the stack.
        var logGroup = new LogGroup(this, "Logs", new LogGroupProps
        {
            Retention = RetentionDays.TWO_WEEKS,
            RemovalPolicy = RemovalPolicy.DESTROY
        });

        Function = new Function(this, "Function", new FunctionProps
        {
            Runtime = Runtime.DOTNET_10,
            Architecture = Architecture.ARM_64, // Graviton: ~20% cheaper per GB-second than x86
            Handler = props.Handler,
            Code = props.Code,
            MemorySize = props.MemorySize, // memory also scales CPU, which matters for .NET cold starts
            Timeout = props.Timeout,
            Tracing = Tracing.ACTIVE,      // X-Ray
            LoggingFormat = LoggingFormat.JSON,
            LogGroup = logGroup,
            Environment = props.Environment
        });

        Api = new HttpApi(this, "HttpApi", new HttpApiProps
        {
            DefaultIntegration = new HttpLambdaIntegration("LambdaIntegration", Function),
            CreateDefaultStage = false
        });

        // Own the $default stage so we can throttle it: protects both the
        // service and the bill from a runaway client.
        var stage = new HttpStage(this, "DefaultStage", new HttpStageProps
        {
            HttpApi = Api,
            StageName = "$default",
            AutoDeploy = true,
            Throttle = new ThrottleSettings
            {
                RateLimit = props.ThrottleRateLimit,
                BurstLimit = props.ThrottleBurstLimit
            }
        });
        Url = stage.Url;

        ErrorsAlarm = Function
            .MetricErrors(new MetricOptions { Period = Duration.Minutes(5) })
            .CreateAlarm(this, "ErrorsAlarm", new CreateAlarmOptions
            {
                AlarmDescription = "Lambda function is throwing unhandled errors",
                Threshold = 1,
                EvaluationPeriods = 1,
                ComparisonOperator = ComparisonOperator.GREATER_THAN_OR_EQUAL_TO_THRESHOLD,
                TreatMissingData = TreatMissingData.NOT_BREACHING
            });
    }
}
