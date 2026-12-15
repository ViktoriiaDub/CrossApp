namespace Api.Contracts;

public sealed record SaveBookRequest(
    string Isbn,
    string Title,
    string Author,
    int Year,
    int Copies
)
{
    public bool TryValidate(
        out Dictionary<string, string[]> errors)
    {
        var found = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(Isbn) ||
            Isbn.Length > 20)
        {
            found["isbn"] =
                ["ISBN обов'язковий, до 20 символів."];
        }

        if (string.IsNullOrWhiteSpace(Title) ||
            Title.Length > 200)
        {
            found["title"] =
                ["Назва обов'язкова, до 200 символів."];
        }

        if (string.IsNullOrWhiteSpace(Author) ||
            Author.Length > 150)
        {
            found["author"] =
                ["Автор обов'язковий, до 150 символів."];
        }

        if (Year < 1450 || Year > DateTime.Now.Year)
        {
            found["year"] =
                ["Некоректний рік видання."];
        }

        if (Copies < 1 || Copies > 1000)
        {
            found["copies"] =
                ["Кількість примірників має бути від 1 до 1000."];
        }

        errors = found;

        return found.Count == 0;
    }
}