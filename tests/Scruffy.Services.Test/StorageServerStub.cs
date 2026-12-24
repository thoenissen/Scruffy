using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Scruffy.Services.Test;

/// <summary>
/// Local HTTP server which gives the same answer to every request of a storage client
/// </summary>
internal sealed class StorageServerStub : IDisposable
{
    #region Fields

    /// <summary>
    /// HTTP listener
    /// </summary>
    private readonly HttpListener _listener;

    /// <summary>
    /// Received requests
    /// </summary>
    private readonly ConcurrentQueue<RecordedStorageRequest> _requests = [];

    /// <summary>
    /// Status code of the response
    /// </summary>
    private readonly HttpStatusCode _statusCode;

    /// <summary>
    /// Content of the response
    /// </summary>
    private readonly byte[] _content;

    /// <summary>
    /// Is the response never completed?
    /// </summary>
    private readonly bool _isStalling;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="content">Content of the response</param>
    /// <param name="isStalling">Announce more content than is sent and never complete the response?</param>
    public StorageServerStub(HttpStatusCode statusCode, string content, bool isStalling = false)
    {
        _isStalling = isStalling;
        _statusCode = statusCode;
        _content = Encoding.UTF8.GetBytes(content);

        Endpoint = $"127.0.0.1:{GetFreePort()}";

        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://{Endpoint}/");
        _listener.Start();

        _ = AnswerRequests();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Host and port of the server
    /// </summary>
    public string Endpoint { get; }

    /// <summary>
    /// Received requests
    /// </summary>
    public IReadOnlyCollection<RecordedStorageRequest> Requests => _requests;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Get a port on which nothing is listening
    /// </summary>
    /// <returns>Port</returns>
    public static int GetFreePort()
    {
        using (var listener = new TcpListener(IPAddress.Loopback, 0))
        {
            listener.Start();

            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
    }

    /// <summary>
    /// Answers requests until the server is disposed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AnswerRequests()
    {
        try
        {
            while (_listener.IsListening)
            {
                var context = await _listener.GetContextAsync().ConfigureAwait(false);

                using (var content = new MemoryStream())
                {
                    await context.Request.InputStream.CopyToAsync(content).ConfigureAwait(false);

                    _requests.Enqueue(new RecordedStorageRequest(context.Request.HttpMethod,
                                                                 context.Request.Url?.AbsolutePath,
                                                                 context.Request.ContentType,
                                                                 context.Request.Headers["Content-Encoding"],
                                                                 context.Request.Headers["Authorization"],
                                                                 content.ToArray()));
                }

                context.Response.StatusCode = (int)_statusCode;
                context.Response.ContentLength64 = _isStalling ? _content.Length + 1 : _content.Length;

                await context.Response.OutputStream.WriteAsync(_content).ConfigureAwait(false);

                if (_isStalling == false)
                {
                    context.Response.Close();
                }
            }
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
        {
            // The server has been disposed
        }
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _listener.Close();
    }

    #endregion // IDisposable
}