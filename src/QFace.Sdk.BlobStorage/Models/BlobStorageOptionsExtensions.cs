namespace QFace.Sdk.BlobStorage.Models;

public static class BlobStorageOptionsExtensions
{
    public static string GetTemplateStoragePrefix(this BlobStorageOptions options) =>
        string.IsNullOrEmpty(options.TemplateStorage.Prefix.TrimEnd('/'))
            ? "templates/emails"
            : options.TemplateStorage.Prefix.TrimEnd('/');
}
