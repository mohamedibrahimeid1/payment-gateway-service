using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace PaymentGateway.Api.OpenApi;

public sealed class IdempotencyHeaderOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (!string.Equals(context.ApiDescription.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (context.ApiDescription.RelativePath?.StartsWith("api/payments", StringComparison.OrdinalIgnoreCase) != true)
        {
            return;
        }

        if (context.ApiDescription.RelativePath?.Contains('/') == true
            && context.ApiDescription.RelativePath != "api/payments")
        {
            return;
        }

        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "Idempotency-Key",
            In = ParameterLocation.Header,
            Required = false,
            Schema = new OpenApiSchema { Type = "string" },
            Description = "Optional key that makes create-payment retries safe."
        });
    }
}
