using System.Text.Json;
using System.Text.RegularExpressions;
using Ditto.Models;

namespace Ditto.Helpers;

/// <summary>
/// Evalúa condiciones "where" para determinar si una solicitud coincide con un endpoint.
/// Soporta sintaxis flexible basada en el contexto de la solicitud.
/// </summary>
public static class WhereConditionEvaluator
{
    /// <summary>
    /// Evalúa si una solicitud cumple con las condiciones especificadas.
    /// </summary>
    /// <param name="where">Condiciones a evaluar (puede ser null, WhereCondition, o Dictionary)</param>
    /// <param name="requestContext">Contexto completo de la solicitud (request.headers, request.query, request.body, etc.)</param>
    /// <returns>True si la solicitud cumple todas las condiciones</returns>
    public static bool Evaluate(object? where, Dictionary<string, object> requestContext)
    {
        if (where == null)
            return true; // Sin condiciones = siempre coincide

        // Convertir where a JsonElement para procesarlo
        JsonElement whereElement;
        if (where is JsonElement jsonElement)
        {
            whereElement = jsonElement;
        }
        else
        {
            var json = JsonSerializer.Serialize(where);
            whereElement = JsonSerializer.Deserialize<JsonElement>(json);
        }

        if (whereElement.ValueKind != JsonValueKind.Object)
            return true; // Si no es un objeto, no hay condiciones que evaluar

        // Evaluar cada condición en el objeto where
        foreach (var property in whereElement.EnumerateObject())
        {
            var path = property.Name; // Ej: "request.headers", "request.query", "request"
            var condition = property.Value;

            if (!EvaluateCondition(path, condition, requestContext))
                return false;
        }

        return true;
    }

    private static bool EvaluateCondition(string path, JsonElement condition, Dictionary<string, object> requestContext)
    {
        // Normalizar la ruta: "request.headers" o "request" -> "headers"
        string normalizedPath;
        Dictionary<string, object> contextToSearch;

        if (path.StartsWith("request.", StringComparison.OrdinalIgnoreCase))
        {
            normalizedPath = path.Substring("request.".Length);
            // Si el path empieza con "request.", buscar dentro de requestContext["request"]
            if (requestContext.TryGetValue("request", out var requestObj) &&
                requestObj is Dictionary<string, object> requestDict)
            {
                contextToSearch = requestDict;
            }
            else
            {
                return false; // No hay objeto "request" en el contexto
            }
        }
        else if (path.Equals("request", StringComparison.OrdinalIgnoreCase))
        {
            // Si es "request", la condición debe ser un objeto con sub-rutas (headers, query, body...)
            // que se buscan dentro de requestContext["request"]
            return requestContext.TryGetValue("request", out var nestedRequestObj) &&
                   nestedRequestObj is Dictionary<string, object> nestedRequestDict &&
                   EvaluateNestedCondition(condition, nestedRequestDict);
        }
        else
        {
            normalizedPath = path;
            contextToSearch = requestContext;
        }

        // Obtener el valor del contexto según la ruta
        var contextValue = GetContextValue(normalizedPath, contextToSearch);

        // Evaluar la condición contra el valor del contexto
        return EvaluateConditionValue(condition, contextValue);
    }

    private static bool EvaluateNestedCondition(JsonElement condition, Dictionary<string, object> requestContext)
    {
        // Si la condición es un objeto, evaluar cada propiedad como una sub-ruta
        if (condition.ValueKind != JsonValueKind.Object)
            return false;

        foreach (var property in condition.EnumerateObject())
        {
            var subPath = property.Name; // Ej: "headers", "query", "body"
            var subCondition = property.Value;

            var contextValue = GetContextValue(subPath, requestContext);
            if (!EvaluateConditionValue(subCondition, contextValue))
                return false;
        }

        return true;
    }

    private static object? GetContextValue(string path, Dictionary<string, object> requestContext)
    {
        // Dividir la ruta por puntos para navegar por el contexto
        var parts = path.Split('.');
        object? current = requestContext;

        foreach (var part in parts)
        {
            if (current == null)
                return null;

            if (TryGetValueFromDictionary(current, part, out var nextValue))
            {
                current = nextValue;
            }
            else if (current is JsonElement jsonElement)
            {
                // Si es JsonElement, intentar acceder como objeto
                if (jsonElement.ValueKind == JsonValueKind.Object && jsonElement.TryGetProperty(part, out var prop))
                {
                    current = ConvertJsonElementToObject(prop);
                }
                else
                {
                    return null;
                }
            }
            else
            {
                return null;
            }
        }

        return current;
    }

    /// <summary>
    /// Obtiene un valor de un diccionario por clave (case-insensitive).
    /// Soporta Dictionary&lt;string, object&gt; y Dictionary&lt;string, string&gt; (p. ej. headers).
    /// </summary>
    private static bool TryGetValueFromDictionary(object dict, string key, out object? value)
    {
        value = null;
        if (dict is Dictionary<string, object> dictObj)
        {
            var matchingKey = dictObj.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (matchingKey == null)
                return false;
            value = dictObj[matchingKey];
            return true;
        }
        if (dict is Dictionary<string, string> dictStr)
        {
            var matchingKey = dictStr.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (matchingKey == null)
                return false;
            value = dictStr[matchingKey];
            return true;
        }
        return false;
    }

    private static object? ConvertJsonElementToObject(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetInt64(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            JsonValueKind.Array => element.EnumerateArray().Select(ConvertJsonElementToObject).ToList(),
            JsonValueKind.Object => element.EnumerateObject()
                .ToDictionary(p => p.Name, p => ConvertJsonElementToObject(p.Value)),
            _ => element.ToString()
        };
    }

    private static bool EvaluateConditionValue(JsonElement condition, object? contextValue)
    {
        // Si la condición es un objeto
        if (condition.ValueKind == JsonValueKind.Object)
        {
            var conditionProps = condition.EnumerateObject().ToList();
            var knownOperators = new[] { "equals", "equal", "contains", "regex", "startswith", "endswith" };
            var allKeysAreOperators = conditionProps.Count > 0 && conditionProps.All(p =>
                knownOperators.Contains(p.Name.ToLowerInvariant()));

            // Si todas las claves son operadores (equals, contains, etc.), aplicar al valor escalar
            // Ej: path "request.headers.SOAPAction" con condición { "equals": "http://..." }
            if (allKeysAreOperators)
            {
                return EvaluateFieldOperators(condition, contextValue);
            }

            // Si no, es un objeto de campos: cada propiedad es un nombre de campo con su operador
            // Ej: { "SOAPAction": { "equals": "SomeAction" } } sobre contextValue = headers dict
            if (contextValue is not Dictionary<string, object> && contextValue is not Dictionary<string, string>)
                return false;

            foreach (var fieldCondition in condition.EnumerateObject())
            {
                var fieldName = fieldCondition.Name;
                var fieldOperators = fieldCondition.Value;

                if (!TryGetValueFromDictionary(contextValue!, fieldName, out var contextFieldValue))
                    return false; // Campo no encontrado

                if (!EvaluateFieldOperators(fieldOperators, contextFieldValue))
                    return false;
            }

            return true;
        }

        // Si la condición es un valor directo, comparar directamente
        var conditionValue = ConvertJsonElementToObject(condition);
        return CompareValues(conditionValue, contextValue);
    }

    private static bool EvaluateFieldOperators(JsonElement fieldOperators, object? contextFieldValue)
    {
        if (fieldOperators.ValueKind != JsonValueKind.Object)
        {
            // Si no es un objeto, comparar directamente
            var expectedValue = ConvertJsonElementToObject(fieldOperators);
            return CompareValues(expectedValue, contextFieldValue);
        }

        // Evaluar cada operador
        foreach (var op in fieldOperators.EnumerateObject())
        {
            var operatorName = op.Name.ToLowerInvariant();
            var operatorValue = ConvertJsonElementToObject(op.Value);

            switch (operatorName)
            {
                case "equals":
                case "equal":
                    if (!CompareValues(operatorValue, contextFieldValue, exact: true))
                        return false;
                    break;

                case "contains":
                    if (!ContainsValue(contextFieldValue, operatorValue))
                        return false;
                    break;

                case "regex":
                    if (!MatchesRegex(contextFieldValue, operatorValue))
                        return false;
                    break;

                case "startswith":
                    if (!StartsWithValue(contextFieldValue, operatorValue))
                        return false;
                    break;

                case "endswith":
                    if (!EndsWithValue(contextFieldValue, operatorValue))
                        return false;
                    break;

                default:
                    // Operador desconocido, ignorar
                    break;
            }
        }

        return true;
    }

    private static bool CompareValues(object? expected, object? actual, bool exact = false)
    {
        if (expected == null && actual == null)
            return true;

        if (expected == null || actual == null)
            return false;

        // Convertir a string para comparación
        var expectedStr = expected.ToString() ?? string.Empty;
        var actualStr = actual.ToString() ?? string.Empty;

        if (exact)
        {
            return string.Equals(expectedStr, actualStr, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(expectedStr, actualStr, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsValue(object? contextValue, object? expectedValue)
    {
        if (contextValue == null || expectedValue == null)
            return false;

        var contextStr = contextValue.ToString() ?? string.Empty;
        var expectedStr = expectedValue.ToString() ?? string.Empty;

        return contextStr.Contains(expectedStr, StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesRegex(object? contextValue, object? pattern)
    {
        if (contextValue == null || pattern == null)
            return false;

        var contextStr = contextValue.ToString() ?? string.Empty;
        var patternStr = pattern.ToString() ?? string.Empty;

        try
        {
            return Regex.IsMatch(contextStr, patternStr);
        }
        catch
        {
            return false;
        }
    }

    private static bool StartsWithValue(object? contextValue, object? expectedValue)
    {
        if (contextValue == null || expectedValue == null)
            return false;

        var contextStr = contextValue.ToString() ?? string.Empty;
        var expectedStr = expectedValue.ToString() ?? string.Empty;

        return contextStr.StartsWith(expectedStr, StringComparison.OrdinalIgnoreCase);
    }

    private static bool EndsWithValue(object? contextValue, object? expectedValue)
    {
        if (contextValue == null || expectedValue == null)
            return false;

        var contextStr = contextValue.ToString() ?? string.Empty;
        var expectedStr = expectedValue.ToString() ?? string.Empty;

        return contextStr.EndsWith(expectedStr, StringComparison.OrdinalIgnoreCase);
    }
}
