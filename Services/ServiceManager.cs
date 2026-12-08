using Ditto.Interfaces;
using Microsoft.Extensions.Logging;

namespace Ditto.Services;

public class ServiceManager
{
    private readonly List<IService> _services;
    private readonly ILogger<ServiceManager> _logger;

    public ServiceManager(ILogger<ServiceManager> logger)
    {
        _services = new List<IService>();
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void RegisterService(IService service)
    {
        if (service == null)
            throw new ArgumentNullException(nameof(service));

        _services.Add(service);
    }

    public async Task StartAllAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Iniciando {Count} servicios...", _services.Count);

        // Un servicio que no arranca (por ejemplo, su puerto lo ocupa otro proceso) no debe tumbar a los demás.
        var tasks = _services.Select(service => StartServiceAsync(service, cancellationToken));
        var started = await Task.WhenAll(tasks);
        var failed = started.Count(ok => !ok);

        if (failed == 0)
        {
            _logger.LogInformation("Todos los servicios han sido iniciados");
        }
        else
        {
            _logger.LogWarning("Se iniciaron {Started} de {Count} servicios; {Failed} no pudieron iniciar (ver errores arriba)",
                _services.Count - failed, _services.Count, failed);
        }
    }

    private async Task<bool> StartServiceAsync(IService service, CancellationToken cancellationToken)
    {
        try
        {
            await service.StartAsync(cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "No se pudo iniciar el servicio '{ServiceName}': {Message}", service.Name, ex.Message);
            return false;
        }
    }

    public async Task StopAllAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Deteniendo {Count} servicios...", _services.Count);

        var tasks = _services.Select(service => service.StopAsync(cancellationToken));
        await Task.WhenAll(tasks);

        _logger.LogInformation("Todos los servicios han sido detenidos");
    }
}
