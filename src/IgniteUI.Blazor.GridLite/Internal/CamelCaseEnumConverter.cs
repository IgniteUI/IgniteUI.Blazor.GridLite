using System.Text.Json;
using System.Text.Json.Serialization;

namespace IgniteUI.Blazor.Controls.Internal;

/// <summary>
/// Serializes enum members as their camelCase names (<c>Ascending</c> → <c>"ascending"</c>), matching the web
/// component's string values, and rejects integers. Used instead of <c>[JsonStringEnumMemberName]</c> on every
/// member: one attribute per enum covers all its members, and <see cref="JsonStringEnumConverter{TEnum}"/>
/// applied as an attribute can't turn off integer values.
/// </summary>
internal class CamelCaseEnumConverter<T> : JsonStringEnumConverter<T>
    where T : struct, Enum
{
    public CamelCaseEnumConverter()
        : base(JsonNamingPolicy.CamelCase, allowIntegerValues: false) { }
}
