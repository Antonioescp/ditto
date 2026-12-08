namespace Ditto.Helpers;

public static class DateTimeContextHelper
{
    /// <summary>
    /// Crea un objeto con información de fecha y hora actual para incluir en el contexto de Handlebars.
    /// </summary>
    public static Dictionary<string, object> CreateNowContext()
    {
        var now = DateTime.Now;
        var utcNow = DateTime.UtcNow;
        
        return new Dictionary<string, object>
        {
            ["now"] = new Dictionary<string, object>
            {
                // Fecha y hora local
                ["date"] = now.ToString("yyyy-MM-dd"),
                ["dateYYMMDD"] = now.ToString("yyMMdd"),
                // Hora con ceros a la izquierda, para mensajes de ancho fijo
                ["timeHHMM"] = now.ToString("HHmm"),
                ["timeHHMMSS"] = now.ToString("HHmmss"),
                ["time"] = now.ToString("HH:mm:ss"),
                ["datetime"] = now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["iso"] = now.ToString("O"),
                
                // Fecha y hora UTC
                ["utcDate"] = utcNow.ToString("yyyy-MM-dd"),
                ["utcDateYYMMDD"] = utcNow.ToString("yyMMdd"),
                ["utcTime"] = utcNow.ToString("HH:mm:ss"),
                ["utcDatetime"] = utcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                ["utcIso"] = utcNow.ToString("O"),
                
                // Timestamps
                ["timestamp"] = ((DateTimeOffset)now).ToUnixTimeSeconds(),
                ["timestampMs"] = ((DateTimeOffset)now).ToUnixTimeMilliseconds(),
                ["utcTimestamp"] = ((DateTimeOffset)utcNow).ToUnixTimeSeconds(),
                ["utcTimestampMs"] = ((DateTimeOffset)utcNow).ToUnixTimeMilliseconds(),
                
                // Componentes individuales (local)
                ["year"] = now.Year,
                ["month"] = now.Month,
                ["day"] = now.Day,
                ["hour"] = now.Hour,
                ["minute"] = now.Minute,
                ["second"] = now.Second,
                ["dayOfWeek"] = now.DayOfWeek.ToString(),
                ["dayOfYear"] = now.DayOfYear
            }
        };
    }
}
