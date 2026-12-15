using Api.Contracts;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class BookEndpoints
{
    // Перетворення групи примірників на DTO
    private static readonly SemaphoreSlim WriteLock = new(1, 1);
    private static BookDto ToBookDto(
        IEnumerable<BookCopy> copies)
    {
        var items = copies.ToList();
        var first = items.First();

        return new BookDto(
            first.Isbn,
            first.Isbn,
            first.Title,
            first.Author,
            first.Year,
            items.Count
        );
    }

    public static void MapBooks(this WebApplication app)
    {
        var group = app.MapGroup("/api/books") //MapGroup- об'єднує маршрути зі спільним початком адреси
            .WithTags("Books");

        // GET: отримання всіх книг
        group.MapGet("/", async (
            ILibraryStore store,
            string? author,
            CancellationToken ct) =>
        {
            var copies = await store.ListAsync(ct);

            var books = copies
                .GroupBy(
                    b => b.Isbn,
                    StringComparer.OrdinalIgnoreCase)
                .Select(g => ToBookDto(g))
                .Where(b =>
                    string.IsNullOrWhiteSpace(author) ||
                    b.Author.Contains(
                        author,
                        StringComparison.OrdinalIgnoreCase))
                .OrderBy(b => b.Title)
                .ToList();

            return TypedResults.Ok(books);
        });

        // GET: отримання конкретної книги
        group.MapGet("/{id}", async Task<
            Results<Ok<BookDto>, NotFound>> (
            string id,
            ILibraryStore store,
            CancellationToken ct) =>
        {
            var copies = await store.ListAsync(ct);

            var found = copies
                .Where(b => string.Equals(
                    b.Isbn,
                    id,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (found.Count == 0)
                return TypedResults.NotFound();

            return TypedResults.Ok(ToBookDto(found));
        });
        // POST: додавання нової книги
        group.MapPost("/", async Task<
            Results<Created<BookDto>, ValidationProblem, Conflict>> (
            SaveBookRequest request,
            ILibraryStore store,
         CancellationToken ct) =>
    {
    // Валідація вхідних даних
    if (!request.TryValidate(out var errors))
        return TypedResults.ValidationProblem(errors);

    var isbn = request.Isbn.Trim().ToUpperInvariant();

    await WriteLock.WaitAsync(ct);

    try
    {
        var existing = await store.ListAsync(ct);

        // Перевірка унікальності ISBN
        if (existing.Any(b => string.Equals(
            b.Isbn,
            isbn,
            StringComparison.OrdinalIgnoreCase)))
        {
            return TypedResults.Conflict();
        }

        var created = new List<BookCopy>();

        // Створення фізичних примірників
        for (int i = 0; i < request.Copies; i++)
        {
            var copy = BookCopy.Create(
                id: Guid.NewGuid().ToString("N"),
                isbn: isbn,
                title: request.Title,
                year: request.Year,
                author: request.Author
            );

            created.Add(copy);
        }

        ct.ThrowIfCancellationRequested();

        foreach (var copy in created)
        {
            await store.AddAsync(copy);
        }

        var dto = ToBookDto(created);

        return TypedResults.Created(
            $"/api/books/{Uri.EscapeDataString(dto.Id)}",
            dto
        );
    }
    finally
    {
        WriteLock.Release();
    }
    });
    // PUT: оновлення книги
group.MapPut("/{id}", async Task<
    Results<Ok<BookDto>, NotFound, ValidationProblem, Conflict>> (
    string id,
    SaveBookRequest request,
    ILibraryStore store,
    CancellationToken ct) =>
{
    if (!request.TryValidate(out var errors))
        return TypedResults.ValidationProblem(errors);

    var isbn = request.Isbn.Trim().ToUpperInvariant();

    await WriteLock.WaitAsync(ct);

    try
    {
        var all = await store.ListAsync(ct);

        var existing = all
            .Where(b => string.Equals(
                b.Isbn, id,
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (existing.Count == 0)
            return TypedResults.NotFound();

        // ISBN є ідентифікатором, тому не змінюємо його
        if (!string.Equals(
            isbn, id,
            StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.Conflict();
        }

        // Виданий примірник не можна видаляти
        var issued = existing.Count(b => b.IsIssued);

        if (request.Copies < issued)
            return TypedResults.Conflict();

        var ordered = existing
            .OrderByDescending(b => b.IsIssued)
            .ToList();

        var updated = new List<BookCopy>();

        // Оновлення наявних примірників
        foreach (var old in ordered.Take(request.Copies))
        {
            var copy = BookCopy.Create(
                id: old.Id,
                isbn: isbn,
                title: request.Title,
                isIssued: old.IsIssued,
                year: request.Year,
                author: request.Author
            );

            updated.Add(copy);
        }

        // Створення додаткових примірників
        while (updated.Count < request.Copies)
        {
            var copy = BookCopy.Create(
                id: Guid.NewGuid().ToString("N"),
                isbn: isbn,
                title: request.Title,
                year: request.Year,
                author: request.Author
            );

            updated.Add(copy);
        }

        ct.ThrowIfCancellationRequested();

        foreach (var copy in updated)
        {
            if (existing.Any(b => b.Id == copy.Id))
                await store.UpdateAsync(copy);
            else
                await store.AddAsync(copy);
        }

        // Видалення зайвих примірників
        foreach (var old in ordered.Skip(request.Copies))
        {
            await store.RemoveAsync(old.Id);
        }

        return TypedResults.Ok(ToBookDto(updated));
    }
    finally
    {
        WriteLock.Release();
    }
});
// DELETE: видалення книги
group.MapDelete("/{id}", async Task<
    Results<NoContent, NotFound, Conflict>> (
    string id,
    ILibraryStore store,
    CancellationToken ct) =>
{
    await WriteLock.WaitAsync(ct);

    try
    {
        var all = await store.ListAsync(ct);

        var existing = all
            .Where(b => string.Equals(
                b.Isbn, id,
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Перевірка наявності книги
        if (existing.Count == 0)
            return TypedResults.NotFound();

        // Заборона видалення виданих примірників
        if (existing.Any(b => b.IsIssued))
            return TypedResults.Conflict();

        ct.ThrowIfCancellationRequested();

        // Видалення всіх примірників книги
        foreach (var copy in existing)
        {
            await store.RemoveAsync(copy.Id);
        }

        return TypedResults.NoContent();
    }
    finally
    {
        WriteLock.Release();
    }
});
    }
}