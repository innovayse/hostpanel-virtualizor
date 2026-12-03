using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Domain;

/// <summary>
/// How Virtualizor answered a call that returns a value: the value, or a final answer the plugin turns into an outcome.
/// </summary>
/// <typeparam name="T">The kind of value a successful answer carries.</typeparam>
public sealed class VirtualizorResult<T>
    where T : class
{
    /// <summary>
    /// The value of a successful answer, or <see langword="null"/> for a failure.
    /// </summary>
    private readonly T? _value;

    /// <summary>
    /// Initializes the result.
    /// </summary>
    /// <param name="value">The value, or <see langword="null"/> for a failure.</param>
    /// <param name="failure">The failure, or <see langword="null"/> for a successful answer.</param>
    private VirtualizorResult(T? value, VirtualizorFailure? failure)
    {
        _value = value;
        Failure = failure;
    }

    /// <summary>
    /// Gets why the call did not succeed, or <see langword="null"/> when it answered with a value.
    /// </summary>
    public VirtualizorFailure? Failure { get; }

    /// <summary>
    /// Gets the value of a successful answer.
    /// </summary>
    /// <exception cref="InvalidOperationException">The answer is a failure and has no value.</exception>
    public T Value => _value ?? throw new InvalidOperationException("A failed answer has no value.");

    /// <summary>
    /// Builds the answer for a value the panel gave.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>A successful result.</returns>
    public static VirtualizorResult<T> Accept(T value)
    {
        return new VirtualizorResult<T>(value, null);
    }

    /// <summary>
    /// Builds the answer for a failure.
    /// </summary>
    /// <param name="failure">Why the call did not succeed.</param>
    /// <returns>A failed result.</returns>
    public static VirtualizorResult<T> Fail(VirtualizorFailure failure)
    {
        return new VirtualizorResult<T>(null, failure);
    }
}
