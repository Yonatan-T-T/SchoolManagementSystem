using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SMS.API.Middleware;

/// <summary>
/// Marks every non-nullable property as `required` in the OpenAPI document so generated clients
/// (openapi-typescript) produce `name: string` instead of `name?: string` for fields the API always returns.
/// </summary>
public class RequireNonNullableSchemaFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema.Properties == null || schema.Properties.Count == 0) return;

        foreach (var (name, property) in schema.Properties)
        {
            if (!property.Nullable)
                schema.Required.Add(name);
        }
    }
}
