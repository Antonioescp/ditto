using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ditto.Helpers;
using Ditto.Interfaces;
using Ditto.Models;
using Microsoft.Extensions.Logging;
using System.Linq;

namespace Ditto.Services;

public class TcpService : IService
{
    private readonly ServiceConfiguration _configuration;
    private readonly ILogger<TcpService> _logger;
    private readonly ITemplateProcessor _templateProcessor;
    private readonly ResponsePostProcessorManager? _postProcessorManager;
    private TcpListener? _listener;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _listenerTask;

    public bool IsRunning { get; private set; }
    public string Name => _configuration.Name;

    public TcpService(
        ServiceConfiguration configuration, 
        ILogger<TcpService> logger, 
        ITemplateProcessor templateProcessor,
        ResponsePostProcessorManager? postProcessorManager = null)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _templateProcessor = templateProcessor ?? throw new ArgumentNullException(nameof(templateProcessor));
        _postProcessorManager = postProcessorManager;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (IsRunning)
        {
            _logger.LogWarning("El servicio {ServiceName} ya está en ejecución", Name);
            return;
        }

        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listener = new TcpListener(IPAddress.Any, _configuration.Port);
        
        _listener.Start();
        IsRunning = true;
        
        if (!string.IsNullOrWhiteSpace(_configuration.Description))
        {
            _logger.LogInformation("Servicio TCP '{ServiceName}' iniciado en puerto {Port}\nDescripción: {Description}", 
                Name, _configuration.Port, _configuration.Description);
        }
        else
        {
            _logger.LogInformation("Servicio TCP '{ServiceName}' iniciado en puerto {Port}", 
                Name, _configuration.Port);
        }

        _listenerTask = Task.Run(() => ListenAsync(_cancellationTokenSource.Token), _cancellationTokenSource.Token);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!IsRunning)
        {
            return;
        }

        _cancellationTokenSource?.Cancel();
        _listener?.Stop();
        
        if (_listenerTask != null)
        {
            try
            {
                await _listenerTask;
            }
            catch (OperationCanceledException)
            {
                // Esperado cuando se cancela
            }
        }

        IsRunning = false;
        
        _logger.LogInformation("Servicio TCP '{ServiceName}' detenido", Name);
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        if (_listener == null) return;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync();
                _ = Task.Run(() => HandleClientAsync(client, cancellationToken), cancellationToken);
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogDebug("El listener fue detenido");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al aceptar cliente TCP");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        NetworkStream? stream = null;
        try
        {
            stream = client.GetStream();
            var buffer = new byte[4096];
            var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
            
            if (bytesRead == 0)
            {
                client.Close();
                return;
            }

            var message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
            var clientEndPoint = client.Client.RemoteEndPoint as IPEndPoint;
            
            _logger.LogInformation("=== SOLICITUD TCP RECIBIDA ===\n" +
                "Tipo: TCP\n" +
                "Servicio: {ServiceName}\n" +
                "Cliente: {ClientAddress}\n" +
                "Mensaje: {Message}\n" +
                "================================",
                Name,
                clientEndPoint?.ToString() ?? "unknown",
                message);

            // Encontrar el endpoint que coincide y capturar grupos regex
            var (endpoint, regexMatch) = await FindMatchingEndpointAsync(message, clientEndPoint);
            var hasMatchingEndpoint = endpoint != null;

            if (endpoint == null)
            {
                // Log completo de solicitud sin manejador
                _logger.LogWarning("=== SOLICITUD TCP SIN MANEJADOR ===\n" +
                    "Tipo: TCP\n" +
                    "Servicio: {ServiceName}\n" +
                    "Cliente: {ClientAddress}\n" +
                    "Mensaje: {Message}\n" +
                    "⚠️  No hay endpoints configurados para este servicio\n" +
                    "========================================",
                    Name,
                    clientEndPoint?.ToString() ?? "unknown",
                    message);
                client.Close();
                return;
            }
            
            // Si no había un endpoint que coincidiera específicamente, loguear advertencia
            if (!hasMatchingEndpoint)
            {
                _logger.LogWarning("=== SOLICITUD TCP SIN MANEJADOR ESPECÍFICO ===\n" +
                    "Tipo: TCP\n" +
                    "Servicio: {ServiceName}\n" +
                    "Cliente: {ClientAddress}\n" +
                    "Mensaje: {Message}\n" +
                    "⚠️  No se encontró un endpoint que coincida con el patrón. La respuesta no será manejada.\n" +
                    "========================================",
                    Name,
                    clientEndPoint?.ToString() ?? "unknown",
                    message);
                return;
            }

            // Validar que responseBody y responseBodyFilePath sean mutuamente exclusivos
            if (!EndpointValidator.ValidateResponseBodyExclusivity(endpoint, _logger, "endpoint TCP"))
            {
                client.Close();
                return;
            }

            // Aplicar delay si está configurado
            if (endpoint.DelayMs.HasValue && endpoint.DelayMs.Value > 0)
            {
                await Task.Delay(endpoint.DelayMs.Value, cancellationToken);
            }

            // Crear contexto de la request para Handlebars (incluye grupos de captura regex)
            var requestContext = CreateTcpRequestContext(message, clientEndPoint, endpoint, regexMatch);
            
            // Obtener el body de respuesta
            var responseBodyToProcess = await ResponseFileLoader.GetResponseBodyAsync(endpoint, _logger);
            if (responseBodyToProcess == null && !string.IsNullOrWhiteSpace(endpoint.ResponseBodyFilePath))
            {
                _logger.LogError("No se pudo leer el archivo de respuesta: {FilePath}", endpoint.ResponseBodyFilePath);
                client.Close();
                return;
            }

            if (responseBodyToProcess == null)
            {
                client.Close();
                return;
            }

            // Procesar template con Handlebars
            object processedBody;
            try
            {
                processedBody = ProcessTcpResponse(responseBodyToProcess, requestContext);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al procesar template Handlebars");
                client.Close();
                return;
            }

            // Aplicar post-processors si están disponibles
            if (_postProcessorManager != null)
            {
                try
                {
                    var postProcessorContext = new ResponsePostProcessorContext
                    {
                        ProcessedResponse = processedBody,
                        ServiceType = "TCP",
                        ServiceName = Name,
                        ServiceConfiguration = _configuration,
                        EndpointConfiguration = endpoint,
                        RequestContext = requestContext
                    };
                    
                    processedBody = await _postProcessorManager.ProcessAsync(postProcessorContext);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al ejecutar post-processors");
                    // Continuar con la respuesta original si falla el post-procesamiento
                }
            }

            // Formatear y enviar respuesta
            await SendResponseAsync(stream, processedBody, clientEndPoint, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al manejar cliente TCP");
        }
        finally
        {
            stream?.Close();
            client.Close();
        }
    }

    private async Task<(EndpointConfiguration? endpoint, Match? match)> FindMatchingEndpointAsync(string message, IPEndPoint? clientEndPoint)
    {
        foreach (var endpoint in _configuration.Endpoints)
        {
            if (string.IsNullOrWhiteSpace(endpoint.Pattern))
            {
                continue;
            }

            try
            {
                // Procesar el pattern con Handlebars para permitir usar parámetros
                var processedPattern = PatternProcessor.ProcessPattern(endpoint.Pattern, _configuration, endpoint);
                
                var match = Regex.Match(message, processedPattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    // Crear contexto de solicitud para evaluar condiciones where
                    var requestContext = CreateTcpRequestContext(message, clientEndPoint, endpoint, match);
                    
                    // Evaluar condiciones "where" si están definidas
                    if (WhereConditionEvaluator.Evaluate(endpoint.Where, requestContext))
                    {
                        return (endpoint, match);
                    }
                }
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Patrón regex inválido en endpoint: {Pattern}", endpoint.Pattern);
            }
        }

        return (null, null);
    }

    private Dictionary<string, object> CreateTcpRequestContext(string message, IPEndPoint? clientEndPoint, EndpointConfiguration endpoint, Match? regexMatch = null)
    {
        // Intentar parsear el mensaje como JSON si es posible
        object? parsedMessage = null;
        try
        {
            var jsonElement = JsonSerializer.Deserialize<JsonElement>(message, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            parsedMessage = JsonConverter.ConvertJsonElementToObject(jsonElement);
        }
        catch (JsonException)
        {
            // No es JSON, usar como string
            parsedMessage = message;
        }

        var requestDict = new Dictionary<string, object>
        {
            ["message"] = message,
            ["parsedMessage"] = parsedMessage ?? message,
            ["clientAddress"] = clientEndPoint?.Address?.ToString() ?? "unknown",
            ["clientPort"] = clientEndPoint?.Port ?? 0,
            ["timestamp"] = DateTime.UtcNow.ToString("O")
        };

        // Extraer grupos de captura nombrados del regex si existen
        if (regexMatch != null && regexMatch.Success)
        {
            var capturesDict = RegexCaptureExtractor.ExtractNamedGroups(regexMatch);
            if (capturesDict.Count > 0)
            {
                requestDict["captures"] = capturesDict;
            }
        }

        var context = new Dictionary<string, object>
        {
            ["request"] = requestDict
        };

        // Agregar parámetros hardcodeados (endpoint tiene prioridad sobre servicio)
        var parameters = ParametersHelper.CombineParameters(_configuration, endpoint);
        if (parameters.Count > 0)
        {
            context["params"] = parameters;
        }

        // Agregar información de fecha y hora actual
        foreach (var kvp in DateTimeContextHelper.CreateNowContext())
        {
            context[kvp.Key] = kvp.Value;
        }

        return context;
    }

    /// <summary>
    /// Procesa la respuesta TCP con Handlebars, manejando correctamente strings y objetos.
    /// </summary>
    private object ProcessTcpResponse(object responseBody, Dictionary<string, object> requestContext)
    {
        // Si el responseBody es un string directo, procesarlo como template de texto plano
        if (responseBody is string stringBody)
        {
            try
            {
                // Procesar el string con Handlebars directamente
                var template = HandlebarsDotNet.Handlebars.Compile(stringBody);
                var result = template(requestContext);
                return result;
            }
            catch
            {
                // Si falla el procesamiento, retornar el string original
                return stringBody;
            }
        }

        // Para objetos, usar el procesador de templates normal
        return _templateProcessor.ProcessTemplate(responseBody, requestContext);
    }

    private async Task SendResponseAsync(NetworkStream stream, object processedBody, IPEndPoint? clientEndPoint, CancellationToken cancellationToken)
    {
        // Formatear respuesta
        string responseText;
        if (processedBody is string stringResponse)
        {
            // Si es un string, enviarlo directamente (texto plano)
            // Remover comillas escapadas si Handlebars las agregó
            responseText = UnescapeString(stringResponse);
        }
        else
        {
            // Si es un objeto, serializar como JSON
            responseText = JsonSerializer.Serialize(processedBody, new JsonSerializerOptions
            {
                WriteIndented = false
            });
        }

        // Enviar respuesta
        var responseBytes = Encoding.UTF8.GetBytes(responseText);
        await stream.WriteAsync(responseBytes, 0, responseBytes.Length, cancellationToken);
        
        _logger.LogInformation("=== RESPUESTA TCP ENVIADA ===\n" +
            "Tipo: TCP\n" +
            "Servicio: {ServiceName}\n" +
            "Cliente: {ClientAddress}\n" +
            "Respuesta: {Response}\n" +
            "================================",
            Name,
            clientEndPoint?.ToString() ?? "unknown",
            responseText);
    }

    /// <summary>
    /// Remueve comillas JSON escapadas de un string si las tiene.
    /// Si el string está envuelto en comillas JSON (ej: "\"texto\""), retorna solo el contenido.
    /// </summary>
    private string UnescapeString(string str)
    {
        if (string.IsNullOrEmpty(str))
            return str;

        // Si el string comienza y termina con comillas escapadas, removerlas
        if (str.Length >= 2 && str.StartsWith("\"") && str.EndsWith("\""))
        {
            try
            {
                // Intentar deserializar como JSON string para obtener el valor sin comillas
                var unescaped = JsonSerializer.Deserialize<string>(str);
                return unescaped ?? str;
            }
            catch
            {
                // Si falla, retornar el string original
            }
        }

        return str;
    }
}
