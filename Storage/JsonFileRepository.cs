using System.Text.Encodings.Web;
using System.Text.Json;

namespace Library.Storage;

// Сховище даних бібліотеки у форматі JSON
public class JsonFileRepository : IRepository
{
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions;

    public JsonFileRepository(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("Шлях до файлу не може бути порожнім.", nameof(filePath));
        }

        _filePath = filePath;
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
    }

    public LibraryData Load()
    {
        if (!File.Exists(_filePath))
        {
            return new LibraryData();
        }

        string json = File.ReadAllText(_filePath);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new LibraryData();
        }

        try
        {
            return JsonSerializer.Deserialize<LibraryData>(json, _jsonOptions) ?? new LibraryData();
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"Не вдалося прочитати файл даних '{_filePath}': {ex.Message}", ex);
        }
    }

    public void Save(LibraryData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(data, _jsonOptions);
        File.WriteAllText(_filePath, json);
    }
}
