using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Infrastructure.Http;
using PaymentGateway.Infrastructure.Messaging;
using PaymentGateway.Infrastructure.Messaging.Consumers;
using PaymentGateway.Infrastructure.Options;
using PaymentGateway.Infrastructure.Persistence;
using PaymentGateway.Infrastructure.Providers;
using PaymentGateway.Infrastructure.Providers.Sandbox;
using PaymentGateway.Infrastructure.Security;
using PaymentGateway.Infrastructure.Time;

namespace PaymentGateway.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
        services.Configure<SandboxOptions>(configuration.GetSection(SandboxOptions.SectionName));

        var connectionString = configuration.GetConnectionString("PaymentGateway")
                               ?? throw new InvalidOperationException("Connection string 'PaymentGateway' is missing.");

        services.AddDbContext<PaymentDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PaymentDbContext>());
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<IWebhookEventStore, WebhookEventStore>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IWebhookSignatureVerifier, HmacWebhookSignatureVerifier>();
        services.AddScoped<IIntegrationEventPublisher, MassTransitIntegrationEventPublisher>();

        services.AddScoped<IPaymentProvider, FakeCardProvider>();
        services.AddScoped<IPaymentProvider, FakeWalletProvider>();
        services.AddScoped<IPaymentProviderResolver, PaymentProviderResolver>();

        services.AddHttpClient<ICardSandboxClient, CardSandboxClient>((sp, client) =>
            {
                var sandbox = sp.GetRequiredService<IOptions<SandboxOptions>>().Value;
                client.BaseAddress = new Uri(sandbox.CardBaseUrl);
                client.Timeout = TimeSpan.FromSeconds(sandbox.TimeoutSeconds);
            })
            .AddPolicyHandler(ResiliencePolicies.Retry())
            .AddPolicyHandler(ResiliencePolicies.CircuitBreaker());

        services.AddHttpClient<IWalletSandboxClient, WalletSandboxClient>((sp, client) =>
            {
                var sandbox = sp.GetRequiredService<IOptions<SandboxOptions>>().Value;
                client.BaseAddress = new Uri(sandbox.WalletBaseUrl);
                client.Timeout = TimeSpan.FromSeconds(sandbox.TimeoutSeconds);
            })
            .AddPolicyHandler(ResiliencePolicies.Retry())
            .AddPolicyHandler(ResiliencePolicies.CircuitBreaker());

        services.AddMassTransit(bus =>
        {
            bus.SetKebabCaseEndpointNameFormatter();

            bus.AddConsumer<PaymentCompletedConsumer>();
            bus.AddConsumer<PaymentFailedConsumer>();
            bus.AddConsumer<PaymentRefundedConsumer>();

            bus.AddEntityFrameworkOutbox<PaymentDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.UseBusOutbox();
            });

            bus.UsingRabbitMq((context, cfg) =>
            {
                var rabbit = context.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
                cfg.Host(rabbit.Host, rabbit.Port, rabbit.VirtualHost, host =>
                {
                    host.Username(rabbit.Username);
                    host.Password(rabbit.Password);
                });

                cfg.ReceiveEndpoint("payment-events", endpoint =>
                {
                    endpoint.UseEntityFrameworkOutbox<PaymentDbContext>(context);
                    endpoint.ConfigureConsumer<PaymentCompletedConsumer>(context);
                    endpoint.ConfigureConsumer<PaymentFailedConsumer>(context);
                    endpoint.ConfigureConsumer<PaymentRefundedConsumer>(context);
                });
            });
        });

        return services;
    }
}
