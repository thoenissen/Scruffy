using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Scruffy.Services.Test;

/// <summary>
/// Answers every request with a bad request
/// </summary>
internal sealed class ErrorMessageHandler : HttpMessageHandler
{
    #region Fields

    /// <summary>
    /// Content of the response
    /// </summary>
    private readonly string _content;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="content">Content of the response</param>
    public ErrorMessageHandler(string content)
    {
        _content = content;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Count of received requests
    /// </summary>
    public int RequestCount { get; private set; }

    #endregion // Properties

    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestCount++;

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
                               {
                                   Content = new StringContent(_content)
                               });
    }

    #endregion // HttpMessageHandler
}