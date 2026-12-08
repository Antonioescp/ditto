namespace Ditto.Models;

/// <summary>
/// Representa condiciones de filtrado para endpoints basadas en el contexto de la solicitud.
/// Permite filtrar solicitudes usando rutas como "request.headers", "request.query", "request.body", etc.
/// 
/// Ejemplos de sintaxis:
/// - { "request.headers": { "SOAPAction": { "equals": "SomeAction" } } }
/// - { "request": { "headers": { "SOAPAction": { "equals": "SomeValue" } } } }
/// - { "request.query": { "id": { "equals": "123" } } }
/// </summary>
public class WhereCondition : Dictionary<string, object>
{
    // Hereda de Dictionary para permitir cualquier estructura JSON flexible
}
