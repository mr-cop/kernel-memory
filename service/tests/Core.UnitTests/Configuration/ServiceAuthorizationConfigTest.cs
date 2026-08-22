// Copyright (c) Microsoft. All rights reserved.

using Microsoft.KernelMemory.Configuration;

namespace Microsoft.KM.Core.UnitTests.Configuration;

[Trait("Category", "UnitTest")]
public class ServiceAuthorizationConfigTest
{
    private const string Key1 = "11111111111111111111111111111111";
    private const string Key2 = "22222222222222222222222222222222";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("development-local")]
    public void ItRejectsDisabledAuthenticationOutsideDevelopment(string? environmentName)
    {
        var target = new ServiceAuthorizationConfig
        {
            Enabled = false,
            AllowUnauthenticatedDevelopment = true,
        };

        Assert.Throws<ConfigurationException>(() => target.ValidateForWebService(environmentName));
    }

    [Fact]
    public void ItRejectsImplicitDevelopmentBypass()
    {
        var target = new ServiceAuthorizationConfig { Enabled = false };

        Assert.Throws<ConfigurationException>(() => target.ValidateForWebService("Development"));
    }

    [Fact]
    public void ItAllowsExplicitDevelopmentBypass()
    {
        var target = new ServiceAuthorizationConfig
        {
            Enabled = false,
            AllowUnauthenticatedDevelopment = true,
        };

        target.ValidateForWebService("Development");
    }

    [Fact]
    public void ItEnablesAuthenticationByDefault()
    {
        Assert.True(new ServiceAuthorizationConfig().Enabled);
    }

    [Theory]
    [InlineData(Key1, true)]
    [InlineData(Key2, true)]
    [InlineData("33333333333333333333333333333333", false)]
    [InlineData("1", false)]
    [InlineData("", false)]
    public void ItValidatesAccessKeys(string presentedKey, bool expected)
    {
        var target = CreateEnabledConfig();

        Assert.Equal(expected, target.IsAccessKeyValid(presentedKey));
    }

    [Fact]
    public void ItRejectsOversizedAndMalformedAccessKeys()
    {
        var target = CreateEnabledConfig();

        Assert.False(target.IsAccessKeyValid(new string('1', 4096)));
        Assert.False(target.IsAccessKeyValid(Key1 + "," + Key2));
    }

    [Fact]
    public void ItRejectsARevokedAccessKey()
    {
        var target = CreateEnabledConfig();
        string revokedKey = target.AccessKey1;
        target.AccessKey1 = "44444444444444444444444444444444";

        Assert.False(target.IsAccessKeyValid(revokedKey));
    }

    private static ServiceAuthorizationConfig CreateEnabledConfig()
    {
        return new ServiceAuthorizationConfig
        {
            Enabled = true,
            AccessKey1 = Key1,
            AccessKey2 = Key2,
        };
    }
}
