using Ditto.Interfaces;
using Ditto.Models;
using Microsoft.Extensions.Logging;

namespace Ditto.Services;

/// <summary>
/// Administrador que coordina la ejecución de múltiples post-processors.
/// Implementa el patrón Chain of Responsibility.
/// </summary>
public class ResponsePostProcessorManager
{
    private readonly IEnumerable<IResponsePostProcessor> _processors;
    private readonly ILogger<ResponsePostProcessorManager> _logger;

    public ResponsePostProcessorManager(
        IEnumerable<IResponsePostProcessor> processors,
        ILogger<ResponsePostProcessorManager> logger)
    {
        _processors = processors ?? Enumerable.Empty<IResponsePostProcessor>();
        _logger = logger;
    }

    /// <summary>
    /// Procesa la respuesta a través de todos los post-processors registrados que deben ejecutarse.
    /// </summary>
    public async Task<object> ProcessAsync(ResponsePostProcessorContext context)
    {
        var result = context.ProcessedResponse;

        // Filtrar procesadores que deben ejecutarse para este servicio/endpoint
        var applicableProcessors = _processors
            .Where(p => p.ShouldProcess(
                context.ServiceType,
                context.ServiceName,
                context.EndpointConfiguration))
            .ToList();

        if (!applicableProcessors.Any())
        {
            return result;
        }

        _logger.LogDebug(
            "Ejecutando {Count} post-processor(s) para servicio {ServiceType} '{ServiceName}'",
            applicableProcessors.Count,
            context.ServiceType,
            context.ServiceName);

        // Ejecutar cada procesador en secuencia
        foreach (var processor in applicableProcessors)
        {
            try
            {
                var processorContext = new ResponsePostProcessorContext
                {
                    ProcessedResponse = result,
                    ServiceType = context.ServiceType,
                    ServiceName = context.ServiceName,
                    ServiceConfiguration = context.ServiceConfiguration,
                    EndpointConfiguration = context.EndpointConfiguration,
                    RequestContext = context.RequestContext,
                    Metadata = new Dictionary<string, object>(context.Metadata)
                };

                result = await processor.ProcessAsync(processorContext);
                
                _logger.LogDebug(
                    "Post-processor {ProcessorType} ejecutado exitosamente",
                    processor.GetType().Name);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error al ejecutar post-processor {ProcessorType} para servicio {ServiceType} '{ServiceName}'",
                    processor.GetType().Name,
                    context.ServiceType,
                    context.ServiceName);
                
                // Continuar con el siguiente procesador en caso de error
                // El resultado anterior se mantiene
            }
        }

        return result;
    }
}
