namespace PayloadCMS.DotNet.Internal.Contracts;

/// <summary>
/// Defines the shape of a file for Payload CMS <c>upload</c> collections.
/// </summary>
internal interface IFileUpload
{
    /// <summary>The binary content of the file.</summary>
    byte[] Content { get; }

    /// <summary>The filename to use for the upload (e.g., "photo.jpg").</summary>
    string FileName { get; }

    /// <summary>The MIME type (e.g., "image/jpeg"). Defaults to <c>application/octet-stream</c>.</summary>
    string MimeType { get; }
}
