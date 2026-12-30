namespace AutoCheckExpert.Services;

/// <summary>
/// Bulgu fotoğraflarını veritabanını şişirmeden yerel dosya sisteminde düzenli ve güvenli biçimde saklar.
/// </summary>
public sealed class PhotoStorageService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".webp"
    };

    private readonly string rootDirectory;

    public PhotoStorageService(string? customRoot = null)
    {
        rootDirectory = string.IsNullOrWhiteSpace(customRoot)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoCheckExpert", "Photos")
            : customRoot;
        Directory.CreateDirectory(rootDirectory);
    }

    public string StorePhoto(string sourceFilePath, int inspectionId, int findingId)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
            throw new FileNotFoundException("Seçilen fotoğraf dosyası bulunamadı.", sourceFilePath);

        var ext = Path.GetExtension(sourceFilePath);
        if (!AllowedExtensions.Contains(ext))
            throw new ArgumentException("Yalnızca JPG, PNG, BMP veya WEBP formatında fotoğraf eklenebilir.");

        var folder = Path.Combine(rootDirectory, $"insp_{inspectionId}", $"find_{findingId}");
        Directory.CreateDirectory(folder);

        var targetName = $"photo_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}"[..36] + ext.ToLowerInvariant();
        var targetPath = Path.Combine(folder, targetName);
        File.Copy(sourceFilePath, targetPath, overwrite: true);
        return targetPath;
    }

    public string ReplacePhoto(string? existingStoredPath, string newSourceFilePath, int inspectionId, int findingId)
    {
        var newPath = StorePhoto(newSourceFilePath, inspectionId, findingId);
        DeletePhotoFile(existingStoredPath);
        return newPath;
    }

    public void DeletePhotoFile(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return;
        try
        {
            var full = Path.GetFullPath(storedPath);
            var root = Path.GetFullPath(rootDirectory);
            if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                File.Delete(full);
        }
        catch
        {
            // Dosya kilitliyse veya zaten silindiyse uygulamayı kırmaz.
        }
    }
}
