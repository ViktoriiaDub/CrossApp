using Core.Dto;

namespace Core.Domain;

public sealed class BookCopy
{
    public string Id { get; }
    public string Isbn { get; }
    public string Title { get; }
    public string Author { get; }
    public bool IsIssued { get; private set; }

    // ЛР7: рік видання
    public int Year { get; }

    private BookCopy(
        string id,
        string isbn,
        string title,
        bool isIssued,
        int year,
        string author)
{
     Id = id;
    Isbn = isbn;
    Title = title;
    IsIssued = isIssued;
    Year = year;
    Author = author;
}

    // Фабричний метод з перевіркою інваріантів
    public static BookCopy Create(
    string id,
    string isbn,
    string title,
    bool isIssued = false,
    int year = 0,
    string author = "")
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException(
                "Ідентифікатор примірника не може бути порожнім",
                nameof(id));

        if (string.IsNullOrWhiteSpace(isbn))
            throw new ArgumentException(
                "ISBN не може бути порожнім", nameof(isbn));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException(
                "Назва книги не може бути порожньою", nameof(title));

        // ЛР7: перевірка року видання
        if (year != 0 && (year < 1450 || year > DateTime.Now.Year))
            throw new ArgumentOutOfRangeException(
                nameof(year), "Некоректний рік видання");

        return new BookCopy(
        id.Trim(),
        isbn.Trim().ToUpperInvariant(),
        title.Trim(),
        isIssued,
        year,
        author.Trim()
);
    }

    // Видача примірника
    public void IssueCopy()
    {
        if (IsIssued)
            throw new DomainException(
                $"Примірник книги із ID '{Id}' вже виданий читачеві.");

        IsIssued = true;
    }

    // Повернення примірника
    public void ReturnCopy()
    {
        if (!IsIssued)
            throw new DomainException(
                $"Примірник книги із ID '{Id}' вже знаходиться у бібліотеці.");

        IsIssued = false;
    }

    // Перетворення сутності у DTO
    public BookCopyDto ToDto() =>
    new(Id, Isbn, Title, IsIssued, Year, Author);

    public static BookCopy FromDto(BookCopyDto dto) =>
     Create(
        dto.Id,
        dto.Isbn,
        dto.Title,
        dto.IsIssued,
        dto.Year,
        dto.Author
    );

    public override string ToString() =>
        $"{Id} [{Isbn}] {Title} — " +
        $"{(Year == 0 ? "рік невідомий" : Year.ToString())} — " +
        $"{(IsIssued ? "видана" : "у бібліотеці")}";
}