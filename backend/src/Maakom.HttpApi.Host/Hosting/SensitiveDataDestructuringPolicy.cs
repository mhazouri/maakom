using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Serilog.Core;
using Serilog.Events;

namespace Maakom;

/// <summary>
/// Defence in depth for structured logging: when an object is destructured into a log event, properties that may hold
/// national identifiers, contact details, location, medical text or credentials are replaced by "***".
/// </summary>
public class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    private static readonly string[] Sensitive =
    [
        "NationalId", "Phone", "PhoneNumber", "AlternativePhone", "Email", "Latitude", "Longitude", "MedicalNotes", "Description",
        "Password", "Secret", "Token", "AccessToken", "RefreshToken", "PassportNumber", "Recipient", "Body"
    ];

    public bool TryDestructure(object value, ILogEventPropertyValueFactory factory, [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        result = null;
        var type = value.GetType();
        if (type.IsPrimitive || value is string || type.IsEnum || !type.Namespace?.StartsWith("Maakom") == true) return false;
        var props = type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(p => p.GetIndexParameters().Length == 0);
        var list = new List<LogEventProperty>();
        foreach (var p in props)
        {
            object? v;
            try { v = p.GetValue(value); } catch { continue; }
            var masked = Sensitive.Any(s => p.Name.Contains(s, StringComparison.OrdinalIgnoreCase));
            list.Add(new LogEventProperty(p.Name, masked ? new ScalarValue("***") : factory.CreatePropertyValue(v, destructureObjects: false)));
        }
        result = new StructureValue(list, type.Name);
        return true;
    }
}
