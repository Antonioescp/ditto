using Ditto.Models;
using HandlebarsDotNet;

namespace Ditto.Helpers;

public static class PatternProcessor
{
    /// <summary>
    /// Procesa un patrón (pattern, path, etc.) usando Handlebars con los parámetros de configuración.
    /// Esto permite usar parámetros hardcodeados en los patrones de matching.
    /// </summary>
    public static string ProcessPattern(string? pattern, ServiceConfiguration serviceConfig, EndpointConfiguration? endpointConfig = null)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return pattern ?? string.Empty;

        try
        {
            // Crear contexto con parámetros (endpoint tiene prioridad sobre servicio)
            var context = new Dictionary<string, object>();
            
            var parameters = ParametersHelper.CombineParameters(serviceConfig, endpointConfig);
            if (parameters.Count > 0)
            {
                context["params"] = parameters;
            }

            // Compilar y procesar el template
            var template = Handlebars.Compile(pattern);
            var processedPattern = template(context);

            return processedPattern;
        }
        catch (Exception)
        {
            // Si hay error al procesar, devolver el pattern original
            return pattern;
        }
    }
}
