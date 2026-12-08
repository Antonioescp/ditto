using System.Text.Json;
using Ditto.Configuration;
using Ditto.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ditto.Tests;

public class HandlebarsTemplateProcessorTests
{
    private readonly HandlebarsTemplateProcessor _processor = new();

    [Fact]
    public void String_template_is_rendered_as_text()
    {
        var context = new Dictionary<string, object> { ["name"] = "Ditto" };

        Assert.Equal("Hola Ditto", _processor.ProcessTemplate("Hola {{name}}", context));
    }

    [Fact]
    public void Json_template_is_rendered_and_parsed()
    {
        var template = JsonSerializer.Deserialize<JsonElement>("""{ "user": { "id": "{{id}}" } }""");
        var context = new Dictionary<string, object> { ["id"] = "123" };

        var result = _processor.ProcessTemplate(template, context);

        var json = JsonSerializer.Serialize(result);
        Assert.Contains("\"id\":\"123\"", json);
    }

    [Fact]
    public void Null_template_throws()
    {
        Assert.Throws<ArgumentNullException>(() => _processor.ProcessTemplate(null!, new object()));
    }
}

public class JsonConfigurationLoaderTests
{
    private readonly JsonConfigurationLoader _loader = new(NullLogger<JsonConfigurationLoader>.Instance);

    [Fact]
    public async Task Example_services_json_is_valid()
    {
        var path = Path.Combine(FindRepositoryRoot(), "services.json");

        var services = await _loader.LoadAsync(path);

        Assert.NotEmpty(services);
        Assert.All(services, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Type));
            Assert.False(string.IsNullOrWhiteSpace(s.Name));
        });
    }

    [Fact]
    public async Task Missing_file_returns_empty_list()
    {
        var services = await _loader.LoadAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));

        Assert.Empty(services);
    }

    [Fact]
    public async Task Invalid_json_throws()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "{ not json");
            await Assert.ThrowsAsync<InvalidOperationException>(() => _loader.LoadAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Ditto.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio");
    }
}
