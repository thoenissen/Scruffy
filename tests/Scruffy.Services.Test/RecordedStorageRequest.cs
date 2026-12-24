namespace Scruffy.Services.Test;

/// <summary>
/// Request received by the <see cref="StorageServerStub"/>
/// </summary>
/// <param name="Method">HTTP method</param>
/// <param name="Path">Path without the query</param>
/// <param name="ContentType">Content type</param>
/// <param name="ContentEncoding">Content encoding</param>
/// <param name="Authorization">Authorization</param>
/// <param name="Content">Content</param>
internal sealed record RecordedStorageRequest(string Method, string Path, string ContentType, string ContentEncoding, string Authorization, byte[] Content);