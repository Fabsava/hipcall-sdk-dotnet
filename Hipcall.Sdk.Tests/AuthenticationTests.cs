using System.Net;
using System.Text;
using Hipcall.Sdk.Deneme.Authentication;
using Hipcall.Sdk.Deneme.Configuration;
using Microsoft.Extensions.Options;

namespace Hipcall.Sdk.Tests;

public class AuthenticationTests
{
    private static readonly Uri HipcallTrUri = new("https://use.hipcall.com.tr/api/v3/profile");
    private static readonly Uri HipcallUkUri = new("https://use.hipcall.com/api/v3/profile");

    [Fact]
    public async Task InMemoryTokenStore_SaveGetDelete_WorksCorrectly()
    {
        var store = new InMemoryTokenStore();
        Assert.Null(await store.GetTokenAsync());

        var token = new OAuthTokenResponse
        {
            AccessToken = "acc_123",
            RefreshToken = "ref_123",
            ExpiresIn = 3600
        };

        await store.SaveTokenAsync(token);
        var loaded = await store.GetTokenAsync();
        Assert.NotNull(loaded);
        Assert.Equal("acc_123", loaded.AccessToken);

        await store.DeleteTokenAsync();
        Assert.Null(await store.GetTokenAsync());
    }

    [Fact]
    public async Task InMemoryTokenStore_SaveNull_ThrowsArgumentNullException()
    {
        var store = new InMemoryTokenStore();
        await Assert.ThrowsAsync<ArgumentNullException>(() => store.SaveTokenAsync(null!));
    }

    [Fact]
    public void OAuthTokenResponse_IsExpired_HandlesValidExpiredAndEmptyTokens()
    {
        var valid = new OAuthTokenResponse
        {
            AccessToken = "valid_token",
            ExpiresIn = 3600,
            ObtainedAt = DateTimeOffset.UtcNow
        };
        Assert.False(valid.IsExpired());
        Assert.True(valid.ExpiresAt > DateTimeOffset.UtcNow);

        var expired = new OAuthTokenResponse
        {
            AccessToken = "old_token",
            ExpiresIn = 30,
            ObtainedAt = DateTimeOffset.UtcNow.AddSeconds(-10)
        };
        Assert.True(expired.IsExpired());
        Assert.False(expired.IsExpired(TimeSpan.Zero));

        var empty = new OAuthTokenResponse
        {
            AccessToken = string.Empty,
            ExpiresIn = 3600
        };
        Assert.True(empty.IsExpired());
    }

    [Fact]
    public async Task HipcallTokenProvider_StaticToken_ReturnsTokenOnlyForAllowedHosts()
    {
        var provider = new HipcallTokenProvider("static_api_token");

        Assert.Equal("static_api_token", await provider.GetAuthorizationTokenAsync(HipcallTrUri));
        Assert.Equal("static_api_token", await provider.GetAuthorizationTokenAsync(HipcallUkUri));
        Assert.Equal(string.Empty, await provider.GetAuthorizationTokenAsync(new Uri("https://evil.example.com/api")));
    }

    [Fact]
    public async Task HipcallTokenProvider_OptionsStaticToken_ReturnsConfiguredToken()
    {
        var options = Options.Create(new HipcallClientOptions { ApiToken = "opt_token_999" });
        var provider = new HipcallTokenProvider(options);

        var token = await provider.GetAuthorizationTokenAsync(HipcallTrUri);
        Assert.Equal("opt_token_999", token);
    }

    [Fact]
    public async Task HipcallTokenProvider_WithoutTokenOrOAuth_ThrowsInvalidOperationException()
    {
        var options = Options.Create(new HipcallClientOptions());
        var provider = new HipcallTokenProvider(options);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GetAuthorizationTokenAsync(HipcallTrUri));
    }

    [Fact]
    public async Task HipcallTokenProvider_OAuthFlow_RefreshesExpiredTokenAndPreservesRefreshToken()
    {
        var store = new InMemoryTokenStore();
        await store.SaveTokenAsync(new OAuthTokenResponse
        {
            AccessToken = "expired_access",
            RefreshToken = "keep_this_refresh",
            ExpiresIn = 10,
            ObtainedAt = DateTimeOffset.UtcNow.AddMinutes(-5)
        });

        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"access_token":"fresh_access","expires_in":3600,"token_type":"Bearer"}""",
                Encoding.UTF8,
                "application/json")
        });

        using var httpClient = new HttpClient(handler);
        var oauthClient = new HipcallOAuthClient(
            httpClient,
            Options.Create(new HipcallClientOptions
            {
                ClientId = "cid",
                ClientSecret = "csec",
                RedirectUri = "https://app.example.com/cb"
            }));

        var provider = new HipcallTokenProvider(store, oauthClient);
        var token = await provider.GetAuthorizationTokenAsync(HipcallTrUri);

        Assert.Equal("fresh_access", token);
        var saved = await store.GetTokenAsync();
        Assert.NotNull(saved);
        Assert.Equal("fresh_access", saved.AccessToken);
        Assert.Equal("keep_this_refresh", saved.RefreshToken);
    }

    [Fact]
    public async Task HipcallTokenProvider_OAuthFlow_ReturnsValidCachedTokenWithoutRefresh()
    {
        var store = new InMemoryTokenStore();
        await store.SaveTokenAsync(new OAuthTokenResponse
        {
            AccessToken = "cached_access",
            RefreshToken = "ref_1",
            ExpiresIn = 3600
        });

        var called = false;
        var handler = new StubHttpHandler(_ =>
        {
            called = true;
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        });

        using var httpClient = new HttpClient(handler);
        var oauthClient = new HipcallOAuthClient(httpClient, Options.Create(new HipcallClientOptions()));
        var provider = new HipcallTokenProvider(store, oauthClient);

        var token = await provider.GetAuthorizationTokenAsync(HipcallTrUri);

        Assert.Equal("cached_access", token);
        Assert.False(called);
    }

    [Fact]
    public async Task HipcallTokenProvider_OAuthFlow_MissingStoredOrRefreshToken_Throws()
    {
        using var httpClient = new HttpClient(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        var oauthClient = new HipcallOAuthClient(httpClient, Options.Create(new HipcallClientOptions()));

        var emptyStore = new InMemoryTokenStore();
        var provider1 = new HipcallTokenProvider(emptyStore, oauthClient);
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider1.GetAuthorizationTokenAsync(HipcallTrUri));

        await emptyStore.SaveTokenAsync(new OAuthTokenResponse
        {
            AccessToken = "expired_no_refresh",
            RefreshToken = null,
            ExpiresIn = 0,
            ObtainedAt = DateTimeOffset.UtcNow.AddMinutes(-10)
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => provider1.GetAuthorizationTokenAsync(HipcallTrUri));
    }

    [Fact]
    public async Task HipcallOAuthClient_ExchangeCode_SucceedsAndHandlesErrors()
    {
        string? capturedBody = null;
        var handler = new StubHttpHandler(req =>
        {
            capturedBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"access_token":"exchanged_tok","refresh_token":"exchanged_ref","expires_in":7200,"token_type":"Bearer"}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });

        using var httpClient = new HttpClient(handler);
        var oauth = new HipcallOAuthClient(
            httpClient,
            Options.Create(new HipcallClientOptions
            {
                ClientId = "my_id",
                ClientSecret = "my_secret",
                RedirectUri = "https://example.com/callback"
            }));

        var result = await oauth.ExchangeCodeAsync("auth_code_123");
        Assert.Equal("exchanged_tok", result.AccessToken);
        Assert.Equal("exchanged_ref", result.RefreshToken);
        Assert.Contains("grant_type=authorization_code", capturedBody);
        Assert.Contains("code=auth_code_123", capturedBody);
    }

    [Fact]
    public async Task HipcallOAuthClient_HttpFailureAndEmptyPayload_ThrowExpectedExceptions()
    {
        using var errorHttp = new HttpClient(new StubHttpHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("""{"error":"invalid_grant"}""", Encoding.UTF8, "application/json")
            }));
        var oauthErr = new HipcallOAuthClient(errorHttp, Options.Create(new HipcallClientOptions()));

        await Assert.ThrowsAsync<HttpRequestException>(() => oauthErr.ExchangeCodeAsync("bad_code"));

        using var emptyHttp = new HttpClient(new StubHttpHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{}""", Encoding.UTF8, "application/json")
            }));
        var oauthEmpty = new HipcallOAuthClient(emptyHttp, Options.Create(new HipcallClientOptions()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => oauthEmpty.RefreshTokenAsync("some_ref"));
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
