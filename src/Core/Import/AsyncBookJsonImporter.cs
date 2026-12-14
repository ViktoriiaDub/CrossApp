using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Import;

public sealed class AsyncBookJsonImporter : IBookImporter
{
    public async Task<IReadOnlyList<BookCopy>> LoadAsync(
        string path,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4096,
            useAsync: true);

        var options = new JsonSerializerOptions
    {
         PropertyNameCaseInsensitive = true,
         NumberHandling = System.Text.Json.Serialization
           .JsonNumberHandling.AllowReadingFromString
    };

        var dtos = await JsonSerializer
            .DeserializeAsync<List<BookDto>>(
                stream, options, ct)
            ?? throw new DomainException(
                "JSON-файл не містить списку книг.");

        var result = new List<BookCopy>();

        for (int i = 0; i < dtos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                var dto = dtos[i];

                if (dto is null ||
                    string.IsNullOrWhiteSpace(dto.Id))
                {
                    throw new ArgumentException(
                        "ID книги не може бути порожнім.");
                }

                var copy = BookCopy.Create(
                    $"COPY-{dto.Id}-{i + 1}",
                    dto.Isbn,
                    dto.Title,
                    year: dto.Year);

                result.Add(copy);
            }
            catch (ArgumentException ex)
            {
                throw new DomainException(
                    $"Запис {i + 1}: {ex.Message}", ex);
            }
        }

        return result;
    }
}