using Ditto.Interfaces;
using Ditto.Models;
using System.Text.Json;

namespace Ditto.Examples;

/// <summary>
/// Ejemplo de un post-processor personalizado que agrega un timestamp a todas las respuestas JSON.
/// </summary>
public class TimestampResponsePostProcessor : IResponsePostProcessor
{
    public Task<object> ProcessAsync(ResponsePostProcessorContext context)
    {
        // Solo procesar respuestas que sean objetos (no strings)
        if (context.ProcessedResponse is not Dictionary<string, object> responseDict)
        {
            // Si no es un diccionario, intentar convertirlo
            if (context.ProcessedResponse is string stringResponse)
            {
                // Intentar parsear como JSON
                try
                {
                    var jsonElement = JsonSerializer.Deserialize<JsonElement>(stringResponse);
                    if (jsonElement.ValueKind == JsonValueKind.Object)
                    {
                        responseDict = JsonSerializer.Deserialize<Dictionary<string, object>>(stringResponse) 
                            ?? new Dictionary<string, object>();
                    }
                    else
                    {
                        // No es un objeto JSON, retornar sin modificar
                        return Task.FromResult<object>(context.ProcessedResponse);
                    }
                }
                catch
                {
                    // No es JSON válido, retornar sin modificar
                    return Task.FromResult<object>(context.ProcessedResponse);
                }
            }
            else
            {
                // No es un tipo que podamos modificar, retornar sin modificar
                return Task.FromResult<object>(context.ProcessedResponse);
            }
        }

        // Agregar timestamp a la respuesta
        responseDict["_processedAt"] = DateTime.UtcNow.ToString("O");
        responseDict["_serviceName"] = context.ServiceName;
        responseDict["_serviceType"] = context.ServiceType;

        return Task.FromResult<object>(responseDict);
    }

    public bool ShouldProcess(string serviceType, string serviceName, EndpointConfiguration? endpoint)
    {
        // Procesar solo servicios REST
        return serviceType.Equals("REST", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Ejemplo de un post-processor que encripta respuestas de servicios específicos.
/// </summary>
public class EncryptionResponsePostProcessor : IResponsePostProcessor
{
    public Task<object> ProcessAsync(ResponsePostProcessorContext context)
    {
        // Ejemplo simplificado: solo agregar un prefijo para indicar que está "encriptado"
        if (context.ProcessedResponse is string stringResponse)
        {
            return Task.FromResult<object>($"[ENCRYPTED]{stringResponse}[/ENCRYPTED]");
        }

        // Para otros tipos, serializar y "encriptar"
        var json = JsonSerializer.Serialize(context.ProcessedResponse);
        return Task.FromResult<object>($"[ENCRYPTED]{json}[/ENCRYPTED]");
    }

    public bool ShouldProcess(string serviceType, string serviceName, EndpointConfiguration? endpoint)
    {
        // Procesar solo servicios COM con nombre que contenga "Secure"
        // Ejemplo: solo procesar servicios que requieren encriptación
        return serviceType.Equals("COM", StringComparison.OrdinalIgnoreCase) 
            && serviceName.Contains("Secure", StringComparison.OrdinalIgnoreCase);
    }
}
