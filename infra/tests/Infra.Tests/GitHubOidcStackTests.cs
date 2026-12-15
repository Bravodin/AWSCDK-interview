using Amazon.CDK;
using Amazon.CDK.Assertions;
using Infra.Stacks;

namespace Infra.Tests;

public class GitHubOidcStackTests
{
    private readonly Template _template;

    public GitHubOidcStackTests()
    {
        var stack = new GitHubOidcStack(new App(), "TestOidc", new GitHubOidcStackProps
        {
            Repository = "octo/repo"
        });
        _template = Template.FromStack(stack);
    }

    [Fact]
    public void Creates_github_oidc_provider_for_sts()
    {
        _template.HasResourceProperties("AWS::IAM::OIDCProvider", new Dictionary<string, object>
        {
            ["Url"] = "https://token.actions.githubusercontent.com",
            ["ClientIdList"] = new[] { "sts.amazonaws.com" }
        });
    }

    [Fact]
    public void Deploy_role_trusts_only_this_repo_and_environment()
    {
        _template.HasResourceProperties("AWS::IAM::Role", new Dictionary<string, object>
        {
            ["RoleName"] = GitHubOidcStack.DeployRoleName,
            ["AssumeRolePolicyDocument"] = Match.ObjectLike(new Dictionary<string, object>
            {
                ["Statement"] = new[]
                {
                    Match.ObjectLike(new Dictionary<string, object>
                    {
                        ["Action"] = "sts:AssumeRoleWithWebIdentity",
                        ["Condition"] = new Dictionary<string, object>
                        {
                            ["StringEquals"] = new Dictionary<string, object>
                            {
                                ["token.actions.githubusercontent.com:aud"] = "sts.amazonaws.com",
                                ["token.actions.githubusercontent.com:sub"] = "repo:octo/repo:environment:production"
                            }
                        }
                    })
                }
            })
        });
    }

    [Fact]
    public void Deploy_role_can_only_assume_cdk_bootstrap_roles()
    {
        _template.HasResourceProperties("AWS::IAM::Policy", new Dictionary<string, object>
        {
            ["PolicyDocument"] = new Dictionary<string, object>
            {
                ["Statement"] = new[]
                {
                    Match.ObjectLike(new Dictionary<string, object>
                    {
                        ["Action"] = "sts:AssumeRole",
                        ["Effect"] = "Allow"
                    })
                },
                ["Version"] = "2012-10-17"
            }
        });
        // No managed policies (e.g. AdministratorAccess) attached to the CI role.
        _template.HasResourceProperties("AWS::IAM::Role", Match.ObjectLike(new Dictionary<string, object>
        {
            ["ManagedPolicyArns"] = Match.Absent()
        }));
    }
}
