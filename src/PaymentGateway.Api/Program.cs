using System.Text.Json.Serialization;
using Microsoft.OpenApi.Models;
using PaymentGateway.Api.Health;
using PaymentGateway.Api.Hosting;
using PaymentGateway.Api.Middleware;
using PaymentGateway.Api.OpenApi;
using PaymentGateway.Application;
using PaymentGateway.Infrastructure;
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithThreadId()
            .Enrich.WithProperty("Application", "PaymentGateway.Api"));

    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Payment Gateway Service",
            Version = "v1",
            Description = "Sandbox payment gateway integration microservice with CQRS, outbox/inbox messaging, and idempotent APIs."
        });
        options.OperationFilter<IdempotencyHeaderOperationFilter>();
        options.UseInlineDefinitionsForEnums();
    });

    var connectionString = builder.Configuration.GetConnectionString("PaymentGateway")
                           ?? throw new InvalidOperationException("Connection string 'PaymentGateway' is missing.");
    builder.Services.AddHealthChecks()
        .AddNpgSql(connectionString, name: "postgres")
        .AddCheck<RabbitMqHealthCheck>("rabbitmq");

    var app = builder.Build();

    app.UseSerilogRequestLogging();
    app.UseExceptionHandler();

    app.UseSwagger();
    app.UseSwaggerUI();

    app.MapControllers();
    app.MapHealthChecks("/health");
    app.MapHealthChecks("/health/ready");

    await app.MigrateAsync();

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Payment Gateway API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;
