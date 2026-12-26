using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Infrastructure.Security;

namespace PaymentGateway.IntegrationTests;

[CollectionDefinition(nameof(ApiCollection))]
public sealed class ApiCollection : ICollectionFixture<PaymentGatewayApiFactory>;

[Collection(nameof(ApiCollection))]
public sealed class PaymentsApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly PaymentGatewayApiFactory _factory;
    private readonly HttpClient _client;

    public PaymentsApiTests(PaymentGatewayApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateSandboxAwareClient();
    }

    [Fact]
    public async Task Health_endpoint_returns_success()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Create_capture_and_get_card_payment()
    {
        var created = await CreatePaymentAsync(captureImmediately: true, method: "Card", token: "tok_visa");

        created.Status.Should().Be(PaymentStatus.Captured);
        created.ProviderName.Should().Be("FakeCard");
        created.ProviderTransactionId.Should().NotBeNullOrWhiteSpace();

        var fetched = await _client.GetFromJsonAsync<PaymentDto>($"/api/payments/{created.Id}", JsonOptions);
        fetched.Should().NotBeNull();
        fetched!.Id.Should().Be(created.Id);
        fetched.Status.Should().Be(PaymentStatus.Captured);
    }

    [Fact]
    public async Task Wallet_authorize_then_capture_then_refund()
    {
        var authorized = await CreatePaymentAsync(captureImmediately: false, method: "Wallet", token: "wallet_ok");
        authorized.Status.Should().Be(PaymentStatus.Authorized);

        var captureResponse = await _client.PostAsync($"/api/payments/{authorized.Id}/capture", null);
        captureResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var captured = await captureResponse.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        captured!.Status.Should().Be(PaymentStatus.Captured);

        var refundResponse = await _client.PostAsJsonAsync($"/api/payments/{authorized.Id}/refund", new { amount = 5.00m });
        refundResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var refunded = await refundResponse.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        refunded!.Status.Should().Be(PaymentStatus.PartiallyRefunded);
        refunded.RefundedAmount.Should().Be(5.00m);
    }

    [Fact]
    public async Task Declined_card_token_marks_payment_failed()
    {
        var created = await CreatePaymentAsync(captureImmediately: true, method: "Card", token: "tok_decline");

        created.Status.Should().Be(PaymentStatus.Failed);
        created.FailureReason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Idempotency_key_replays_the_original_response()
    {
        var payload = NewPayload(true, "Card", "tok_visa");
        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
        {
            Content = JsonContent.Create(payload)
        };
        firstRequest.Headers.Add("Idempotency-Key", "idem-123");

        using var secondRequest = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
        {
            Content = JsonContent.Create(payload)
        };
        secondRequest.Headers.Add("Idempotency-Key", "idem-123");

        var first = await _client.SendAsync(firstRequest);
        var second = await _client.SendAsync(secondRequest);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Created);

        var firstDto = await first.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        var secondDto = await second.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        secondDto!.Id.Should().Be(firstDto!.Id);
    }

    [Fact]
    public async Task List_payments_supports_status_filter()
    {
        await CreatePaymentAsync(true, "Card", "tok_visa");

        var page = await _client.GetFromJsonAsync<PagedResult<PaymentDto>>("/api/payments?status=Captured&page=1&pageSize=10", JsonOptions);

        page.Should().NotBeNull();
        page!.Items.Should().NotBeEmpty();
        page.Items.Should().OnlyContain(p => p.Status == PaymentStatus.Captured);
    }

    [Fact]
    public async Task Webhook_with_valid_signature_captures_authorized_payment_and_is_idempotent()
    {
        var payment = await CreatePaymentAsync(false, "Card", "tok_visa");

        var body = JsonSerializer.Serialize(new
        {
            eventId = $"evt_{payment.Id:N}",
            eventType = "payment.captured",
            paymentId = payment.Id,
            providerTransactionId = payment.ProviderTransactionId,
            status = "captured"
        });

        var signature = "sha256=" + HmacWebhookSignatureVerifier.ComputeHex("sandbox-card-webhook-secret", body);

        using var first = SignedWebhook("FakeCard", body, signature);
        var firstResponse = await _client.SendAsync(first);
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var updated = await _client.GetFromJsonAsync<PaymentDto>($"/api/payments/{payment.Id}", JsonOptions);
        updated!.Status.Should().Be(PaymentStatus.Captured);

        using var second = SignedWebhook("FakeCard", body, signature);
        var secondResponse = await _client.SendAsync(second);
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var duplicatePayload = await secondResponse.Content.ReadFromJsonAsync<JsonElement>();
        duplicatePayload.GetProperty("duplicate").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Webhook_with_invalid_signature_is_rejected()
    {
        using var request = SignedWebhook("FakeCard", """{"eventId":"evt_bad","eventType":"payment.captured"}""", "sha256=deadbeef");
        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unknown_payment_returns_problem_details()
    {
        var response = await _client.GetAsync($"/api/payments/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    private async Task<PaymentDto> CreatePaymentAsync(bool captureImmediately, string method, string token)
    {
        var response = await _client.PostAsJsonAsync("/api/payments", NewPayload(captureImmediately, method, token));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await response.Content.ReadFromJsonAsync<PaymentDto>(JsonOptions);
        dto.Should().NotBeNull();
        return dto!;
    }

    private static object NewPayload(bool captureImmediately, string method, string token) => new
    {
        merchantReference = $"ORD-{Guid.NewGuid():N}"[..16],
        amount = 25.00m,
        currency = "USD",
        method,
        paymentToken = token,
        customerEmail = "buyer@example.com",
        captureImmediately
    };

    private static HttpRequestMessage SignedWebhook(string provider, string body, string signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/webhooks/{provider}")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-Webhook-Signature", signature);
        return request;
    }
}
