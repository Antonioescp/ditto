using System.Text.Json;
using System.Text.RegularExpressions;
using Ditto.Helpers;
using Ditto.Models;

namespace Ditto.Tests;

public class PatternProcessorTests
{
    [Fact]
    public void Replaces_service_parameters()
    {
        var service = new ServiceConfiguration
        {
            Parameters = new() { ["prefix"] = "CMD" }
        };

        Assert.Equal("^CMD:\\d+$", PatternProcessor.ProcessPattern("^{{params.prefix}}:\\d+$", service));
    }

    [Fact]
    public void Endpoint_parameters_override_service_parameters()
    {
        var service = new ServiceConfiguration { Parameters = new() { ["code"] = "00" } };
        var endpoint = new EndpointConfiguration { Parameters = new() { ["code"] = "05" } };

        Assert.Equal("05", PatternProcessor.ProcessPattern("{{params.code}}", service, endpoint));
    }

    [Fact]
    public void Nested_json_parameters_are_accessible()
    {
        var op = JsonSerializer.Deserialize<JsonElement>("""{ "read": "R01" }""");
        var service = new ServiceConfiguration { Parameters = new() { ["op"] = op } };

        Assert.Equal("R01", PatternProcessor.ProcessPattern("{{params.op.read}}", service));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("/api/users", "/api/users")]
    public void Patterns_without_templates_are_returned_as_is(string? pattern, string expected)
    {
        Assert.Equal(expected, PatternProcessor.ProcessPattern(pattern, new ServiceConfiguration()));
    }
}

public class RegexCaptureExtractorTests
{
    [Fact]
    public void Extracts_named_groups_only()
    {
        var match = Regex.Match("ID:42-NAME:ditto", @"ID:(?<id>\d+)-NAME:(?<name>\w+)");

        var captures = RegexCaptureExtractor.ExtractNamedGroups(match);

        Assert.Equal(2, captures.Count);
        Assert.Equal("42", captures["id"]);
        Assert.Equal("ditto", captures["name"]);
    }

    [Fact]
    public void Falls_back_to_numbered_groups()
    {
        var match = Regex.Match("A-B", @"(\w)-(\w)");

        var captures = RegexCaptureExtractor.ExtractNamedGroups(match);

        Assert.Equal("A", captures["group1"]);
        Assert.Equal("B", captures["group2"]);
    }
}

public class DateTimeContextHelperTests
{
    [Fact]
    public void Time_fields_are_zero_padded()
    {
        var now = (Dictionary<string, object>)DateTimeContextHelper.CreateNowContext()["now"];

        Assert.Matches(@"^\d{4}$", (string)now["timeHHMM"]);
        Assert.Matches(@"^\d{6}$", (string)now["timeHHMMSS"]);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", (string)now["date"]);
    }
}

public class ResponseFileLoaderTests
{
    [Fact]
    public void Json_content_is_parsed()
    {
        var result = ResponseFileLoader.ParseResponseFileContent("""{ "ok": true }""");

        Assert.IsType<JsonElement>(result);
    }

    [Fact]
    public void Plain_text_content_is_returned_as_string()
    {
        Assert.Equal("HELLO", ResponseFileLoader.ParseResponseFileContent("HELLO"));
    }

    [Fact]
    public void Empty_content_returns_null()
    {
        Assert.Null(ResponseFileLoader.ParseResponseFileContent("   "));
    }
}
