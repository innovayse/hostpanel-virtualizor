using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

/// <summary>
/// One call to the Admin API, described before it is sent. A read or a power action is a GET with every argument in
/// the query; a create or an edit is a POST with its fields in a form body, as the documentation says.
/// </summary>
/// <param name="Operation">The label of the call, used in log lines and exception messages; never a value.</param>
/// <param name="Query">The arguments of the address, starting with <c>act</c>; the credentials are added later.</param>
/// <param name="Form">The form fields of a POST, or <see langword="null"/> for a GET. May hold a password.</param>
internal sealed record VirtualizorCall(
    string Operation,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    IReadOnlyList<KeyValuePair<string, string>>? Form)
{
    /// <summary>
    /// Describes a GET.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="act">The name of the call.</param>
    /// <param name="arguments">The other arguments.</param>
    /// <returns>The call.</returns>
    public static VirtualizorCall Get(string operation, string act, params KeyValuePair<string, string>[] arguments)
    {
        return new VirtualizorCall(operation, [new(VirtualizorActs.Act, act), .. arguments], null);
    }

    /// <summary>
    /// Describes a POST.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="query">The arguments of the address, starting with <c>act</c>.</param>
    /// <param name="form">The form fields.</param>
    /// <returns>The call.</returns>
    public static VirtualizorCall Post(
        string operation,
        IReadOnlyList<KeyValuePair<string, string>> query,
        IReadOnlyList<KeyValuePair<string, string>> form)
    {
        return new VirtualizorCall(operation, query, form);
    }

    /// <summary>
    /// Describes the call without its form, which can hold a password.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return $"VirtualizorCall {{ Operation = {Operation}, Form = {(Form is null ? "none" : "***")} }}";
    }
}
