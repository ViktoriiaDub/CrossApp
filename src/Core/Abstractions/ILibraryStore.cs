using Core.Domain;

namespace Core.Abstractions;

public interface ILibraryStore
{
    // Синхронні методи попередніх лабораторних

    IReadOnlyList<BookCopy> List();

    BookCopy? GetById(string id);

    void Add(BookCopy item);

    void Update(BookCopy item);

    bool Remove(string id);

    IReadOnlyList<BookCopy> Find(
        Func<BookCopy, bool> predicate);


    // ЛР10: асинхронний контракт

    Task<IReadOnlyList<BookCopy>> ListAsync(
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(List());
    }

    Task<BookCopy?> GetByIdAsync( //результат- примірник чи null
        string id,
        CancellationToken ct = default) //сигнал скасування, default- викликає метод без передачі токена
    {
        ct.ThrowIfCancellationRequested(); 

        return Task.FromResult(GetById(id));//створює завершений task із результатом
    }

    Task AddAsync(
        BookCopy item,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        Add(item);

        return Task.CompletedTask;
    }

    Task UpdateAsync(
        BookCopy item,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        Update(item);

        return Task.CompletedTask;
    }

    Task<bool> RemoveAsync(
        string id,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(Remove(id));
    }
}