using Ditto.Models;

namespace Ditto.Models;

/// <summary>
/// Contexto que contiene toda la información necesaria para procesar una respuesta.
/// </summary>
public class ResponsePostProcessorContext
{
    /// <summary>
    /// Respuesta procesada con Handlebars (antes del post-procesamiento)
    /// </summary>
    public object ProcessedResponse { get; set; } = null!;
    
    /// <summary>
    /// Tipo de servicio (REST, TCP, SOAP, COM)
    /// </summary>
    public string ServiceType { get; set; } = string.Empty;
    
    /// <summary>
    /// Nombre del servicio
    /// </summary>
    public string ServiceName { get; set; } = string.Empty;
    
    /// <summary>
    /// Configuración del servicio
    /// </summary>
    public ServiceConfiguration ServiceConfiguration { get; set; } = null!;
    
    /// <summary>
    /// Configuración del endpoint que generó esta respuesta
    /// </summary>
    public EndpointConfiguration? EndpointConfiguration { get; set; }
    
    /// <summary>
    /// Contexto de la solicitud original (incluye request, params, now, etc.)
    /// </summary>
    public Dictionary<string, object> RequestContext { get; set; } = new();
    
    /// <summary>
    /// Información adicional que los procesadores pueden usar o modificar
    /// </summary>
    public Dictionary<string, object> Metadata { get; set; } = new();
}
