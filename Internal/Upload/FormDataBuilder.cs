using System.Text.Json;
using PayloadCMS.DotNet.Internal.Contracts;
using PayloadCMS.DotNet.Internal.Extensions;

namespace PayloadCMS.DotNet.Internal.Upload;

/// <summary>
/// Constructs the multipart body of a file upload request.
/// <para>Payload CMS expects a part named <c>file</c>, with the file, and one named <c>_payload</c>,
/// with the document's data as JSON text.</para>
/// </summary>
internal static class FormDataBuilder
{
    /// <summary>
    /// Builds the multipart body from a file and its document's data.
    /// </summary>
    /// <param name="file">The file to upload.</param>
    /// <param name="data">The document's data.</param>
    /// <returns>The multipart body.</returns>
    /// <exception cref="ArgumentException">If a value is <c>NaN</c> or infinite.</exception>
    /// <exception cref="JsonException">If a value contains itself.</exception>
    public static MultipartFormDataContent Build(IFileUpload file, Dictionary<string, object?> data)
    {
        var formData = new MultipartFormDataContent();

        formData.AddFileContent(content: file.Content, fileName: file.FileName, mimeType: file.MimeType);

        formData.AddDocumentContent(json: data.ToJsonString());

        return formData;
    }
}
