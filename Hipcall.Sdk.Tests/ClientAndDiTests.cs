using System.Net;
using System.Text;
using Hipcall.Sdk.Deneme.Authentication;
using Hipcall.Sdk.Deneme.Client;
using Hipcall.Sdk.Deneme.Client.Models;
using Hipcall.Sdk.Deneme.Configuration;
using Hipcall.Sdk.Deneme.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hipcall.Sdk.Tests;

public class ClientAndDiTests
{
    [Fact]
    public void AddHipcallSdk_WithApiToken_RegistersServicesAndResolvesClient()
    {
        var services = new ServiceCollection();
        services.AddHipcallSdk("permanent_token_123");

        using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();

        var client = scope.ServiceProvider.GetRequiredService<HipcallClient>();
        var tokenStore = scope.ServiceProvider.GetRequiredService<ITokenStore>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<HipcallClientOptions>>().Value;

        Assert.NotNull(client);
        Assert.IsType<InMemoryTokenStore>(tokenStore);
        Assert.Equal("permanent_token_123", options.ApiToken);
    }

    [Fact]
    public void AddHipcallSdk_WithInvalidOptions_FailsOptionsValidation()
    {
        var services = new ServiceCollection();
        services.AddHipcallSdk(_ => { });

        using var sp = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() =>
            sp.GetRequiredService<IOptions<HipcallClientOptions>>().Value);
    }

    [Fact]
    public void AddHipcallSdk_PreservesCustomTokenStore()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITokenStore, CustomTokenStore>();
        services.AddHipcallSdk(o =>
        {
            o.ClientId = "cid";
            o.ClientSecret = "csec";
        });

        using var sp = services.BuildServiceProvider();
        Assert.IsType<CustomTokenStore>(sp.GetRequiredService<ITokenStore>());
    }

    [Fact]
    public async Task HipcallClientCreate_FactorySendsBearerTokenAndParsesEndpoints()
    {
        HttpRequestMessage? lastRequest = null;
        var handler = new StubHandler(req =>
        {
            lastRequest = req;
            var path = req.RequestUri?.AbsolutePath ?? string.Empty;
            var json = path switch
            {
                "/api/v3/ideas" => """{"data":[{"id":15,"title":"Coverage Action"}],"meta":{"count":1,"limit":10,"offset":0}}""",
                "/api/v3/idea-announcements/3/publish" => """{"data":{"id":3,"title":"Release 1.0.6"}}""",
                _ => """{"data":{}}"""
            };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://use.hipcall.com.tr") };
        var client = HipcallClient.Create("factory_token_xyz", httpClient);

        var ideas = await client.Api.V3.Ideas.GetAsync();
        Assert.NotNull(ideas?.Data);
        Assert.Single(ideas.Data);
        Assert.Equal("Coverage Action", ideas.Data[0].Title);
        Assert.Equal("Bearer", lastRequest?.Headers.Authorization?.Scheme);
        Assert.Equal("factory_token_xyz", lastRequest?.Headers.Authorization?.Parameter);

        var published = await client.Api.V3.IdeaAnnouncements[3].Publish.PostAsync(new IdeaPublishRequest { SendEmails = false });
        Assert.NotNull(published?.Data);
        Assert.Equal("/api/v3/idea-announcements/3/publish", lastRequest?.RequestUri?.AbsolutePath);

        var clientFromProvider = HipcallClient.Create(new HipcallTokenProvider("provider_tok"), httpClient);
        Assert.NotNull(clientFromProvider);
    }

    [Fact]
    public void HipcallClientCreate_GuardsNullOrEmptyArguments()
    {
        Assert.Throws<ArgumentException>(() => HipcallClient.Create("   "));
        Assert.Throws<ArgumentNullException>(() => HipcallClient.Create((Microsoft.Kiota.Abstractions.Authentication.IAccessTokenProvider)null!));
    }

    private sealed class CustomTokenStore : ITokenStore
    {
        public Task SaveTokenAsync(OAuthTokenResponse token) => Task.CompletedTask;
        public Task<OAuthTokenResponse?> GetTokenAsync() => Task.FromResult<OAuthTokenResponse?>(null);
        public Task DeleteTokenAsync() => Task.CompletedTask;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
