using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PaymentGateway.Infrastructure.Providers.Sandbox;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace PaymentGateway.IntegrationTests;

public sealed class PaymentGatewayApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("payment_gateway")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:3.13-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await _rabbit.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbit.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.UseSetting("ConnectionStrings:PaymentGateway", _postgres.GetConnectionString());
        builder.UseSetting("RabbitMq:Host", _rabbit.Hostname);
        builder.UseSetting("RabbitMq:Port", _rabbit.GetMappedPublicPort(5672).ToString());
        builder.UseSetting("RabbitMq:Username", "guest");
        builder.UseSetting("RabbitMq:Password", "guest");
        builder.UseSetting("RabbitMq:VirtualHost", "/");
        builder.UseSetting("Sandbox:CardBaseUrl", "http://localhost");
        builder.UseSetting("Sandbox:WalletBaseUrl", "http://localhost");
        builder.UseSetting("Sandbox:CardWebhookSecret", "sandbox-card-webhook-secret");
        builder.UseSetting("Sandbox:WalletWebhookSecret", "sandbox-wallet-webhook-secret");

        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient<ICardSandboxClient, CardSandboxClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler())
                .ConfigureHttpClient(client => client.BaseAddress = new Uri("http://localhost"));

            services.AddHttpClient<IWalletSandboxClient, WalletSandboxClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler())
                .ConfigureHttpClient(client => client.BaseAddress = new Uri("http://localhost"));
        });
    }

    public HttpClient CreateSandboxAwareClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        client.BaseAddress = new Uri("http://localhost");
        return client;
    }
}
