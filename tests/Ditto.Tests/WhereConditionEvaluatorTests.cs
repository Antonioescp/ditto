using System.Text.Json;
using Ditto.Helpers;

namespace Ditto.Tests;

public class WhereConditionEvaluatorTests
{
    private static Dictionary<string, object> RestContext(
        Dictionary<string, string>? headers = null,
        Dictionary<string, string>? query = null,
        object? body = null) =>
        new()
        {
            ["request"] = new Dictionary<string, object>
            {
                ["method"] = "POST",
                ["path"] = "/soap/service",
                ["headers"] = headers ?? new Dictionary<string, string>(),
                ["query"] = query ?? new Dictionary<string, string>(),
                ["body"] = body ?? new Dictionary<string, object>()
            }
        };

    private static Dictionary<string, object> TcpContext(string message) =>
        new()
        {
            ["request"] = new Dictionary<string, object>
            {
                ["message"] = message
            }
        };

    private static JsonElement Where(string json) => JsonSerializer.Deserialize<JsonElement>(json);

    [Fact]
    public void Null_where_always_matches()
    {
        Assert.True(WhereConditionEvaluator.Evaluate(null, RestContext()));
    }

    [Fact]
    public void Equals_on_header_is_case_insensitive_for_key_and_value()
    {
        var context = RestContext(headers: new() { ["SOAPAction"] = "http://example.com/GetUser" });
        var where = Where("""{ "request.headers": { "soapaction": { "equals": "HTTP://EXAMPLE.COM/GETUSER" } } }""");

        Assert.True(WhereConditionEvaluator.Evaluate(where, context));
    }

    [Fact]
    public void Equals_on_header_fails_when_value_differs()
    {
        var context = RestContext(headers: new() { ["SOAPAction"] = "http://example.com/GetProduct" });
        var where = Where("""{ "request.headers": { "SOAPAction": { "equals": "http://example.com/GetUser" } } }""");

        Assert.False(WhereConditionEvaluator.Evaluate(where, context));
    }

    [Fact]
    public void Missing_field_does_not_match()
    {
        var where = Where("""{ "request.headers": { "Authorization": { "startsWith": "Bearer " } } }""");

        Assert.False(WhereConditionEvaluator.Evaluate(where, RestContext()));
    }

    [Fact]
    public void Dotted_path_to_scalar_supports_operators()
    {
        var context = RestContext(headers: new() { ["SOAPAction"] = "http://example.com/Service/Info" });
        var where = Where("""{ "request.headers.SOAPAction": { "contains": "/Service/Info" } }""");

        Assert.True(WhereConditionEvaluator.Evaluate(where, context));
    }

    [Fact]
    public void All_conditions_must_match()
    {
        var context = RestContext(
            headers: new() { ["Authorization"] = "Bearer abc" },
            query: new() { ["role"] = "user" });
        var where = Where("""
            {
              "request.headers": { "Authorization": { "startsWith": "Bearer " } },
              "request.query": { "role": { "equals": "admin" } }
            }
            """);

        Assert.False(WhereConditionEvaluator.Evaluate(where, context));
    }

    [Fact]
    public void Nested_request_syntax_is_supported()
    {
        var context = RestContext(headers: new() { ["SOAPAction"] = "SomeValue" });
        var where = Where("""{ "request": { "headers": { "SOAPAction": { "equals": "SomeValue" } } } }""");

        Assert.True(WhereConditionEvaluator.Evaluate(where, context));
    }

    [Theory]
    [InlineData("""{ "request.message": { "startsWith": "CMD:" } }""", "CMD:PING", true)]
    [InlineData("""{ "request.message": { "startsWith": "CMD:" } }""", "QUERY:PING", false)]
    [InlineData("""{ "request.message": { "endsWith": "END" } }""", "DATA END", true)]
    [InlineData("""{ "request.message": { "contains": "query" } }""", "A QUERY HERE", true)]
    [InlineData("""{ "request.message": { "regex": "^\\d{4}$" } }""", "1234", true)]
    [InlineData("""{ "request.message": { "regex": "^\\d{4}$" } }""", "12345", false)]
    [InlineData("""{ "request.message": { "regex": "([" } }""", "anything", false)]
    public void Operators_on_tcp_message(string whereJson, string message, bool expected)
    {
        Assert.Equal(expected, WhereConditionEvaluator.Evaluate(Where(whereJson), TcpContext(message)));
    }

    [Fact]
    public void Body_json_fields_can_be_filtered()
    {
        var body = JsonSerializer.Deserialize<JsonElement>("""{ "user": { "role": "admin" } }""");
        var context = RestContext(body: body);
        var where = Where("""{ "request.body.user.role": { "equals": "admin" } }""");

        Assert.True(WhereConditionEvaluator.Evaluate(where, context));
    }
}
