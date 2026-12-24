using PayloadCMS.DotNet.Internal.Contracts;
using PayloadCMS.DotNet.Internal.Extensions;

namespace PayloadCMS.DotNet.Internal.Upload;

/// <summary>
/// Constructs a <c>FormData</c> body for file upload requests.
///
/// Payload CMS expects <c>file</c> (Blob) and <c>_payload</c>
/// (JSON string) fields.
/// </summary>
internal static class FormDataBuilder
{
    public static MultipartFormDataContent Build(IFileUpload file, Dictionary<string, object?> data)
    {
        var formData = new MultipartFormDataContent();

        formData.AddFileContent(content: file.Content, fileName: file.FileName, mimeType: file.MimeType);

        formData.AddDocumentContent(json: data.ToJsonString());

        return formData;
    }
}
