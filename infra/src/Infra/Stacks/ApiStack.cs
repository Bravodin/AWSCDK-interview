using Amazon.CDK;
using Amazon.CDK.AWS.Lambda;
using Constructs;
using Infra.Constructs;

namespace Infra.Stacks;

public sealed class ApiStackProps : StackProps
{
    public required Code LambdaCode { get; init; }
}

public sealed class ApiStack : Stack
{
    public DotnetLambdaApi OrdersApi { get; }

    public ApiStack(Construct scope, string id, ApiStackProps props) : base(scope, id, props)
    {
        OrdersApi = new DotnetLambdaApi(this, "OrdersApi", new DotnetLambdaApiProps
        {
            Code = props.LambdaCode,
            Handler = "OrdersApi",
            Environment = new Dictionary<string, string>
            {
                ["ASPNETCORE_ENVIRONMENT"] = "Production"
            }
        });

        _ = new CfnOutput(this, "ApiUrl", new CfnOutputProps
        {
            Value = OrdersApi.Url,
            Description = "Base URL of the Orders API (append /swagger for the UI)"
        });
    }
}
