using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Ditto.Helpers;
using Ditto.Interfaces;
using Ditto.Models;
using Microsoft.Extensions.Logging;

namespace Ditto.Services;

public class SoapService : IService
{
    private readonly ServiceConfiguration _configuration;
    private readonly ILogger<SoapService> _logger;
    private readonly ITemplateProcessor _templateProcessor;
    private readonly ResponsePostProcessorManager? _postProcessorManager;
    private HttpListener? _listener;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _listenerTask;

    public bool IsRunning { get; private set; }
    public string Name => _configuration.Name;

    public SoapService(
        ServiceConfiguration configuration, 
        ILogger<SoapService> logger, 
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
        _listener = new HttpListener();
        
        // Agregar prefijos para localhost y 127.0.0.1 para aceptar ambos
        _listener.Prefixes.Add($"http://localhost:{_configuration.Port}/");
        _listener.Prefixes.Add($"http://127.0.0.1:{_configuration.Port}/");
        
        _listener.Start();
        IsRunning = true;
        
        if (!string.IsNullOrWhiteSpace(_configuration.Description))
        {
            _logger.LogInformation("Servicio SOAP '{ServiceName}' iniciado en http://localhost:{Port}\nDescripción: {Description}", 
                Name, _configuration.Port, _configuration.Description);
        }
        else
        {
            _logger.LogInformation("Servicio SOAP '{ServiceName}' iniciado en http://localhost:{Port}", 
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

        _listener?.Close();
        IsRunning = false;
        
        _logger.LogInformation("Servicio SOAP '{ServiceName}' detenido", Name);
    }

    private async Task ListenAsync(CancellationToken cancellationToken)
    {
        if (_listener == null) return;

        while (!cancellationToken.IsCancellationRequested && _listener.IsListening)
        {
            try
            {
                var context = await _listener.GetContextAsync();
                _ = Task.Run(() => ProcessRequestAsync(context, cancellationToken), cancellationToken);
            }
            catch (HttpListenerException ex) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogDebug("El listener fue detenido: {Message}", ex.Message);
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener contexto del listener");
            }
        }
    }

    private async Task ProcessRequestAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;
        var response = context.Response;

        try
        {
            // Leer body de la solicitud antes de procesar
            var requestBody = await ReadRequestBodyAsync(request);
            var requestBodyText = requestBody != null
                ? (requestBody is string str ? str : JsonSerializer.Serialize(requestBody, new JsonSerializerOptions { WriteIndented = true }))
                : "(vacío)";

            // Log completo de la solicitud
            var requestHeaders = ExtractHeaders(request);
            var queryParams = ExtractQueryParameters(request.Url);
            
            _logger.LogInformation("=== SOLICITUD SOAP RECIBIDA ===\n" +
                "Tipo: SOAP\n" +
                "Servicio: {ServiceName}\n" +
                "Método: {Method}\n" +
                "Path: {Path}\n" +
                "Query: {Query}\n" +
                "Headers: {Headers}\n" +
                "Body: {Body}\n" +
                "================================",
                Name,
                request.HttpMethod,
                request.Url?.PathAndQuery ?? string.Empty,
                queryParams.Count > 0 ? JsonSerializer.Serialize(queryParams) : "(ninguno)",
                JsonSerializer.Serialize(requestHeaders),
                requestBodyText);

            var endpoint = await FindMatchingEndpointAsync(request, requestBody);
            if (endpoint == null)
            {
                response.StatusCode = 404;
                response.Close();
                
                // Listar endpoints configurados para ayudar en el debugging
                var configuredEndpoints = _configuration.Endpoints.Select(e => 
                {
                    var epPath = PatternProcessor.ProcessPattern(e.Path, _configuration, e);
                    var epMethod = PatternProcessor.ProcessPattern(e.Method, _configuration, e);
                    return $"  - Path: {epPath}, Method: {epMethod}";
                }).ToList();
                
                var endpointsInfo = configuredEndpoints.Count > 0 
                    ? string.Join("\n", configuredEndpoints)
                    : "  (ningún endpoint configurado)";
                
                // Log completo de solicitud sin manejador
                _logger.LogWarning("=== SOLICITUD SOAP SIN MANEJADOR ===\n" +
                    "Tipo: SOAP\n" +
                    "Servicio: {ServiceName}\n" +
                    "Método solicitado: {Method}\n" +
                    "Path solicitado: {Path}\n" +
                    "Query: {Query}\n" +
                    "Headers: {Headers}\n" +
                    "Body: {Body}\n" +
                    "⚠️  No se encontró un endpoint que coincida con esta solicitud\n" +
                    "Endpoints configurados:\n{Endpoints}\n" +
                    "========================================",
                    Name,
                    request.HttpMethod,
                    request.Url?.AbsolutePath ?? string.Empty,
                    queryParams.Count > 0 ? JsonSerializer.Serialize(queryParams) : "(ninguno)",
                    JsonSerializer.Serialize(requestHeaders),
                    requestBodyText,
                    endpointsInfo);
                return;
            }

            // Aplicar delay si está configurado
            if (endpoint.DelayMs.HasValue && endpoint.DelayMs.Value > 0)
            {
                await Task.Delay(endpoint.DelayMs.Value, cancellationToken);
            }

            // Configurar respuesta
            response.StatusCode = endpoint.StatusCode;

            // Agregar headers (si no hay Content-Type, usar text/xml por defecto para SOAP)
            var hasContentType = false;
            foreach (var header in endpoint.Headers)
            {
                response.Headers.Add(header.Key, header.Value);
                if (header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                {
                    hasContentType = true;
                }
            }

            // Si no se especificó Content-Type, usar text/xml por defecto para SOAP
            if (!hasContentType)
            {
                response.ContentType = "text/xml; charset=utf-8";
            }

            // Validar que responseBody y responseBodyFilePath sean mutuamente exclusivos
            if (!EndpointValidator.ValidateResponseBodyExclusivity(endpoint, _logger, $"endpoint {endpoint.Path}"))
            {
                response.StatusCode = 500;
                response.Close();
                return;
            }

            // Obtener body de respuesta
            var responseBodyToProcess = await ResponseFileLoader.GetResponseBodyAsync(endpoint, _logger);
            if (responseBodyToProcess == null && !string.IsNullOrWhiteSpace(endpoint.ResponseBodyFilePath))
            {
                response.StatusCode = 500;
                response.Close();
                return;
            }

            string responseText = string.Empty;
            if (responseBodyToProcess != null)
            {
                // Crear contexto de la request para Handlebars (usar body ya leído)
                var requestContext = await CreateRequestContext(request, endpoint, requestBody);
                
                // Procesar template con Handlebars
                object processedBody;
                try
                {
                    processedBody = _templateProcessor.ProcessTemplate(responseBodyToProcess, requestContext);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error al procesar template Handlebars");
                    response.StatusCode = 500;
                    response.Close();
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
                            ServiceType = "SOAP",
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
                
                // Serializar respuesta
                if (processedBody is string stringResponse)
                {
                    // Si es un string, asumir que es XML y enviarlo directamente
                    responseText = stringResponse;
                }
                else
                {
                    // Si es un objeto, serializar como JSON (Handlebars puede generar objetos)
                    responseText = JsonSerializer.Serialize(processedBody, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
                }
                
                var buffer = Encoding.UTF8.GetBytes(responseText);
                response.ContentLength64 = buffer.Length;
                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length, cancellationToken);
            }

            response.Close();
            
            // Log completo de la respuesta
            var responseHeaders = endpoint.Headers;
            _logger.LogInformation("=== RESPUESTA SOAP ENVIADA ===\n" +
                "Tipo: SOAP\n" +
                "Servicio: {ServiceName}\n" +
                "Método: {Method}\n" +
                "Path: {Path}\n" +
                "StatusCode: {StatusCode}\n" +
                "Headers: {Headers}\n" +
                "Body: {Body}\n" +
                "================================",
                Name,
                request.HttpMethod,
                request.Url?.PathAndQuery ?? string.Empty,
                endpoint.StatusCode,
                JsonSerializer.Serialize(responseHeaders),
                responseText);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al procesar la solicitud SOAP");
            response.StatusCode = 500;
            response.Close();
        }
    }

    private async Task<EndpointConfiguration?> FindMatchingEndpointAsync(HttpListenerRequest request, object? requestBody = null)
    {
        var requestPath = request.Url?.AbsolutePath ?? string.Empty;
        var requestMethod = request.HttpMethod;
        
        // Crear contexto de solicitud para evaluar condiciones where
        var requestContext = await CreateRequestContext(request, new EndpointConfiguration(), requestBody);

        return _configuration.Endpoints.FirstOrDefault(e =>
        {
            // Procesar el path con Handlebars para permitir usar parámetros
            var processedPath = PatternProcessor.ProcessPattern(e.Path, _configuration, e);
            var processedMethod = PatternProcessor.ProcessPattern(e.Method, _configuration, e);
            
            // Si el path procesado parece una URL completa, extraer solo la parte del path
            if (Uri.TryCreate(processedPath, UriKind.Absolute, out var uri))
            {
                processedPath = uri.AbsolutePath;
            }
            
            // Verificar coincidencia de path
            var pathMatches = processedPath.Equals(requestPath, StringComparison.OrdinalIgnoreCase);
            if (!pathMatches)
            {
                _logger.LogDebug("Endpoint path no coincide: esperado '{ExpectedPath}', recibido '{ReceivedPath}'", 
                    processedPath, requestPath);
                return false;
            }
            
            // Verificar método: si el endpoint está en "GET" (por defecto), aceptar también POST (habitual en SOAP)
            var methodMatches = processedMethod.Equals(requestMethod, StringComparison.OrdinalIgnoreCase) ||
                (processedMethod.Equals("GET", StringComparison.OrdinalIgnoreCase) &&
                 requestMethod.Equals("POST", StringComparison.OrdinalIgnoreCase));
            
            if (!methodMatches)
            {
                _logger.LogDebug("Endpoint method no coincide: esperado '{ExpectedMethod}', recibido '{ReceivedMethod}'", 
                    processedMethod, requestMethod);
                return false;
            }
            
            // Evaluar condiciones "where" si están definidas (usando el contexto completo de la solicitud)
            var whereMatches = WhereConditionEvaluator.Evaluate(e.Where, requestContext);
            if (!whereMatches)
            {
                // Log detallado de la evaluación de where (headers puede ser Dictionary<string, string>)
                var soapActionValue = "(no encontrado)";
                if (requestContext.TryGetValue("request", out var reqObj) && reqObj is Dictionary<string, object> reqDict
                    && reqDict.TryGetValue("headers", out var headersObj))
                {
                    if (headersObj is Dictionary<string, string> headersStr)
                    {
                        var key = headersStr.Keys.FirstOrDefault(k => string.Equals(k, "SOAPAction", StringComparison.OrdinalIgnoreCase));
                        soapActionValue = key != null ? (headersStr[key] ?? "(null)") : "(no encontrado)";
                    }
                    else if (headersObj is Dictionary<string, object> headersObjDict)
                    {
                        var key = headersObjDict.Keys.FirstOrDefault(k => string.Equals(k, "SOAPAction", StringComparison.OrdinalIgnoreCase));
                        soapActionValue = key != null ? (headersObjDict[key]?.ToString() ?? "(null)") : "(no encontrado)";
                    }
                }
                
                _logger.LogWarning("Endpoint where condition no coincide para path '{Path}' y method '{Method}'. " +
                    "SOAPAction recibido: '{SOAPAction}'. Condición where: {WhereCondition}", 
                    processedPath, processedMethod, soapActionValue,
                    e.Where != null ? JsonSerializer.Serialize(e.Where) : "(ninguna)");
            }
            
            return whereMatches;
        });
    }

    private async Task<object?> ReadRequestBodyAsync(HttpListenerRequest request)
    {
        if (!request.HasEntityBody)
            return null;

        try
        {
            using var reader = new StreamReader(request.InputStream, request.ContentEncoding);
            var bodyText = await reader.ReadToEndAsync();
            
            if (string.IsNullOrWhiteSpace(bodyText))
                return null;

            // Intentar parsear como XML para SOAP
            try
            {
                var xmlDoc = XDocument.Parse(bodyText);
                return ConvertXmlToObject(xmlDoc.Root);
            }
            catch (Exception)
            {
                // Si no es XML válido, intentar como JSON
                try
                {
                    var jsonElement = JsonSerializer.Deserialize<JsonElement>(bodyText, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    return JsonConverter.ConvertJsonElementToObject(jsonElement);
                }
                catch (JsonException)
                {
                    // Si tampoco es JSON válido, retornar como string
                    return bodyText;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error al leer el body de la request SOAP");
            return null;
        }
    }

    private object ConvertXmlToObject(XElement? element)
    {
        if (element == null)
            return new Dictionary<string, object>();

        var dict = new Dictionary<string, object>();

        // Agregar atributos
        foreach (var attr in element.Attributes())
        {
            dict[$"@{attr.Name.LocalName}"] = attr.Value;
        }

        // Agregar elementos hijos
        var groupedElements = element.Elements().GroupBy(e => e.Name.LocalName);
        
        foreach (var group in groupedElements)
        {
            var elements = group.ToList();
            if (elements.Count == 1)
            {
                var child = elements[0];
                if (child.HasElements || child.HasAttributes)
                {
                    dict[group.Key] = ConvertXmlToObject(child);
                }
                else if (!child.IsEmpty)
                {
                    dict[group.Key] = child.Value;
                }
            }
            else
            {
                // Múltiples elementos con el mismo nombre -> array
                var list = elements.Select(e => 
                    e.HasElements || e.HasAttributes 
                        ? ConvertXmlToObject(e) 
                        : (object)e.Value).ToList();
                dict[group.Key] = list;
            }
        }

        // Si no tiene elementos pero tiene valor, retornar el valor
        if (!element.HasElements && !string.IsNullOrWhiteSpace(element.Value) && dict.Count == 0)
        {
            return element.Value;
        }

        return dict;
    }

    private Dictionary<string, string> ExtractQueryParameters(Uri? url)
    {
        var queryParams = new Dictionary<string, string>();
        
        if (url?.Query == null || url.Query.Length <= 1)
            return queryParams;

        var queryString = url.Query.TrimStart('?');
        var pairs = queryString.Split('&');

        foreach (var pair in pairs)
        {
            var keyValue = pair.Split('=', 2);
            if (keyValue.Length == 2)
            {
                var key = Uri.UnescapeDataString(keyValue[0]);
                var value = Uri.UnescapeDataString(keyValue[1]);
                queryParams[key] = value;
            }
        }

        return queryParams;
    }

    private Dictionary<string, string> ExtractHeaders(HttpListenerRequest request)
    {
        var headers = new Dictionary<string, string>();
        
        foreach (string? key in request.Headers.AllKeys)
        {
            if (key != null)
            {
                var value = request.Headers[key] ?? string.Empty;
                
                // Normalizar SOAPAction: remover comillas si están presentes
                if (key.Equals("SOAPAction", StringComparison.OrdinalIgnoreCase))
                {
                    value = value.Trim('"', '\'');
                }
                
                headers[key] = value;
            }
        }

        return headers;
    }

    private async Task<Dictionary<string, object>> CreateRequestContext(HttpListenerRequest request, EndpointConfiguration endpoint, object? preReadBody = null)
    {
        var body = preReadBody ?? await ReadRequestBodyAsync(request);
        var queryParams = ExtractQueryParameters(request.Url);
        var headers = ExtractHeaders(request);

        // Estructura anidada para que Handlebars pueda acceder como request.method, request.query.param, etc.
        var context = new Dictionary<string, object>
        {
            ["request"] = new Dictionary<string, object>
            {
                ["method"] = request.HttpMethod,
                ["path"] = request.Url?.AbsolutePath ?? string.Empty,
                ["query"] = queryParams,
                ["headers"] = headers,
                ["body"] = body ?? new object()
            }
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
}
