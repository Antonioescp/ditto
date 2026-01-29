using Ditto.Models;

namespace Ditto.Helpers;

public static class ParametersHelper
{
    /// <summary>
    /// Combina los parámetros del servicio y del endpoint, dando prioridad a los del endpoint.
    /// Retorna un diccionario con los parámetros combinados que estará disponible en Handlebars como {{params.key}}.
    /// </summary>
    public static Dictionary<string, object> CombineParameters(ServiceConfiguration serviceConfig, EndpointConfiguration? endpointConfig)
    {
        var combinedParams = new Dictionary<string, object>();

        // Primero agregar parámetros a nivel de servicio
        if (serviceConfig.Parameters != null)
        {
            foreach (var kvp in serviceConfig.Parameters)
            {
                combinedParams[kvp.Key] = kvp.Value;
            }
        }

        // Luego agregar/sobrescribir con parámetros a nivel de endpoint (tienen prioridad)
        if (endpointConfig?.Parameters != null)
        {
            foreach (var kvp in endpointConfig.Parameters)
            {
                combinedParams[kvp.Key] = kvp.Value;
            }
        }

        return combinedParams;
    }
}
