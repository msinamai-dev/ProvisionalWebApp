using Microsoft.AspNetCore.Http;

namespace DrivingLessons.Services;


public static class QuestionImages
{
    private const long MaxBytes = 2 * 1024 * 1024;                      
    private static readonly string[] Allowed = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
    private const string UrlPrefix = "/uploads/questions/";

    public static async Task<(string? Path, string? Error)> SaveAsync(IFormFile? file, string webRoot)
    {
        if (file == null || file.Length == 0) return (null, null);

        if (file.Length > MaxBytes)
            return (null, "The picture must be 2 MB or smaller.");

        var ext = System.IO.Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!Allowed.Contains(ext))
            return (null, "Use a JPG, PNG, GIF or WEBP picture.");

        var head = new byte[12];
        await using (var peek = file.OpenReadStream())
        {
            var read = await peek.ReadAsync(head, 0, head.Length);
            if (read < head.Length || !LooksLikeImage(head))
                return (null, "That file is not a valid picture.");
        }

        var folder = System.IO.Path.Combine(webRoot, "uploads", "questions");
        Directory.CreateDirectory(folder);


        var name = Guid.NewGuid().ToString("N") + ext;
        await using (var fs = File.Create(System.IO.Path.Combine(folder, name)))
        {
            await file.CopyToAsync(fs);
        }
        return (UrlPrefix + name, null);
    }

    public static void Delete(string? path, string webRoot)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith(UrlPrefix)) return;
        var file = System.IO.Path.Combine(webRoot, "uploads", "questions", System.IO.Path.GetFileName(path));
        if (File.Exists(file)) File.Delete(file);
    }

    private static bool LooksLikeImage(byte[] h) =>
        (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) ||                                   
        (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) ||                   
        (h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46) ||                                   
        (h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&
         h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50);                   
}
