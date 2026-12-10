using NSwag;

namespace Irma.Api.Tests.Contract;

/// <summary>Validates real API responses against contracts/openapi.yaml.</summary>
public static class ContractAssert
{
    private static readonly Lazy<OpenApiDocument> Document = new(() =>
        OpenApiYamlDocument.FromFileAsync(Path.Combine(AppContext.BaseDirectory, "contracts", "openapi.yaml"))
            .GetAwaiter().GetResult());

    /// <summary>The named component schema, for asserting on the contract's shape itself.</summary>
    public static NJsonSchema.JsonSchema Schema(string name) => Document.Value.Components.Schemas[name].ActualSchema;

    /// <param name="path">Path template as written in the contract, e.g. "/personnel/{id}".</param>
    public static void ResponseConforms(string path, string method, int status, string json)
    {
        var operation = Document.Value.Paths[path][method.ToLowerInvariant()];
        var response = operation.Responses[status.ToString()].ActualResponse;
        var schema = response.Content.Values.Single().Schema.ActualSchema;

        var errors = schema.Validate(json);
        Assert.True(
            errors.Count == 0,
            $"{method} {path} {status} does not match the contract: " +
            string.Join("; ", errors.Select(e => $"{e.Path}: {e.Kind}")) + $"\nBody: {json}");
    }
}
