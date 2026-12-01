using System.Globalization;
using System.Text;

namespace Engine;

/// <summary>
/// JSON written by hand: a string quoted, an object put together from members already written. For the browser build,
/// which leaves .NET's JSON library out of its download; what it reads, the browser's JSON.parse reads.
/// </summary>
public static class JsonText
{
    /// <summary><paramref name="value"/> as a JSON string, in quotes and escaped; null as null.</summary>
    public static string Quote(string? value)
    {
        if (value == null) return "null";
        var sb = new StringBuilder(value.Length + 2).Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Bool(bool value) => value ? "true" : "false";

    /// <summary>An object of <paramref name="members"/>, each a name and its value already written as JSON.</summary>
    public static string Object(params (string Name, string Value)[] members) =>
        "{" + string.Join(",", members.Select(m => Quote(m.Name) + ":" + m.Value)) + "}";

    /// <summary>An array of <paramref name="items"/>, each already written as JSON.</summary>
    public static string Array(IEnumerable<string> items) => "[" + string.Join(",", items) + "]";
}
