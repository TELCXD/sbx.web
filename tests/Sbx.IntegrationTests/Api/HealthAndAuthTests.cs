using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Sbx.IntegrationTests.Fixtures;

namespace Sbx.IntegrationTests.Api;

[Collection(SbxWebCollection.Name)]
public sealed class HealthAndAuthTests
{
    private readonly SbxWebAppFactory factory;

    public HealthAndAuthTests(SbxWebAppFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("\"OK\"", (await response.Content.ReadAsStringAsync()).Trim());
    }

    [Fact]
    public async Task LoginPage_IsAnonymousAndRendersForm()
    {
        // Arrange
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/login");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Inicio de sesión", html);
        Assert.Contains("Input.UserName", html);
        Assert.Contains("Input.Password", html);
    }

    [Fact]
    public async Task ProtectedPage_WithoutSession_RedirectsToLogin()
    {
        // Arrange
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        // Act
        var response = await client.GetAsync("/productos");

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task SignOut_RedirectsToLogin()
    {
        // Arrange
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        // Act
        var response = await client.GetAsync("/auth/signout");

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login", response.Headers.Location?.OriginalString);
    }
}
