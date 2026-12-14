using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using System.Text.Encodings.Web;
using Core.Dto; // Простір імен, де лежить BookDto

namespace Core.Storage;

public sealed class FileLibraryStore(string path) : ILibraryStore
{
    private static readonly JsonSerializerOptions Options = new()
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
}; //форматування джисон
    private readonly Dictionary<string, BookCopy> _cache = new(StringComparer.OrdinalIgnoreCase); //словник у пам'яті де зберігаються завантажені книги
    private readonly string _path = Path.GetFullPath(path); //повний шлях до файлу json
    private bool _loaded; //прапорець стану зчитування файлів із диска в _cache

private void EnsureLoaded()
{
    if (_loaded) return;

    if (File.Exists(_path))
    {
        var dtos = JsonSerializer.Deserialize<List<BookCopyDto>>(
            File.ReadAllText(_path), Options) ?? [];

        _cache.Clear();

        foreach (var dto in dtos)
        {
            var book = BookCopy.FromDto(dto);
            _cache[book.Id] = book;
        }
    }

    _loaded = true;
}
    //збереження на диск
    private void Flush()
{
    Directory.CreateDirectory(
        Path.GetDirectoryName(_path)!);

    var dtos = _cache.Values
        .Select(book => book.ToDto())
        .ToList();

    var tmp = _path + ".tmp";

    File.WriteAllText(
        tmp,
        JsonSerializer.Serialize(dtos, Options));

    File.Move(tmp, _path, overwrite: true);
}
public int Export(IEnumerable<BookCopy> books)
{
    var items = books.ToList();

    _cache.Clear();

    foreach (var book in items)
    {
        _cache[book.Id] = book;
    }

    _loaded = true;

    Flush();

    return _cache.Count;
}
//публічні методи контракту ILibraryStore
    public IReadOnlyList<BookCopy> List() //викликає ensure і бере дані з _cache
    {
        EnsureLoaded();
        return _cache.Values.ToList();
    }

    public BookCopy? GetById(string id) //те саме
    {
        EnsureLoaded();
        return _cache.GetValueOrDefault(id);
    }
    //спочатку викликають ensure тоді змінюють _cache і викликають flash щоб зберегти зміни 
    public void Add(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EnsureLoaded();
        if (_cache.ContainsKey(item.Id))
            throw new DomainException($"Запис з id={item.Id} уже існує.");
        _cache.Add(item.Id, item);
        Flush();
    }

    public void Update(BookCopy item)
    {
        EnsureLoaded();
        _cache[item.Id] = item;
        Flush();
    }

    public bool Remove(string id)
    {
        EnsureLoaded();
        if (!_cache.Remove(id)) return false;
        Flush();
        return true;
    }
    // ще раз використовує List і фільтрує результат
    public IReadOnlyList<BookCopy> Find(Func<BookCopy, bool> predicate)
{
    ArgumentNullException.ThrowIfNull(predicate);
    return List().Where(predicate).ToList();
}
}