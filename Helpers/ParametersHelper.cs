using System.Text.Json;
using Ditto.Models;

namespace Ditto.Helpers;

public static class ParametersHelper
{
    /// <summary>
    /// Combina los parámetros del servicio y del endpoint, dando prioridad a los del endpoint.
    /// Retorna un diccionario con los parámetros combinados que estará disponible en Handlebars como {{params.key}}.
    /// Convierte recursivamente JsonElement a diccionarios para soportar objetos anidados.
    /// </summary>
    public static Dictionary<string, object> CombineParameters(ServiceConfiguration serviceConfig, EndpointConfiguration? endpointConfig)
    {
        var combinedParams = new Dictionary<string, object>();

        // Primero agregar parámetros a nivel de servicio
        if (serviceConfig.Parameters != null)
        {
            foreach (var kvp in serviceConfig.Parameters)
            {
                combinedParams[kvp.Key] = ConvertParameterValue(kvp.Value);
            }
        }

        // Luego agregar/sobrescribir con parámetros a nivel de endpoint (tienen prioridad)
        if (endpointConfig?.Parameters != null)
        {
            foreach (var kvp in endpointConfig.Parameters)
            {
                combinedParams[kvp.Key] = ConvertParameterValue(kvp.Value);
            }
        }

        return combinedParams;
    }

    /// <summary>
    /// Convierte un valor de parámetro, convirtiendo JsonElement a diccionarios recursivamente
    /// para que Handlebars pueda acceder a propiedades anidadas.
    /// </summary>
    private static object ConvertParameterValue(object? value)
    {
        if (value == null)
            return null!;

        // Si es un JsonElement, convertirlo recursivamente a diccionario/lista
        if (value is JsonElement jsonElement)
        {
            return JsonConverter.ConvertJsonElementToObject(jsonElement);
        }

        // Si es un diccionario, convertir recursivamente sus valores
        if (value is Dictionary<string, object> dict)
        {
            var convertedDict = new Dictionary<string, object>();
            foreach (var kvp in dict)
            {
                convertedDict[kvp.Key] = ConvertParameterValue(kvp.Value);
            }
            return convertedDict;
        }

        // Si es una lista, convertir recursivamente sus elementos
        if (value is System.Collections.IEnumerable enumerable && !(value is string))
        {
            var convertedList = new List<object>();
            foreach (var item in enumerable)
            {
                convertedList.Add(ConvertParameterValue(item));
            }
            return convertedList;
        }

        // Para otros tipos (string, int, bool, etc.), retornar tal cual
        return value;
    }
}
