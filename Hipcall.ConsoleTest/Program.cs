using System.Net;
using System.Text;
using Hipcall.Sdk.Deneme.Authentication;
using Hipcall.Sdk.Deneme.Client;
using Hipcall.Sdk.Deneme.Client.Api.V3.Customer_portal_sessions;
using Hipcall.Sdk.Deneme.Client.Models;
using Hipcall.Sdk.Deneme.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

Console.WriteLine("=== Hipcall SDK Başlatma ve Yeni Endpoint Testleri ===");

// ---------------------------------------------------------------------------------------------
// YÖNTEM 1: Sabit / Kalıcı API Token ile Kullanım (Dependency Injection ile)
// ---------------------------------------------------------------------------------------------
var services = new ServiceCollection();
services.AddHipcallSdk("demo_api_token_here");

using var serviceProvider = services.BuildServiceProvider();
using var scope = serviceProvider.CreateScope();
var diClient = scope.ServiceProvider.GetRequiredService<HipcallClient>();
Console.WriteLine("[1] DI üzerinden kalıcı API Token ile HipcallClient başarıyla başlatıldı!");

// ---------------------------------------------------------------------------------------------
// YÖNTEM 2: DI Olmadan Tek Satırda API Token ile İstemci Oluşturma + Mock HTTP Testleri
// ---------------------------------------------------------------------------------------------
var handler = new MockHipcallHttpMessageHandler();
using var httpClient = new HttpClient(handler)
{
    BaseAddress = new Uri("https://use.hipcall.com.tr")
};

var client = HipcallClient.Create("test_secret_api_token_123", httpClient);
Console.WriteLine("[2] DI olmadan doğrudan HipcallClient.Create ile test istemcisi oluşturuldu!");

int passed = 0;

void AssertTest(string name, bool condition, string? detail = null)
{
    if (!condition)
    {
        throw new InvalidOperationException($"[HATA] {name} başarısız oldu! {detail}");
    }
    passed++;
    Console.WriteLine($"  [OK] {name} {detail}");
}

Console.WriteLine("\n=== Yeni Eklenen API V3 Uç Noktaları Test Ediliyor ===");

// 1. Activities & ActivityTypes
var activityTypes = await client.Api.V3.ActivityTypes.GetAsync();
AssertTest("GET /api/v3/activity-types",
    handler.LastRequest?.Method == HttpMethod.Get &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/activity-types" &&
    activityTypes?.Data?.Count == 1,
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var createdActivity = await client.Api.V3.Activities.PostAsync(new ActivityCreateRequest
{
    Type = "meeting",
    ExternalKey = "ext-meeting-001"
});
AssertTest("POST /api/v3/activities",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/activities" &&
    createdActivity != null,
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var meActivities = await client.Api.V3.Me.Activities.GetAsync();
AssertTest("GET /api/v3/me/activities",
    handler.LastRequest?.Method == HttpMethod.Get &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/me/activities",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var companyActivities = await client.Api.V3.Companies[10].Activities.GetAsync();
AssertTest("GET /api/v3/companies/{company_id}/activities",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/companies/10/activities",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var contactActivities = await client.Api.V3.Contacts[20].Activities.GetAsync();
AssertTest("GET /api/v3/contacts/{contact_id}/activities",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/contacts/20/activities",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var dealActivities = await client.Api.V3.Deals[30].Activities.GetAsync();
AssertTest("GET /api/v3/deals/{deal_id}/activities",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/30/activities",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 2. Brands
var brands = await client.Api.V3.Brands.GetAsync();
AssertTest("GET /api/v3/brands",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/brands" &&
    brands?.Data?.Count == 1 &&
    brands.Data[0].Name == "Hipcall Demo Brand",
    $"-> Brand: {brands?.Data?[0].Name}");

var singleBrand = await client.Api.V3.Brands[1].GetAsync();
AssertTest("GET /api/v3/brands/{id}",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/brands/1" &&
    singleBrand?.Data?.Id == 1,
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 3. Pipelines, Products & ProductCategories
var pipelines = await client.Api.V3.Pipelines.GetAsync();
AssertTest("GET /api/v3/pipelines",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/pipelines" &&
    pipelines?.Data?.Count == 1,
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var productCategories = await client.Api.V3.ProductCategories.GetAsync();
AssertTest("GET /api/v3/product-categories",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/product-categories",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var products = await client.Api.V3.Products.GetAsync();
AssertTest("GET /api/v3/products",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/products",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var singleProduct = await client.Api.V3.Products[99L].GetAsync();
AssertTest("GET /api/v3/products/{id}",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/products/99",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 4. Deals (POST, PATCH, CustomFields, LineItems, Stage, Won, Lost, Reopen, End, PaymentSchedule, Payments)
var createdDeal = await client.Api.V3.Deals.PostAsync(new DealCreateRequest
{
    Name = "Yeni Kurumsal Anlaşma",
    StageId = 5
});
AssertTest("POST /api/v3/deals",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals" &&
    createdDeal != null,
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var updatedDeal = await client.Api.V3.Deals[42].PatchAsync(new DealUpdateRequest
{
    Name = "Güncellenmiş Anlaşma"
});
AssertTest("PATCH /api/v3/deals/{id}",
    handler.LastRequest?.Method == HttpMethod.Patch &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/42",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var dealCustomFields = await client.Api.V3.Deals.CustomFields.GetAsync();
AssertTest("GET /api/v3/deals/custom-fields",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/custom-fields",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var dealPaySchedule = await client.Api.V3.Deals[42].PaymentSchedule.GetAsync();
AssertTest("GET /api/v3/deals/{deal_id}/payment-schedule",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/42/payment-schedule",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var dealPayments = await client.Api.V3.Deals[42].Payments.GetAsync();
AssertTest("GET /api/v3/deals/{deal_id}/payments",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/42/payments",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 5. Payments & Customer Portal Sessions
var allPayments = await client.Api.V3.Payments.GetAsync();
AssertTest("GET /api/v3/payments",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/payments",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var portalSession = await client.Api.V3.Customer_portal_sessions.PostAsync(new Customer_portal_sessionsPostRequestBody
{
    CompanyId = 10
});
AssertTest("POST /api/v3/customer_portal_sessions",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/customer_portal_sessions",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 6. Webhooks & WebhookEventTypes
var webhookEventTypes = await client.Api.V3.WebhookEventTypes.GetAsync();
AssertTest("GET /api/v3/webhook-event-types",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/webhook-event-types",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var webhooks = await client.Api.V3.Webhooks.GetAsync();
AssertTest("GET /api/v3/webhooks",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/webhooks",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var webhookId = Guid.Parse("11111111-2222-3333-4444-555555555555");
var webhookDeliveries = await client.Api.V3.Webhooks[webhookId].Deliveries.GetAsync();
AssertTest("GET /api/v3/webhooks/{webhook_id}/deliveries",
    handler.LastRequest?.RequestUri?.AbsolutePath == $"/api/v3/webhooks/{webhookId}/deliveries",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 7. SIP Connections, Speed Dials, Numbers Offerings & Calls Announcement/Deal
var sipConnections = await client.Api.V3.SipConnections.GetAsync();
AssertTest("GET /api/v3/sip-connections",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/sip-connections",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var speedDials = await client.Api.V3.SpeedDials.GetAsync();
AssertTest("GET /api/v3/speed-dials",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/speed-dials",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var numberOfferings = await client.Api.V3.Numbers.Offerings.GetAsync();
AssertTest("GET /api/v3/numbers/offerings",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/numbers/offerings",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var announcementCall = await client.Api.V3.Calls.Announcement.PostAsync(new AnnouncementCallRequest
{
    CalleeNumber = "+908508850000",
    AudioUrl = "https://example.com/audio.mp3"
});
AssertTest("POST /api/v3/calls/announcement",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/calls/announcement",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 8. Knowledge Base (Contents, Articles, Categories) & Media
var contents = await client.Api.V3.Contents.GetAsync();
AssertTest("GET /api/v3/contents",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/contents",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var kbArticles = await client.Api.V3.Contents[1].Articles.GetAsync();
AssertTest("GET /api/v3/contents/{content_id}/articles",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/contents/1/articles",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var singleArticle = await client.Api.V3.Articles[7].GetAsync();
AssertTest("GET /api/v3/articles/{id}",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/articles/7",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var singleCategory = await client.Api.V3.Categories[3].PatchAsync(new KnowledgeBaseCategoryUpdateRequest
{
    Name = "Güncel Kategori"
});
AssertTest("PATCH /api/v3/categories/{id}",
    handler.LastRequest?.Method == HttpMethod.Patch &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/categories/3",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var mediaList = await client.Api.V3.Media.GetAsync();
AssertTest("GET /api/v3/media",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/media",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 9. Lookup by LinkedIn & Website, App Installations
var lookupLinkedin = await client.Api.V3.Lookup.By_linkedin.GetAsync(q => q.QueryParameters.Url = "https://linkedin.com/in/johndoe");
AssertTest("GET /api/v3/lookup/by_linkedin",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/lookup/by_linkedin",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var lookupWebsite = await client.Api.V3.Lookup.By_website.GetAsync(q => q.QueryParameters.Url = "https://hipcall.com");
AssertTest("GET /api/v3/lookup/by_website",
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/lookup/by_website",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var installId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
var appInstallResp = await client.Api.V3.AppInstallations[installId].Settings.PutAsync(new AppInstallationSettingsRequest());
AssertTest("PUT /api/v3/app-installations/{installation_uuid}/settings",
    handler.LastRequest?.Method == HttpMethod.Put &&
    handler.LastRequest?.RequestUri?.AbsolutePath == $"/api/v3/app-installations/{installId}/settings",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 10. Deals (AutomaticActions, PaymentTerms, LineItems EndEarly & Cancel)
var dealAutoActions = await client.Api.V3.Deals[42].AutomaticActions.PutAsync(new DealAutomaticActionsRequest
{
    Enabled = false,
    Reason = "Ödeme erteleme"
});
AssertTest("PUT /api/v3/deals/{deal_id}/automatic-actions",
    handler.LastRequest?.Method == HttpMethod.Put &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/42/automatic-actions",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var dealPaymentTerms = await client.Api.V3.Deals[42].PaymentTerms.PutAsync(new DealPaymentTermsRequest());
AssertTest("PUT /api/v3/deals/{deal_id}/payment-terms",
    handler.LastRequest?.Method == HttpMethod.Put &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/42/payment-terms",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var endEarlyLine = await client.Api.V3.Deals[42].LineItems[7L].EndEarly.PostAsync(new DealLineEndEarlyRequest
{
    Reason = "Müşteri talebi"
});
AssertTest("POST /api/v3/deals/{id}/line-items/{line_id}/end-early",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/42/line-items/7/end-early",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var cancelEndEarlyLine = await client.Api.V3.Deals[42].LineItems[7L].EndEarly.Cancel.PostAsync(new DealLineEndEarlyCancelRequest());
AssertTest("POST /api/v3/deals/{id}/line-items/{line_id}/end-early/cancel",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/deals/42/line-items/7/end-early/cancel",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

// 11. Ideas & Idea Announcements
var ideas = await client.Api.V3.Ideas.GetAsync();
AssertTest("GET /api/v3/ideas",
    handler.LastRequest?.Method == HttpMethod.Get &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var createdIdea = await client.Api.V3.Ideas.PostAsync(new IdeaCreateRequest
{
    Title = "Yeni Özellik Önerisi"
});
AssertTest("POST /api/v3/ideas",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var singleIdea = await client.Api.V3.Ideas[15].GetAsync();
AssertTest("GET /api/v3/ideas/{id}",
    handler.LastRequest?.Method == HttpMethod.Get &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var updatedIdea = await client.Api.V3.Ideas[15].PatchAsync(new IdeaUpdateRequest
{
    Title = "Güncel Özellik Önerisi"
});
AssertTest("PATCH /api/v3/ideas/{id}",
    handler.LastRequest?.Method == HttpMethod.Patch &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var ideaComment = await client.Api.V3.Ideas[15].Comments.PostAsync(new IdeaCommentRequest());
AssertTest("POST /api/v3/ideas/{id}/comments",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15/comments",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var mergedIdea = await client.Api.V3.Ideas[15].Merge.PostAsync(new IdeaMergeRequest());
AssertTest("POST /api/v3/ideas/{id}/merge",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15/merge",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var statusIdea = await client.Api.V3.Ideas[15].Status.PostAsync(new IdeaStatusRequest());
AssertTest("POST /api/v3/ideas/{id}/status",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15/status",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var linkedTicket = await client.Api.V3.Ideas[15].Tickets.PostAsync(new IdeaTicketLinkRequest());
AssertTest("POST /api/v3/ideas/{id}/tickets",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15/tickets",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var unlinkedTicket = await client.Api.V3.Ideas[15].Tickets[501].DeleteAsync();
AssertTest("DELETE /api/v3/ideas/{id}/tickets/{ticket_id}",
    handler.LastRequest?.Method == HttpMethod.Delete &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15/tickets/501",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var votedIdea = await client.Api.V3.Ideas[15].Votes.PostAsync(new IdeaVoteRequest());
AssertTest("POST /api/v3/ideas/{id}/votes",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/ideas/15/votes",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var announcements = await client.Api.V3.IdeaAnnouncements.GetAsync();
AssertTest("GET /api/v3/idea-announcements",
    handler.LastRequest?.Method == HttpMethod.Get &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/idea-announcements",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var createdAnnouncement = await client.Api.V3.IdeaAnnouncements.PostAsync(new AnnouncementCreateRequest
{
    Title = "Yeni Duyuru"
});
AssertTest("POST /api/v3/idea-announcements",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/idea-announcements",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

var publishedAnnouncement = await client.Api.V3.IdeaAnnouncements[3].Publish.PostAsync(new IdeaPublishRequest
{
    SendEmails = false
});
AssertTest("POST /api/v3/idea-announcements/{id}/publish",
    handler.LastRequest?.Method == HttpMethod.Post &&
    handler.LastRequest?.RequestUri?.AbsolutePath == "/api/v3/idea-announcements/3/publish",
    $"-> Path: {handler.LastRequest?.RequestUri?.AbsolutePath}");

Console.WriteLine($"\n=== TÜM TESTLER BAŞARIYLA GEÇTİ ({passed}/{passed}) ===");

public sealed class MockHipcallHttpMessageHandler : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;

        if (request.Headers.Authorization?.Scheme != "Bearer" ||
            request.Headers.Authorization?.Parameter != "test_secret_api_token_123")
        {
            throw new InvalidOperationException("Authorization Bearer header eksik veya hatalı!");
        }

        var path = request.RequestUri?.AbsolutePath ?? "";
        string json = path switch
        {
            "/api/v3/activity-types" => """{"data":[{"type":"meeting","label":"Toplantı","writable":true,"enabled":true}]}""",
            "/api/v3/brands" => """{"data":[{"id":1,"name":"Hipcall Demo Brand","is_default":true}]}""",
            "/api/v3/brands/1" => """{"data":{"id":1,"name":"Hipcall Demo Brand","is_default":true}}""",
            "/api/v3/pipelines" => """{"data":[{"id":1,"name":"Satış Pipeline"}]}""",
            _ => """{"data":{}}"""
        };

        // Liste dönen genel endpointler için boş dizi içeren data zarfı döndür
        if (json == """{"data":{}}""" && request.Method == HttpMethod.Get &&
            (path.EndsWith("/activities") || path.EndsWith("/products") || path.EndsWith("/product-categories") ||
             path.EndsWith("/custom-fields") || path.EndsWith("/payments") || path.EndsWith("/webhooks") ||
             path.EndsWith("/webhook-event-types") || path.EndsWith("/deliveries") || path.EndsWith("/sip-connections") ||
             path.EndsWith("/speed-dials") || path.EndsWith("/offerings") || path.EndsWith("/contents") ||
             path.EndsWith("/articles") || path.EndsWith("/media") || path.EndsWith("/ideas") ||
             path.EndsWith("/idea-announcements")))
        {
            json = """{"data":[],"meta":{"count":0,"limit":10,"offset":0}}""";
        }

        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        return Task.FromResult(response);
    }
}
