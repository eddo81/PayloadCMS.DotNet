using PayloadCMS.DotNet.Internal.Contracts;

namespace PayloadCMS.DotNet.Public.Upload;

/// <summary>
/// Represents a file to upload to a Payload CMS <c>upload</c> collection.
/// <para>Pass to the <c>file</c> parameter of <c>PayloadSDK.Create</c>,
/// <c>PayloadSDK.UpdateById</c> or <c>PayloadSDK.Update</c>, or to <c>RequestConfig.File</c>.</para>
/// </summary>
/// <param name="Content">The binary content of the file.</param>
/// <param name="FileName">The filename sent with the file part (e.g. <c>photo.jpg</c>).</param>
/// <param name="MimeType">Optional MIME type (e.g. <c>image/jpeg</c>). <c>application/octet-stream</c> when not supplied, or empty.</param>
public sealed record FileUpload(byte[] Content, string FileName, string? MimeType = null) : IFileUpload
{
    private const string DefaultMimeType = "application/octet-stream";
    private readonly string _mimeType = string.IsNullOrEmpty(MimeType) ? DefaultMimeType : MimeType;

    /// <summary>
    /// The MIME type sent with the file part.
    /// <para>When not supplied, or empty, <c>application/octet-stream</c> is used — a multipart part with
    /// no declared type is read as <c>text/plain</c> by the server.</para>
    /// </summary>
    public string MimeType
    {
        get
        {
            return _mimeType;
        }
        init
        {
            _mimeType = string.IsNullOrEmpty(value) ? DefaultMimeType : value;
        }
    }
}
