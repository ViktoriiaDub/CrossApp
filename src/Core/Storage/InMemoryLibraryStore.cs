using System.Collections.Concurrent;
using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

public sealed class InMemoryLibraryStore(
    IEnumerable<BookCopy>? seed = null) : ILibraryStore
{
    private readonly ConcurrentDictionary<string, BookCopy> _items =
        new(
            (seed ?? []).ToDictionary(
                p => p.Id,
                StringComparer.OrdinalIgnoreCase),
            StringComparer.OrdinalIgnoreCase
        );

    // Отримання всіх примірників
    public IReadOnlyList<BookCopy> List() =>
        _items.Values.ToList();

    // Пошук за ID
    public BookCopy? GetById(string id) =>
        _items.TryGetValue(id, out var item)
            ? item
            : null;

    // Додавання примірника
    public void Add(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!_items.TryAdd(item.Id, item))
            throw new DomainException(
                $"Запис з id={item.Id} уже існує.");
    }

    // Оновлення наявного примірника
    public void Update(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);

        while (true)
        {
            if (!_items.TryGetValue(item.Id, out var current))
                throw new DomainException(
                    $"Запис з id={item.Id} не знайдено.");

            if (_items.TryUpdate(item.Id, item, current))
                return;
        }
    }

    // Видалення примірника
    public bool Remove(string id) =>
        _items.TryRemove(id, out _);

    // Пошук за умовою
    public IReadOnlyList<BookCopy> Find(
        Func<BookCopy, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        return List().Where(predicate).ToList();
    }
}