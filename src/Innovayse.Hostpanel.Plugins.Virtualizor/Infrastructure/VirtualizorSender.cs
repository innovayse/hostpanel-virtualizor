using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualizor.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualizor.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport made for the panel and reads its answer within
/// <see cref="VirtualizorLimits"/>, which <see cref="PluginHttp"/> keeps. A JSON object without an error is the
/// answer; one with a non empty <c>error</c> is a refusal (<see cref="VirtualizorFailure.Refused"/>), whose text is not
/// read. Everything else (a status other than 2xx, a redirect, an answer from another address, a body that is not one
/// JSON object, an answer that is too large or too slow, a panel that cannot be reached or whose certificate is not
/// trusted) is thrown as a <see cref="VirtualizorApiException"/> with a kind and no inner exception, because the
/// address of every request carries the API key and password. It logs the label of a call and the HTTP status and
/// nothing else: no address, no body, no panel text.
/// </summary>
internal sealed class VirtualizorSender
{
    /// <summary>
    /// The media type the plugin asks for.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool and its certificate checks.
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Sends a request under a deadline and reads a body up to a limit.
    /// </summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where the panel answers and the credentials the requests carry.
    /// </summary>
    private readonly VirtualizorEndpoint _endpoint;

    /// <summary>
    /// Structured logger; it never receives an address, a credential or the panel's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// How much of an answer is read and for how long.
    /// </summary>
    private readonly VirtualizorLimits _limits;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="client">The client the host's transport made for the panel.</param>
    /// <param name="endpoint">Where the panel answers and the credentials.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    public VirtualizorSender(
        HttpClient client,
        VirtualizorEndpoint endpoint,
        ILogger logger,
        VirtualizorLimits limits,
        TimeProvider time)
    {
        _client = client;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
    }

    /// <summary>
    /// Sends a call and reads its answer.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or <see cref="VirtualizorFailure.Refused"/>.</returns>
    /// <exception cref="VirtualizorApiException">The outcome is unknown.</exception>
    public async Task<VirtualizorResult<VirtualizorAnswer>> SendAsync(VirtualizorCall call, CancellationToken ct)
    {
        using var message = BuildMessage(call);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(_client, message, _limits.Deadline, ct);
        }
        catch (PluginHttpException exception)
        {
            throw Translate(call, null, exception);
        }

        using (response)
        {
            string text;
            try
            {
                RequirePanelAnswer(call, response);
                var bytes = await _http.ReadBoundedAsync(response, _limits.MaxBodyBytes, _limits.Deadline, ct);
                text = Encoding.UTF8.GetString(bytes);
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, response.StatusCode, exception);
            }

            return Classify(call, response.StatusCode, text);
        }
    }

    /// <summary>
    /// Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer had arrived.</param>
    /// <param name="exception">The fault; nothing of it is logged or kept.</param>
    /// <returns>The exception to throw.</returns>
    private static VirtualizorApiException Translate(
        VirtualizorCall call,
        HttpStatusCode? status,
        PluginHttpException exception)
    {
        var (kind, problem) = exception.Fault switch
        {
            PluginHttpFault.TooLarge => (VirtualizorApiFailureKind.Unexpected, "the answer is larger than the plugin reads"),
            PluginHttpFault.UnexpectedHost => (VirtualizorApiFailureKind.Unexpected, "the answer did not come from the panel's address"),
            PluginHttpFault.TimedOut => (VirtualizorApiFailureKind.TimedOut, "the panel did not answer within the deadline"),
            PluginHttpFault.Transport => (VirtualizorApiFailureKind.Unreachable, "the panel could not be reached or its certificate is not trusted"),
            _ => (VirtualizorApiFailureKind.Unexpected, "the request failed"),
        };
        return status is { } code
            ? new VirtualizorApiException(kind, call.Operation, code, problem)
            : new VirtualizorApiException(kind, call.Operation, problem);
    }

    /// <summary>
    /// Makes sure an answer is not a redirect and came from the panel's own address. A redirect is never followed: it
    /// would carry the credentials in its query to wherever it points.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <exception cref="VirtualizorApiException">The answer is a redirect.</exception>
    /// <exception cref="PluginHttpException">The answer came from another address.</exception>
    private void RequirePanelAnswer(VirtualizorCall call, HttpResponseMessage response)
    {
        if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                call.Operation,
                response.StatusCode,
                "the panel answered with a redirect");
        }

        PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
    }

    /// <summary>
    /// Classifies an answer that came from the panel.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The body.</param>
    /// <returns>The answer, or a refusal.</returns>
    /// <exception cref="VirtualizorApiException">The answer is not a success with the panel's JSON.</exception>
    private VirtualizorResult<VirtualizorAnswer> Classify(VirtualizorCall call, HttpStatusCode status, string text)
    {
        if ((int)status is < 200 or > 299)
        {
            throw new VirtualizorApiException(
                status >= HttpStatusCode.InternalServerError
                    ? VirtualizorApiFailureKind.ServerError
                    : VirtualizorApiFailureKind.Unexpected,
                call.Operation,
                status,
                "unexpected answer");
        }

        var answer = VirtualizorAnswer.TryParse(text)
            ?? throw new VirtualizorApiException(
                VirtualizorApiFailureKind.Unexpected,
                call.Operation,
                status,
                "the answer is not the panel's JSON");
        if (answer.HasError)
        {
            _logger.LogWarning("Virtualizor {Operation} was refused by the panel.", call.Operation);
            return VirtualizorResult<VirtualizorAnswer>.Fail(VirtualizorFailure.Refused);
        }

        return VirtualizorResult<VirtualizorAnswer>.Accept(answer);
    }

    /// <summary>
    /// Builds the request of a call. The credentials go into the address, as the documentation requires; a POST carries
    /// its fields as a form body.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(VirtualizorCall call)
    {
        var method = call.Form is null ? HttpMethod.Get : HttpMethod.Post;
        var message = new HttpRequestMessage(method, _endpoint.Resolve(call.Query));
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (call.Form is { } form)
        {
            message.Content = new FormUrlEncodedContent(form);
        }

        return message;
    }
}
