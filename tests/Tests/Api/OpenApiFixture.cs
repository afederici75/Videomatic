using System.Text.Json;

namespace Videomatic.Tests.Api;

public sealed class OpenApiFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task The_api_describes_itself_to_anyone_with_a_schema_for_each_response()
    {
        using var client = App.CreateAnonymousClient();

        var description = await client.GetStringAsync("/openapi/v1.json", Cancellation);

        using var document = JsonDocument.Parse(description);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas")
            .EnumerateObject().Select(schema => schema.Name).ToList();
        Assert.Contains("SubmitVideoCommandResponse", schemas);
        Assert.Contains("GetVideoQueryResponse", schemas);
        Assert.Contains("ListVideosQueryItem", schemas);
        Assert.DoesNotContain("Response", schemas);
        Assert.Equal(
            "bearer",
            document.RootElement.GetProperty("components").GetProperty("securitySchemes")
                .GetProperty("Bearer").GetProperty("scheme").GetString());
    }

    [Fact]
    public async Task An_id_is_described_as_a_plain_number()
    {
        using var client = App.CreateAnonymousClient();

        var description = await client.GetStringAsync("/openapi/v1.json", Cancellation);

        using var document = JsonDocument.Parse(description);
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        var id = schemas.GetProperty("GetVideoQueryResponse").GetProperty("properties").GetProperty("id");
        Assert.Equal("integer", id.GetProperty("type").GetString());
    }

    [Fact]
    public async Task The_page_that_shows_it_is_served()
    {
        using var client = App.CreateAnonymousClient();

        var page = await client.GetAsync("/scalar", Cancellation);

        Assert.Equal(System.Net.HttpStatusCode.OK, page.StatusCode);
    }
}
