using Ditto.Models;

namespace Ditto.Interfaces;

/// <summary>
/// Interfaz para procesadores personalizados que pueden modificar las respuestas
/// después de que se hayan procesado con Handlebars.
/// </summary>
public interface IResponsePostProcessor
{
    /// <summary>
    /// Procesa la respuesta después de que se haya generado con Handlebars.
    /// </summary>
    /// <param name="context">Contexto que contiene información sobre la respuesta, servicio, endpoint, etc.</param>
    /// <returns>La respuesta procesada (puede ser modificada o la misma)</returns>
    Task<object> ProcessAsync(ResponsePostProcessorContext context);
    
    /// <summary>
    /// Determina si este procesador debe ejecutarse para el servicio/endpoint dado.
    /// </summary>
    /// <param name="serviceType">Tipo de servicio (REST, TCP, SOAP, COM)</param>
    /// <param name="serviceName">Nombre del servicio</param>
    /// <param name="endpoint">Configuración del endpoint (puede ser null)</param>
    /// <returns>True si este procesador debe ejecutarse, false en caso contrario</returns>
    bool ShouldProcess(string serviceType, string serviceName, EndpointConfiguration? endpoint);
}
