using Amazon.CDK;
using Amazon.CDK.AWS.IAM;
using Constructs;

namespace Infra.Stacks;

public sealed class GitHubOidcStackProps : StackProps
{
    /// <summary>
    /// Repository part of the OIDC "sub" claim allowed to assume the deploy role:
    /// "owner/repo", or "owner@ownerId/repo@repoId" when the repo uses GitHub's immutable subject format.
    /// </summary>
    public required string Repository { get; init; }

    /// <summary>GitHub environment the deploy job runs in (part of the OIDC "sub" claim).</summary>
    public string Environment { get; init; } = "production";
}

/// <summary>
/// Lets GitHub Actions deploy to this account without long-lived access keys.
/// GitHub issues a short-lived OIDC token per job; AWS STS trades it for
/// temporary credentials of <see cref="DeployRole"/>, but only for this repo
/// and this GitHub environment.
///
/// Deployed once by an admin (chicken-and-egg: the pipeline can't create the
/// role it needs to log in). The pipeline then deploys only the app stacks.
/// </summary>
public sealed class GitHubOidcStack : Stack
{
    public const string DeployRoleName = "github-deploy-orders-lab";

    public Role DeployRole { get; }

    public GitHubOidcStack(Construct scope, string id, GitHubOidcStackProps props) : base(scope, id, props)
    {
        var provider = new OidcProviderNative(this, "GitHubOidc", new OidcProviderNativeProps
        {
            Url = "https://token.actions.githubusercontent.com",
            ClientIds = ["sts.amazonaws.com"]
        });

        DeployRole = new Role(this, "DeployRole", new RoleProps
        {
            RoleName = DeployRoleName,
            Description = $"Assumed by GitHub Actions ({props.Repository}, env {props.Environment}) to run cdk deploy",
            MaxSessionDuration = Duration.Hours(1),
            AssumedBy = new WebIdentityPrincipal(provider.OidcProviderArn, new Dictionary<string, object>
            {
                ["StringEquals"] = new Dictionary<string, object>
                {
                    ["token.actions.githubusercontent.com:aud"] = "sts.amazonaws.com",
                    ["token.actions.githubusercontent.com:sub"] =
                        $"repo:{props.Repository}:environment:{props.Environment}"
                }
            })
        });

        // Least privilege: the pipeline gets no direct AWS permissions. It may only
        // assume the roles created by `cdk bootstrap` (deploy, file publishing,
        // lookup), which already hold exactly what `cdk deploy` needs.
        DeployRole.AddToPolicy(new PolicyStatement(new PolicyStatementProps
        {
            Actions = ["sts:AssumeRole"],
            Resources = [$"arn:{Aws.PARTITION}:iam::{Account}:role/cdk-hnb659fds-*-{Account}-{Region}"]
        }));

        _ = new CfnOutput(this, "DeployRoleArn", new CfnOutputProps
        {
            Value = DeployRole.RoleArn,
            Description = "Use as role-to-assume in the GitHub Actions workflow"
        });
    }
}
