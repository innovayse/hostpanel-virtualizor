using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

/// <summary>
/// One JSON answer of the Admin API. The documentation gives every answer the same frame: a JSON object that holds an
/// <c>error</c> member when the call failed (HTTP 200 all the same), a <c>done</c> member after a successful write, and
/// the data of the call. The plugin reads the frame here and never reads the text of an error.
/// </summary>
internal sealed class VirtualizorAnswer
{
    /// <summary>
    /// Initializes the answer.
    /// </summary>
    /// <param name="root">The root object, detached from its document.</param>
    private VirtualizorAnswer(JsonElement root)
    {
        Root = root;
    }

    /// <summary>
    /// Gets the root object of the answer.
    /// </summary>
    public JsonElement Root { get; }

    /// <summary>
    /// Gets a value indicating whether the answer carries a refusal: an <c>error</c> member that is not empty. PHP
    /// writes an empty list as <c>[]</c> and an empty map as <c>{}</c>, both read as no error.
    /// </summary>
    public bool HasError => Root.TryGetProperty(VirtualizorActs.Error, out var error) && !IsEmpty(error);

    /// <summary>
    /// Gets a value indicating whether the answer reports a successful write: a <c>done</c> member that is not empty,
    /// <c>false</c>, <c>0</c> or <c>"0"</c>.
    /// </summary>
    public bool IsDone => Root.TryGetProperty(VirtualizorActs.Done, out var done) && !IsEmpty(done);

    /// <summary>
    /// Reads the body of an answer.
    /// </summary>
    /// <param name="text">The body.</param>
    /// <returns>The answer, or <see langword="null"/> when the body is not one JSON object.</returns>
    public static VirtualizorAnswer? TryParse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? new VirtualizorAnswer(document.RootElement.Clone())
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Tells whether a member counts as empty.
    /// </summary>
    /// <param name="value">The member.</param>
    /// <returns><see langword="true"/> for null, false, 0, <c>""</c>, <c>"0"</c>, <c>[]</c> and <c>{}</c>.</returns>
    private static bool IsEmpty(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined or JsonValueKind.False => true,
            JsonValueKind.Number => value.TryGetInt64(out var number) && number == 0,
            JsonValueKind.String => value.GetString() is "" or "0",
            JsonValueKind.Array => value.GetArrayLength() == 0,
            JsonValueKind.Object => !value.EnumerateObject().Any(),
            _ => false,
        };
    }
}
