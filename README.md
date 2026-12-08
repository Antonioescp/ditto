# Ditto - Servicio de Simulación de Servicios

[![CI](https://github.com/Antonioescp/ditto/actions/workflows/ci.yml/badge.svg)](https://github.com/Antonioescp/ditto/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/Antonioescp/ditto?include_prereleases)](https://github.com/Antonioescp/ditto/releases)

Ditto es una herramienta de consola desarrollada en C# que permite simular diferentes tipos de servicios (REST, TCP, SOAP, COM) mediante archivos de configuración.

## Características

- ✅ Servicios REST (implementado)
- ✅ Servicios TCP (implementado)
- ✅ Servicios SOAP (implementado)
- ✅ Servicios COM (implementado)

## Requisitos

- .NET 8.0 SDK o superior

## Uso

### Ejecutar la aplicación

```bash
dotnet run
```

O especificar un archivo de configuración personalizado:

```bash
dotnet run mi-configuracion.json
```

### Archivo de Configuración

El archivo de configuración por defecto es `services.json`. Ejemplo de estructura:

```json
[
  {
    "type": "REST",
    "name": "Nombre del Servicio",
    "description": "Descripción opcional del servicio",
    "port": 8080,
    "enabled": true,
    "parameters": {
      "apiVersion": "1.0",
      "environment": "development",
      "defaultTimeout": 30
    },
    "endpoints": [
      {
        "path": "/api/users",
        "method": "GET",
        "statusCode": 200,
        "parameters": {
          "endpointSpecific": "value"
        },
        "responseBody": {
          "message": "Respuesta JSON",
          "version": "{{params.apiVersion}}",
          "env": "{{params.environment}}",
          "timeout": "{{params.defaultTimeout}}",
          "endpointParam": "{{params.endpointSpecific}}"
        },
        "headers": {
          "Content-Type": "application/json"
        },
        "delayMs": 100
      }
    ]
  }
]
```

### Parámetros de Servicio

#### Parámetros Comunes a Todos los Servicios:
- `type`: Tipo de servicio (REST, TCP, SOAP, COM)
- `name`: Nombre del servicio
- `description`: (Opcional) Descripción del servicio. Se mostrará en los logs al iniciar la aplicación.
- `port`: Puerto en el que el servicio escuchará
- `enabled`: (Opcional) Flag booleano para habilitar/deshabilitar el servicio. Por defecto es `true`. Si se establece en `false`, el servicio será omitido al iniciar la aplicación.
- `parameters`: (Opcional) Diccionario de parámetros hardcodeados a nivel de servicio. Disponibles en Handlebars como `{{params.key}}`. Los parámetros a nivel de endpoint tienen prioridad sobre estos.
- `endpoints`: Lista de endpoints configurados para el servicio

#### Parámetros Específicos de COM (Configuración Serial):
- `baudRate`: (Opcional) Velocidad de transmisión en baudios. Por defecto: `9600`.
- `dataBits`: (Opcional) Número de bits de datos. Por defecto: `8`.
- `stopBits`: (Opcional) Bits de parada. Por defecto: `"One"`. Valores: `"None"`, `"One"`, `"Two"`, `"OnePointFive"` o `"1.5"`.
- `parity`: (Opcional) Tipo de paridad. Por defecto: `"None"`. Valores: `"None"`, `"Odd"`, `"Even"`, `"Mark"`, `"Space"`.

### Parámetros de Endpoint

#### Para Servicios REST:
- `path`: Ruta del endpoint (ej: `/api/users`). Soporta Handlebars para usar parámetros (ej: `{{params.apiPrefix}}/users`)
- `method`: Método HTTP (GET, POST, PUT, DELETE, etc.). Soporta Handlebars para usar parámetros
- `statusCode`: Código de estado HTTP a devolver
- `headers`: Diccionario de headers HTTP

#### Para Servicios TCP:
- `pattern`: Patrón regex opcional para matchear mensajes TCP. Si no se especifica, el endpoint se usa como predeterminado cuando no hay otros matches.
  - **Soporta Handlebars** para usar parámetros de configuración (ej: `{{params.enq}}`, `{{params.stx}}.*{{params.etx}}`).
  - Puedes usar **grupos de captura nombrados** (ej: `(?<nombreGrupo>patrón)`) para extraer valores del mensaje.
  - Los grupos capturados estarán disponibles en Handlebars como `{{request.captures.nombreGrupo}}`.

#### Para Servicios SOAP:
- `path`: Ruta del endpoint (ej: `/soap/GetUser`). Soporta Handlebars para usar parámetros (ej: `{{params.soapPath}}/GetUser`)
- `method`: Método HTTP (normalmente POST para SOAP). Soporta Handlebars para usar parámetros
- `statusCode`: Código de estado HTTP a devolver
- `headers`: Diccionario de headers HTTP (Content-Type por defecto es `text/xml; charset=utf-8` si no se especifica)

#### Para Servicios COM:
- `pattern`: Patrón regex opcional para matchear mensajes COM. Si no se especifica, el endpoint se usa como predeterminado cuando no hay otros matches.
  - **Soporta Handlebars** para usar parámetros de configuración (ej: `{{params.enq}}`, `{{params.stx}}.*{{params.etx}}`).
  - Puedes usar **grupos de captura nombrados** (ej: `(?<nombreGrupo>patrón)`) para extraer valores del mensaje.
  - Los grupos capturados estarán disponibles en Handlebars como `{{request.captures.nombreGrupo}}`.

**Nota:** Los servicios COM usan puertos seriales (COM1, COM2, COM9, etc.) para comunicación serial. El `port` en la configuración debe ser el número del puerto serial (ej: `9` para COM9) o el nombre completo del puerto (ej: `"COM9"`). Los parámetros seriales por defecto son: 9600 baudios, 8 bits de datos, sin paridad, 1 bit de parada.

#### Parámetros Comunes:
- `responseBody`: Objeto JSON que será la respuesta. Soporta expresiones Handlebars para generar respuestas dinámicas basadas en la solicitud. **Mutuamente exclusivo con `responseBodyFilePath`**.
- `responseBodyFilePath`: Ruta a un archivo JSON que contiene el cuerpo de la respuesta. El archivo puede contener expresiones Handlebars. Si la ruta es relativa, se busca desde el directorio de trabajo actual. **Mutuamente exclusivo con `responseBody`**.
- `delayMs`: Delay opcional en milisegundos antes de responder
- `where`: Condiciones opcionales de filtrado basadas en el contexto de la solicitud. Permite filtrar solicitudes por headers, query parameters, body, etc. Ver sección "Filtrado con Condiciones `where`" para más detalles.

### Templates Handlebars

El `responseBody` soporta expresiones Handlebars que permiten generar respuestas dinámicas basadas en la solicitud HTTP. El contexto disponible incluye:

#### Información de la Solicitud:
- `{{request.method}}`: Método HTTP de la solicitud (GET, POST, etc.)
- `{{request.path}}`: Ruta absoluta de la solicitud
- `{{request.query.param}}`: Parámetros de consulta (ej: `{{request.query.id}}`)
- `{{request.headers.HeaderName}}`: Headers de la solicitud (ej: `{{request.headers.User-Agent}}`)
- `{{request.body}}`: Cuerpo completo de la solicitud (si existe)
- `{{request.body.fieldName}}`: Campos específicos del body JSON (ej: `{{request.body.name}}`, `{{request.body.email}}`)
- `{{#each request.body.array}}...{{/each}}`: Bloque de iteración para recorrer colecciones (ej: `{{#each request.body.users}}{{this.name}}{{/each}}`)

#### Parámetros Hardcodeados:
- `{{params.key}}`: Parámetros hardcodeados definidos en la configuración. Pueden estar definidos a nivel de servicio o endpoint. Los parámetros a nivel de endpoint tienen prioridad sobre los de servicio.
  - Ejemplo: Si defines `"parameters": {"apiKey": "12345", "version": "1.0"}` en el servicio, puedes usar `{{params.apiKey}}` y `{{params.version}}` en tus templates.
  - **Soporta objetos anidados**: Puedes definir objetos anidados y acceder a sus propiedades usando notación de punto. Ejemplo:
    ```json
    "parameters": {
      "config": {
        "apiKey": "12345",
        "timeout": 30
      }
    }
    ```
    Y acceder como: `{{params.config.apiKey}}` o `{{params.config.timeout}}`

#### Fecha y Hora Actual:
- `{{now.date}}`: Fecha actual en formato YYYY-MM-DD (ej: `2024-01-15`)
- `{{now.dateYYMMDD}}`: Fecha actual en formato YYMMDD (ej: `240115`)
- `{{now.time}}`: Hora actual en formato HH:mm:ss (ej: `14:30:45`)
- `{{now.datetime}}`: Fecha y hora actual en formato YYYY-MM-DD HH:mm:ss (ej: `2024-01-15 14:30:45`)
- `{{now.iso}}`: Fecha y hora actual en formato ISO 8601 (ej: `2024-01-15T14:30:45.1234567+01:00`)
- `{{now.utcDate}}`: Fecha UTC en formato YYYY-MM-DD
- `{{now.utcDateYYMMDD}}`: Fecha UTC en formato YYMMDD (ej: `240115`)
- `{{now.utcTime}}`: Hora UTC en formato HH:mm:ss
- `{{now.utcDatetime}}`: Fecha y hora UTC en formato YYYY-MM-DD HH:mm:ss
- `{{now.utcIso}}`: Fecha y hora UTC en formato ISO 8601
- `{{now.timestamp}}`: Timestamp Unix en segundos (local)
- `{{now.timestampMs}}`: Timestamp Unix en milisegundos (local)
- `{{now.utcTimestamp}}`: Timestamp Unix en segundos (UTC)
- `{{now.utcTimestampMs}}`: Timestamp Unix en milisegundos (UTC)
- `{{now.year}}`: Año actual (número)
- `{{now.month}}`: Mes actual (1-12)
- `{{now.day}}`: Día del mes (1-31)
- `{{now.hour}}`: Hora actual (0-23, sin cero a la izquierda)
- `{{now.minute}}`: Minuto actual (0-59, sin cero a la izquierda)
- `{{now.timeHHMM}}`: Hora y minuto con ceros a la izquierda (`0905`). Úsalo en mensajes de ancho fijo en vez de `{{now.hour}}{{now.minute}}`
- `{{now.timeHHMMSS}}`: Hora, minuto y segundo con ceros a la izquierda (`090507`)
- `{{now.second}}`: Segundo actual (0-59)
- `{{now.dayOfWeek}}`: Día de la semana (ej: `Monday`, `Tuesday`)
- `{{now.dayOfYear}}`: Día del año (1-366)

#### Ejemplos Básicos:
```json
{
  "path": "/api/users",
  "method": "GET",
  "parameters": {
    "apiKey": "secret-key-123"
  },
  "responseBody": {
    "message": "Solicitud recibida con método {{request.method}}",
    "path": "{{request.path}}",
    "userId": "{{request.query.id}}",
    "apiKey": "{{params.apiKey}}"
  }
}
```

**Ejemplo con parámetros a nivel de servicio y endpoint:**
```json
{
  "type": "REST",
  "name": "API de Ejemplo",
  "port": 8080,
  "parameters": {
    "apiVersion": "2.0",
    "environment": "production"
  },
  "endpoints": [
    {
      "path": "/api/data",
      "method": "POST",
      "parameters": {
        "endpointVersion": "2.1",
        "environment": "staging"
      },
      "responseBody": {
        "serviceVersion": "{{params.apiVersion}}",
        "endpointVersion": "{{params.endpointVersion}}",
        "environment": "{{params.environment}}"
      }
    }
  ]
}
```
**Nota:** En este ejemplo, `{{params.environment}}` será `"staging"` (del endpoint) porque los parámetros de endpoint tienen prioridad sobre los de servicio. `{{params.apiVersion}}` será `"2.0"` (del servicio) porque no está definido en el endpoint.

**Ejemplo con objetos anidados:**
```json
{
  "type": "REST",
  "name": "API con Configuración Anidada",
  "port": 8080,
  "parameters": {
    "database": {
      "host": "localhost",
      "port": 5432,
      "name": "mydb"
    },
    "api": {
      "version": "1.0",
      "timeout": 30
    }
  },
  "endpoints": [
    {
      "path": "/api/info",
      "method": "GET",
      "responseBody": {
        "dbHost": "{{params.database.host}}",
        "dbPort": "{{params.database.port}}",
        "dbName": "{{params.database.name}}",
        "apiVersion": "{{params.api.version}}",
        "timeout": "{{params.api.timeout}}"
      }
    }
  ]
}
```

### Servicios TCP

Los servicios TCP permiten simular servidores TCP que escuchan conexiones entrantes y responden con datos configurados.

#### Ejemplo de Configuración TCP:

```json
{
  "type": "TCP",
  "name": "Servicio TCP",
  "port": 9999,
  "parameters": {
    "serverId": "TCP-SERVER-001",
    "protocolVersion": "2.0"
  },
  "endpoints": [
    {
      "pattern": ".*GET.*",
      "parameters": {
        "actionType": "GET"
      },
      "responseBody": {
        "action": "{{params.actionType}}",
        "message": "{{request.message}}",
        "clientAddress": "{{request.clientAddress}}",
        "serverId": "{{params.serverId}}",
        "version": "{{params.protocolVersion}}"
      }
    },
    {
      "responseBodyFilePath": "responses/tcp-response.json"
    }
  ]
}
```

#### Contexto Handlebars para TCP:

El contexto disponible en servicios TCP incluye:

- `{{request.message}}`: Mensaje completo recibido como string
- `{{request.parsedMessage}}`: Mensaje parseado como objeto (si es JSON válido) o string
- `{{request.parsedMessage.fieldName}}`: Campos específicos del mensaje parseado si es JSON (ej: `{{request.parsedMessage.name}}`)
- `{{request.clientAddress}}`: Dirección IP del cliente
- `{{request.clientPort}}`: Puerto del cliente
- `{{request.timestamp}}`: Timestamp ISO 8601 de cuando se recibió el mensaje
- `{{request.captures.nombreGrupo}}`: Valor capturado de un grupo nombrado en el patrón regex (ej: `{{request.captures.command}}`, `{{request.captures.key}}`)

Si el mensaje recibido es JSON válido, puedes acceder a sus campos usando `{{request.parsedMessage.fieldName}}`.

#### Patrones y Paths con Parámetros:

Los patrones (`pattern`) en servicios TCP y COM, así como los paths y methods en servicios REST y SOAP, soportan expresiones Handlebars para usar parámetros de configuración. Esto permite definir patrones dinámicos basados en valores hardcodeados.

**Ejemplo para COM:**
```json
{
  "type": "COM",
  "name": "SerialDevice",
  "parameters": {
    "stx": "\u0002",
    "etx": "\u0003",
    "eot": "\u0004",
    "enq": "\u0005",
    "ack": "\u0006",
    "nak": "\u0015"
  },
  "endpoints": [
    {
      "pattern": "{{params.enq}}",
      "responses": [
        {
          "responseBody": "{{params.ack}}",
          "delayMs": 500
        }
      ]
    }
  ]
}
```

En este ejemplo, el patrón `{{params.enq}}` se procesará como el carácter de control ENQ (`\u0005`) antes de hacer el matching. Esto es especialmente útil para protocolos que usan caracteres de control específicos.

**Ejemplo para REST:**
```json
{
  "type": "REST",
  "name": "API Service",
  "parameters": {
    "apiPrefix": "/api/v1"
  },
  "endpoints": [
    {
      "path": "{{params.apiPrefix}}/users",
      "method": "GET",
      "responseBody": { "users": [] }
    }
  ]
}
```

#### Extracción de Valores con Regex:

Los servicios TCP soportan extraer valores específicos del mensaje usando **grupos de captura nombrados** en regex. Esto es especialmente útil cuando el protocolo TCP no tiene un formato estándar.

**Ejemplo de configuración con grupos de captura:**

```json
{
  "type": "TCP",
  "name": "Servicio TCP con Capturas",
  "port": 9999,
  "parameters": {
    "systemName": "CommandProcessor",
    "defaultStatus": "OK"
  },
  "endpoints": [
    {
      "pattern": "CMD:(?<command>\\w+)\\s+KEY:(?<key>\\w+)\\s+VALUE:(?<value>.*)",
      "parameters": {
        "responseStatus": "PROCESSED"
      },
      "responseBody": {
        "status": "{{params.responseStatus}}",
        "system": "{{params.systemName}}",
        "receivedCommand": "{{request.captures.command}}",
        "key": "{{request.captures.key}}",
        "value": "{{request.captures.value}}",
        "fullMessage": "{{request.message}}"
      }
    }
  ]
}
```

**Ejemplo de mensaje TCP entrante:**
```
CMD:SET KEY:username VALUE:johndoe
```

**Respuesta generada:**
```json
{
  "status": "OK",
  "receivedCommand": "SET",
  "key": "username",
  "value": "johndoe",
  "fullMessage": "CMD:SET KEY:username VALUE:johndoe"
}
```

Los grupos de captura se definen usando la sintaxis `(?<nombreGrupo>patrón)` en el regex. El nombre del grupo debe ser un identificador válido (letras, números, guiones bajos).

### Servicios SOAP

Los servicios SOAP permiten simular servicios web SOAP que escuchan peticiones HTTP y responden con XML (SOAP envelopes).

#### Ejemplo de Configuración SOAP:

```json
{
  "type": "SOAP",
  "name": "Servicio SOAP",
  "port": 8888,
  "parameters": {
    "namespace": "http://example.com/soap",
    "soapVersion": "1.1"
  },
  "endpoints": [
    {
      "path": "/soap/GetUser",
      "method": "POST",
      "statusCode": 200,
      "parameters": {
        "operationName": "GetUser"
      },
      "responseBody": "<?xml version=\"1.0\" encoding=\"utf-8\"?><soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body><{{params.operationName}}Response xmlns=\"{{params.namespace}}\"><UserId>{{request.body.GetUser.UserId}}</UserId><UserName>{{request.body.GetUser.UserName}}</UserName><Version>{{params.soapVersion}}</Version></{{params.operationName}}Response></soap:Body></soap:Envelope>",
      "headers": {
        "Content-Type": "text/xml; charset=utf-8"
      }
    },
    {
      "path": "/soap/GetProduct",
      "method": "POST",
      "statusCode": 200,
      "responseBodyFilePath": "responses/soap-response.xml",
      "headers": {
        "Content-Type": "text/xml; charset=utf-8",
        "SOAPAction": "\"GetProduct\""
      }
    }
  ]
}
```

#### Filtrado con Condiciones `where`:

El campo `where` permite filtrar solicitudes basándose en cualquier parte del contexto de la solicitud (headers, query parameters, body, etc.). Esto es útil cuando múltiples endpoints comparten el mismo path/method o pattern, y necesitas diferenciarlos por otros criterios.

**Sintaxis:**

El campo `where` acepta rutas al contexto de la solicitud usando la sintaxis `request.ruta`. Las rutas disponibles dependen del tipo de servicio:

- **REST/SOAP**: `request.headers`, `request.query`, `request.body`, `request.method`, `request.path`
- **TCP/COM**: `request.message`, `request.parsedMessage`, `request.captures`, `request.clientAddress`

**Ejemplo para SOAP (filtrado por SOAPAction):**

```json
{
  "type": "SOAP",
  "name": "Servicio SOAP con Filtrado",
  "port": 8888,
  "endpoints": [
    {
      "path": "/soap/service",
      "method": "POST",
      "where": {
        "request.headers": {
          "SOAPAction": {
            "equals": "\"http://example.com/GetUser\""
          }
        }
      },
      "responseBody": "<?xml version=\"1.0\" encoding=\"utf-8\"?><soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body><GetUserResponse><UserId>123</UserId></GetUserResponse></soap:Body></soap:Envelope>"
    },
    {
      "path": "/soap/service",
      "method": "POST",
      "where": {
        "request.headers": {
          "SOAPAction": {
            "equals": "\"http://example.com/GetProduct\""
          }
        }
      },
      "responseBody": "<?xml version=\"1.0\" encoding=\"utf-8\"?><soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body><GetProductResponse><ProductId>456</ProductId></GetProductResponse></soap:Body></soap:Envelope>"
    }
  ]
}
```

**Ejemplo para REST (filtrado por header y query parameter):**

```json
{
  "type": "REST",
  "name": "API Service",
  "port": 8080,
  "endpoints": [
    {
      "path": "/api/users",
      "method": "GET",
      "where": {
        "request.headers": {
          "Authorization": {
            "startsWith": "Bearer "
          }
        },
        "request.query": {
          "role": {
            "equals": "admin"
          }
        }
      },
      "responseBody": { "users": ["admin1", "admin2"] }
    },
    {
      "path": "/api/users",
      "method": "GET",
      "where": {
        "request.query": {
          "role": {
            "equals": "user"
          }
        }
      },
      "responseBody": { "users": ["user1", "user2"] }
    }
  ]
}
```

**Ejemplo para TCP (filtrado por contenido del mensaje):**

```json
{
  "type": "TCP",
  "name": "TCP Service",
  "port": 9999,
  "endpoints": [
    {
      "pattern": ".*",
      "where": {
        "request.message": {
          "startsWith": "CMD:"
        }
      },
      "responseBody": { "status": "command_received" }
    },
    {
      "pattern": ".*",
      "where": {
        "request.message": {
          "contains": "QUERY"
        }
      },
      "responseBody": { "status": "query_received" }
    }
  ]
}
```

**Operadores disponibles:**

- **`equals`** o **`equal`**: Coincidencia exacta (case-insensitive)
  ```json
  "where": {
    "request.headers": {
      "Content-Type": {
        "equals": "application/json"
      }
    }
  }
  ```

- **`contains`**: El valor debe contener el texto especificado
  ```json
  "where": {
    "request.headers": {
      "User-Agent": {
        "contains": "Chrome"
      }
    }
  }
  ```

- **`startsWith`**: El valor debe comenzar con el texto especificado
  ```json
  "where": {
    "request.headers": {
      "Authorization": {
        "startsWith": "Bearer "
      }
    }
  }
  ```

- **`endsWith`**: El valor debe terminar con el texto especificado
  ```json
  "where": {
    "request.message": {
      "endsWith": "\r\n"
      }
    }
  }
  ```

- **`regex`**: Coincidencia con expresión regular
  ```json
  "where": {
    "request.headers": {
      "SOAPAction": {
        "regex": ".*GetUser.*"
      }
    }
  }
  ```

**Sintaxis alternativa (anidada):**

También puedes usar una sintaxis más anidada:

```json
"where": {
  "request": {
    "headers": {
      "SOAPAction": {
        "equals": "SomeValue"
      }
    }
  }
}
```

**Nota:** El campo `where` es opcional y está disponible para todos los tipos de servicios (REST, SOAP, TCP, COM). Si no se especifica, el endpoint se evaluará solo por `path`/`method` (REST/SOAP) o `pattern` (TCP/COM).

#### Contexto Handlebars para SOAP:

El contexto disponible en servicios SOAP es similar a REST:

- `{{request.method}}`: Método HTTP de la solicitud (normalmente POST)
- `{{request.path}}`: Ruta absoluta de la solicitud
- `{{request.query.param}}`: Parámetros de consulta (ej: `{{request.query.id}}`)
- `{{request.headers.HeaderName}}`: Headers de la solicitud (ej: `{{request.headers.SOAPAction}}`)
- `{{request.body}}`: Cuerpo completo de la solicitud parseado como XML (convertido a diccionario)
- `{{request.body.elementName}}`: Elementos específicos del body XML (ej: `{{request.body.GetUser.UserId}}`)

**Notas importantes sobre SOAP:**
- El `Content-Type` por defecto es `text/xml; charset=utf-8` si no se especifica en los headers.
- Las respuestas SOAP normalmente son XML. El `responseBody` puede ser una cadena XML (que puede contener Handlebars) o un objeto que se serializará como JSON.
- El body de la request XML se parsea automáticamente y se convierte a un diccionario para que Handlebars pueda acceder a los elementos XML.
- Los archivos de respuesta (`responseBodyFilePath`) pueden contener XML con expresiones Handlebars.

### Servicios COM

Los servicios COM permiten simular servicios de comunicación serial usando puertos COM (COM1, COM2, COM9, etc.). Son similares a los servicios TCP pero usan puertos seriales en lugar de sockets de red.

#### Ejemplo de Configuración COM:

```json
{
  "type": "COM",
  "name": "Servicio COM",
  "port": 9,
  "baudRate": 115200,
  "dataBits": 8,
  "stopBits": "One",
  "parity": "None",
  "parameters": {
    "deviceId": "COM-DEVICE-001",
    "firmwareVersion": "1.2.3"
  },
  "endpoints": [
    {
      "pattern": "CMD:(?<command>\\w+)\\s+KEY:(?<key>\\w+)\\s+VALUE:(?<value>.*)",
      "parameters": {
        "responseCode": "SUCCESS"
      },
      "responseBody": {
        "status": "{{params.responseCode}}",
        "deviceId": "{{params.deviceId}}",
        "firmware": "{{params.firmwareVersion}}",
        "receivedCommand": "{{request.captures.command}}",
        "key": "{{request.captures.key}}",
        "value": "{{request.captures.value}}",
        "fullMessage": "{{request.message}}"
      }
    },
    {
      "responseBodyFilePath": "responses/com-response.json"
    }
  ]
}
```

#### Contexto Handlebars para COM:

El contexto disponible en servicios COM es similar a TCP pero sin información de cliente (dirección IP/puerto):

- `{{request.message}}`: Mensaje completo recibido como string
- `{{request.parsedMessage}}`: Mensaje parseado como objeto (si es JSON válido) o string
- `{{request.parsedMessage.fieldName}}`: Campos específicos del mensaje parseado si es JSON (ej: `{{request.parsedMessage.name}}`)
- `{{request.timestamp}}`: Timestamp ISO 8601 de cuando se recibió el mensaje
- `{{request.captures.nombreGrupo}}`: Valor capturado de un grupo nombrado en el patrón regex (ej: `{{request.captures.command}}`, `{{request.captures.key}}`)

**Notas importantes sobre COM:**
- Los servicios COM usan puertos seriales (COM1, COM2, COM9, etc.) para comunicación serial.
- El `port` en la configuración debe ser el número del puerto (ej: `9` para COM9) o el nombre completo (ej: `"COM9"`).
- Los parámetros seriales por defecto son: 9600 baudios, 8 bits de datos, sin paridad, 1 bit de parada.
- Puedes configurar los parámetros seriales usando los campos opcionales: `baudRate`, `dataBits`, `stopBits`, y `parity`.
- Todos los mensajes recibidos se procesan inmediatamente, sin importar si contienen saltos de línea o caracteres simples.
- Soporta todas las características de TCP: regex matching, grupos de captura, Handlebars, archivos de respuesta, y delays.
- Los mensajes se pueden parsear como JSON automáticamente si son válidos.

#### Parámetros de Configuración Serial (solo COM):

- `baudRate`: (Opcional) Velocidad de transmisión en baudios. Por defecto: `9600`. Valores comunes: 1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200.
- `dataBits`: (Opcional) Número de bits de datos. Por defecto: `8`. Valores válidos: 5, 6, 7, 8.
- `stopBits`: (Opcional) Bits de parada. Por defecto: `"One"`. Valores válidos:
  - `"None"`: Sin bits de parada
  - `"One"`: Un bit de parada (por defecto)
  - `"Two"`: Dos bits de parada
  - `"OnePointFive"` o `"1.5"`: Un bit y medio de parada
- `parity`: (Opcional) Tipo de paridad. Por defecto: `"None"`. Valores válidos:
  - `"None"`: Sin paridad (por defecto)
  - `"Odd"`: Paridad impar
  - `"Even"`: Paridad par
  - `"Mark"`: Paridad de marca
  - `"Space"`: Paridad de espacio

## Arquitectura

El proyecto está diseñado siguiendo los principios SOLID:

- **Single Responsibility**: Cada clase tiene una responsabilidad única
- **Open/Closed**: Extensible para nuevos tipos de servicios sin modificar código existente
- **Liskov Substitution**: Interfaces claras que permiten intercambiabilidad
- **Interface Segregation**: Interfaces específicas y cohesivas
- **Dependency Inversion**: Dependencias hacia abstracciones (interfaces)

### Estructura del Proyecto

```
Ditto/
├── Configuration/        # Cargadores de configuración
├── Interfaces/           # Contratos e interfaces
├── Models/              # Modelos de datos
├── Services/            # Implementaciones de servicios
├── Program.cs           # Punto de entrada
└── services.json        # Archivo de configuración de ejemplo
```

## Detener la Aplicación

Presione `Ctrl+C` para detener todos los servicios de forma ordenada.

## Desarrollo

```bash
dotnet restore Ditto.sln
dotnet format Ditto.sln --verify-no-changes   # lint
dotnet build Ditto.sln -warnaserror
dotnet test Ditto.sln
```

### Integración continua

El workflow [`CI`](.github/workflows/ci.yml) corre en cada push a `master` y en cada pull request:

- **Lint**: `dotnet format --verify-no-changes` con las reglas de `.editorconfig`.
- **Build y pruebas** en Ubuntu y Windows, con los warnings tratados como errores.
- **Dependencias**: falla si algún paquete NuGet tiene vulnerabilidades conocidas.

### Releases

Las versiones siguen [versionado semántico](https://semver.org/lang/es/). Mientras la API no sea estable, la versión mayor es `0` y se publican como pre-release con el sufijo `-beta`.

Para publicar una versión basta con subir un tag:

```bash
git tag -a v0.2.0-beta -m "v0.2.0-beta"
git push origin v0.2.0-beta
```

El workflow [`Release`](.github/workflows/release.yml) valida el tag, ejecuta la verificación completa, publica ejecutables autocontenidos (`win-x64`, `linux-x64`, `osx-x64`, `osx-arm64`) y crea el release en GitHub con los `.zip` y sus checksums SHA-256. Los tags con sufijo (`-beta`, `-rc.1`...) se marcan como pre-release.

## Licencia

Este proyecto está licenciado bajo la [MIT License](LICENSE).

Copyright (c) 2024 Ditto Contributors