# Post-Processors de Respuesta

Los post-processors permiten agregar comportamientos personalizados a las respuestas después de que se hayan procesado con Handlebars. Esto es útil para:

- Agregar metadatos a las respuestas
- Transformar o encriptar respuestas
- Validar respuestas antes de enviarlas
- Agregar logging personalizado
- Cualquier otra transformación que necesites

## Arquitectura

El sistema de post-processors utiliza:

- **Strategy Pattern**: Cada post-processor implementa `IResponsePostProcessor`
- **Chain of Responsibility**: Múltiples procesadores pueden ejecutarse en secuencia
- **Dependency Injection**: Los procesadores se registran en el contenedor de DI

## Crear un Post-Processor Personalizado

### 1. Implementar la Interfaz

```csharp
using Ditto.Interfaces;
using Ditto.Models;

public class MyCustomPostProcessor : IResponsePostProcessor
{
    public Task<object> ProcessAsync(ResponsePostProcessorContext context)
    {
        // Modificar la respuesta aquí
        var modifiedResponse = ModifyResponse(context.ProcessedResponse);
        
        return Task.FromResult<object>(modifiedResponse);
    }

    public bool ShouldProcess(string serviceType, string serviceName, EndpointConfiguration? endpoint)
    {
        // Determinar si este procesador debe ejecutarse
        // Por ejemplo, solo para servicios REST
        return serviceType.Equals("REST", StringComparison.OrdinalIgnoreCase);
    }

    private object ModifyResponse(object response)
    {
        // Tu lógica de modificación aquí
        return response;
    }
}
```

### 2. Registrar el Post-Processor

En `Program.cs`, registra tu post-processor:

```csharp
// Registrar post-processors de respuesta
builder.Services.AddSingleton<IResponsePostProcessor, MyCustomPostProcessor>();

// Registrar el administrador de post-processors (debe registrarse después de los procesadores)
builder.Services.AddSingleton<ResponsePostProcessorManager>();
```

## Contexto del Post-Processor

El `ResponsePostProcessorContext` contiene toda la información necesaria:

```csharp
public class ResponsePostProcessorContext
{
    // Respuesta procesada con Handlebars (antes del post-procesamiento)
    public object ProcessedResponse { get; set; }
    
    // Tipo de servicio (REST, TCP, SOAP, COM)
    public string ServiceType { get; set; }
    
    // Nombre del servicio
    public string ServiceName { get; set; }
    
    // Configuración del servicio
    public ServiceConfiguration ServiceConfiguration { get; set; }
    
    // Configuración del endpoint que generó esta respuesta
    public EndpointConfiguration? EndpointConfiguration { get; set; }
    
    // Contexto de la solicitud original (incluye request, params, now, etc.)
    public Dictionary<string, object> RequestContext { get; set; }
    
    // Información adicional que los procesadores pueden usar o modificar
    public Dictionary<string, object> Metadata { get; set; }
}
```

## Ejemplos

### Ejemplo 1: Agregar Timestamp a Respuestas JSON

```csharp
public class TimestampResponsePostProcessor : IResponsePostProcessor
{
    public Task<object> ProcessAsync(ResponsePostProcessorContext context)
    {
        if (context.ProcessedResponse is Dictionary<string, object> responseDict)
        {
            responseDict["_processedAt"] = DateTime.UtcNow.ToString("O");
            responseDict["_serviceName"] = context.ServiceName;
            return Task.FromResult<object>(responseDict);
        }
        
        return Task.FromResult<object>(context.ProcessedResponse);
    }

    public bool ShouldProcess(string serviceType, string serviceName, EndpointConfiguration? endpoint)
    {
        return serviceType.Equals("REST", StringComparison.OrdinalIgnoreCase);
    }
}
```

### Ejemplo 2: Encriptar Respuestas de Servicios Específicos

```csharp
public class EncryptionResponsePostProcessor : IResponsePostProcessor
{
    public Task<object> ProcessAsync(ResponsePostProcessorContext context)
    {
        if (context.ProcessedResponse is string stringResponse)
        {
            // Tu lógica de encriptación aquí
            var encrypted = Encrypt(stringResponse);
            return Task.FromResult<object>(encrypted);
        }

        // Para objetos, serializar primero
        var json = JsonSerializer.Serialize(context.ProcessedResponse);
        var encrypted = Encrypt(json);
        return Task.FromResult<object>(encrypted);
    }

    public bool ShouldProcess(string serviceType, string serviceName, EndpointConfiguration? endpoint)
    {
        // Solo procesar servicios COM con nombre que contenga "Secure"
        // Ejemplo: solo procesar servicios que requieren encriptación
        return serviceType.Equals("COM", StringComparison.OrdinalIgnoreCase) 
            && serviceName.Contains("Secure", StringComparison.OrdinalIgnoreCase);
    }

    private string Encrypt(string data)
    {
        // Implementación de encriptación
        return $"[ENCRYPTED]{data}[/ENCRYPTED]";
    }
}
```

### Ejemplo 3: Validar Respuestas

```csharp
public class ValidationResponsePostProcessor : IResponsePostProcessor
{
    public Task<object> ProcessAsync(ResponsePostProcessorContext context)
    {
        // Validar la respuesta
        if (!IsValid(context.ProcessedResponse))
        {
            // Retornar respuesta de error o lanzar excepción
            throw new InvalidOperationException("La respuesta no es válida");
        }

        return Task.FromResult<object>(context.ProcessedResponse);
    }

    public bool ShouldProcess(string serviceType, string serviceName, EndpointConfiguration? endpoint)
    {
        // Procesar todos los servicios
        return true;
    }

    private bool IsValid(object response)
    {
        // Tu lógica de validación
        return true;
    }
}
```

## Orden de Ejecución

Los post-processors se ejecutan en el orden en que se registran en el contenedor de DI. Cada procesador recibe la respuesta modificada por el procesador anterior.

## Manejo de Errores

Si un post-processor lanza una excepción:

1. El error se registra en los logs
2. El procesamiento continúa con el siguiente procesador
3. La respuesta original se mantiene si todos los procesadores fallan

## Mejores Prácticas

1. **Usa `ShouldProcess` para filtrar**: Solo procesa los servicios/endpoints que realmente necesitas
2. **Maneja diferentes tipos de respuesta**: Las respuestas pueden ser strings, objetos, o arrays
3. **No modifiques el contexto original**: Crea copias si necesitas modificar el contexto
4. **Sé específico en tus condiciones**: Usa `ShouldProcess` para evitar procesar respuestas innecesarias
5. **Maneja errores graciosamente**: No lances excepciones a menos que sea absolutamente necesario

## Integración con Handlebars

Los post-processors se ejecutan **después** de que Handlebars haya procesado el template. Esto significa que:

- Tienes acceso a la respuesta final procesada
- Puedes modificar la respuesta basándote en el contexto de la solicitud
- Puedes usar información del `RequestContext` para tomar decisiones

## Ver Ejemplos Completos

Revisa el archivo `Examples/CustomResponsePostProcessor.cs` para ver ejemplos completos de implementación.
