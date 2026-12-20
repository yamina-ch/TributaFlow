using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Services;

public static class FileRules
{
    public const int MaxBytes = 5 * 1024 * 1024;

    /// <summary>Looks at the first bytes of the file. The name and the browser can lie about the type.</summary>
    public static string DetectType(byte[] content)
    {
        if (content.Length is 0 or > MaxBytes) throw new BusinessException("El archivo debe ocupar entre 1 byte y 5 MB.");
        if (content.AsSpan().StartsWith("%PDF-"u8)) return "application/pdf";
        if (content.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47])) return "image/png";
        if (content.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "image/jpeg";
        throw new BusinessException("Solo se admiten archivos PDF, PNG o JPG.");
    }

    public static string SafeName(string name)
    {
        var last = name.Split('/', '\\')[^1];
        var clean = new string(last.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length == 0) return "documento";
        return clean.Length <= 200 ? clean : clean[^200..];
    }
}
