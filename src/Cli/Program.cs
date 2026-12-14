using Core;
using Core.Reports;
using Core.Abstractions;
using Core.Converters;
using Core.Services;
using Core.Domain;
using Core.Dto;
using Core.Events;
using Core.Import;
using Core.Storage;
using System.Reflection;
using Core.Configuration;
using Microsoft.Extensions.Configuration;

// ЛР9: завантаження конфігурації
var envName = Environment.GetEnvironmentVariable(
    "CROSSAPP_ENVIRONMENT") ?? "Development";

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .AddJsonFile($"appsettings.{envName}.json", optional: true)
    .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
    .AddEnvironmentVariables(prefix: "CROSSAPP_")
    .Build();

var options = config.Get<AppOptions>() ?? new AppOptions();

var legacy = Environment.GetEnvironmentVariable(
    "CROSSAPP_DATA_PATH");

var storage = new StorageOptions
{
    DataPath = string.IsNullOrWhiteSpace(legacy)
        ? options.Storage.DataPath
        : legacy,

    FileName = options.Storage.FileName
};

var storagePath = storage.ResolveFullPath(
    AppContext.BaseDirectory);

Console.WriteLine($"Середовище: {envName}");
Console.WriteLine($"Файл даних: {storagePath}");
Console.WriteLine($"Рівень логування: {options.Logging.MinimumLevel}");
Console.WriteLine($"Термін видачі: {options.Library.LoanDays} днів");

var apiKey = config["Integration:ApiKey"];

Console.WriteLine(string.IsNullOrWhiteSpace(apiKey)
    ? "ApiKey: не заданий"
    : "ApiKey: присутній");
bool useFile = args.Contains("--file");
// ЛР8: асинхронний імпорт
if (args.Contains("--import-async"))
{
    string importPath = args.FirstOrDefault(
        a => !a.StartsWith("--"))
        ?? Path.Combine("data", "sample.json");

    using var cts = new CancellationTokenSource();

    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cts.Cancel();
    };

    // Демонстрація скасування за таймаутом
    if (args.Contains("--cancel"))
    {
        cts.CancelAfter(TimeSpan.FromMilliseconds(1));
    }

    var asyncStore = new InMemoryLibraryStore();
    var asyncService = new LoanService(asyncStore);

    try
    {
        var added = await asyncService.ImportAsync(
            new AsyncBookJsonImporter(),
            importPath,
            cts.Token);

        Console.WriteLine($"Імпортовано записів: {added}");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Імпорт скасовано.");
    }
    catch (DomainException ex)
    {
        Console.WriteLine($"Дані відхилено: {ex.Message}");
    }
    catch (FileNotFoundException)
    {
        Console.WriteLine($"Файл не знайдено: {importPath}");
    }
    catch (System.Text.Json.JsonException ex)
    {
        Console.WriteLine($"Помилка JSON: {ex.Message}");
    }
    catch (IOException ex)
    {
        Console.WriteLine($"Помилка читання: {ex.Message}");
    }

    return 0;
}

string dataPath = storagePath;

// ЛР7: доступні підкоманди
//dod5, підкоманди LINQ-звітів
string[] commands =
{
    "report-top",
    "report-low",
    "report-groups",
    "report-sum",
    "report-deferred",
    "export",
    "import"
};

string? command = args.FirstOrDefault(a =>
    commands.Contains(a));

string path = args.FirstOrDefault(a =>
    !a.StartsWith("--") && !commands.Contains(a))
    ?? Path.Combine(AppContext.BaseDirectory, "data", "sample.csv");

// 1. Початкові дані з імпорту
List<BookCopy> initialCopies = [];

if (File.Exists(path))
{
    string extension = Path.GetExtension(path).ToLowerInvariant();

    ImportResult<BookDto> fileResult = extension switch
    {
        ".csv" => BookCsvImporter.Load(path),
        ".json" => BookJsonImporter.Load(path),
        _ => new ImportResult<BookDto>(
            [], [$"непідтримуваний формат файлу '{extension}'"])
    };

    var copiesResult = BookCopyConverter.Convert(fileResult);
    initialCopies = copiesResult.Items.ToList();

    if (copiesResult.Errors.Count > 0)
    {
        Console.WriteLine(
            $"[Помилки імпорту ({copiesResult.Errors.Count}):]");

        foreach (string error in copiesResult.Errors)
            Console.WriteLine($"   - {error}");

        Console.WriteLine();
    }
}
else
{
    Console.WriteLine($"[Файл імпорту '{path}' не знайдено]\n");
}
// ЛР9: експорт та імпорт JSON
if (command == "export" || command == "import")
{
    try
    {
        var jsonStore = new FileLibraryStore(storagePath);

        if (command == "export")
        {
            int count = jsonStore.Export(initialCopies);

            Console.WriteLine($"Експортовано {count} записів.");
        }
        else
        {
            var books = jsonStore.List();

            Console.WriteLine(
                $"Імпортовано {books.Count} записів.");

            foreach (var book in books)
                Console.WriteLine(book);
        }

        return 0;
    }
    catch (System.Text.Json.JsonException ex)
    {
        Console.WriteLine($"Помилка JSON: {ex.Message}");
        return 1;
    }
    catch (IOException ex)
    {
        Console.WriteLine($"Помилка файлу: {ex.Message}");
        return 1;
    }
    catch (DomainException ex)
    {
        Console.WriteLine($"Дані відхилено: {ex.Message}");
        return 1;
    }
    catch (ArgumentException ex)
    {
        Console.WriteLine($"Некоректні дані: {ex.Message}");
        return 1;
    }
}
bool fileExists = File.Exists(dataPath);

// Ручний DI: вибір реалізації сховища
ILibraryStore store = useFile
    ? new FileLibraryStore(dataPath)
    : new InMemoryLibraryStore(initialCopies);

if (useFile && !fileExists && initialCopies.Count > 0)
{
    foreach (var initialCopy in initialCopies)
        store.Add(initialCopy);

    Console.WriteLine(
        $"[Автоматично створено та заповнено сховище з імпорту: " +
        $"{initialCopies.Count} примірників]\n");
}

// Сервіс отримує сховище через конструктор
var service = new LoanService(store);

Console.WriteLine($"Сховище: {store.GetType().Name}");
Console.WriteLine(
    $"Кількість книг у сховищі: {service.AllBooks().Count}\n");


// ЛАБ. LINQ-звіти

if (command != null)
{
    var books = service.AllBooks();
    var today = DateTime.Today;


    // Демонстраційні видачі
    // Не змінюють стан основного сховища
    var loans = new List<Loan>(); //dod4

    if (books.Count >= 10 &&
    (command == "report-top" || command == "report-low"))
    {
        loans = new List<Loan>
        {
            Loan.Open("L-01", books[0].Id, "R-01",
                today.AddDays(-25)),

            Loan.Open("L-02", books[1].Id, "R-01",
                today.AddDays(-20)),

            Loan.Open("L-03", books[2].Id, "R-01",
                today.AddDays(-5)),

            Loan.Open("L-04", books[3].Id, "R-02",
                today.AddDays(-18)),

            Loan.Open("L-05", books[4].Id, "R-02",
                today.AddDays(-3)),

            Loan.Open("L-06", books[5].Id, "R-03",
                today.AddDays(-16)),

            Loan.Open("L-07", books[6].Id, "R-03",
                today.AddDays(-2)),

            Loan.Open("L-08", books[7].Id, "R-04",
                today.AddDays(-10)),

            Loan.Open("L-09", books[8].Id, "R-05",
                today.AddDays(-7)),

            Loan.Open("L-10", books[9].Id, "R-06",
                today.AddDays(-1))
        };
    }

    switch (command) //dod5, вибір звіту
    {
        // Звіт 1: топ-5 читачів
        case "report-top":
        {
            Console.WriteLine("=== ТОП-5 ЧИТАЧІВ ===");
            Console.WriteLine($"{"Читач",-15} {"Видачі",10}"); //dod5, вирівнювання

            foreach (var row in ReportService.TopReaders(loans, 5))
            {
                Console.WriteLine(
                    $"{row.ReaderId,-15} {row.LoanCount,10}");
            }

            break;
        }

        // Звіт 2: прострочені видачі
        case "report-low":
        {
            Console.WriteLine("=== ПРОСТРОЧЕНІ ВИДАЧІ ===");

            Console.WriteLine(
                $"{"Видача",-10} {"Читач",-10} " +
                $"{"Термін",-15} {"Днів",8}");

            foreach (var row in
                ReportService.OverdueLoans(loans, today))
            {
                Console.WriteLine(
                    $"{row.LoanId,-10} {row.ReaderId,-10} " +
                    $"{row.DueDate:dd.MM.yyyy}      " +
                    $"{row.DaysOverdue,8}");
            }

            break;
        }

        // Звіт 3: групування видань за роком
        case "report-groups":
        {
            Console.WriteLine("=== ГРУПУВАННЯ ЗА РОКОМ ===");

            Console.WriteLine(
                $"{"Рік",-10} {"Видань",10} {"Примірників",15}");

            foreach (var row in ReportService.ByYear(books))
            {
                Console.WriteLine(
                    $"{row.Year,-10} {row.Count,10} " +
                    $"{row.TotalCopies,15}");
            }

            break;
        }

        // Звіт 4: агрегатні показники
        case "report-sum":
        {
            var t = ReportService.Totals(books);

            Console.WriteLine("=== СТАТИСТИКА БІБЛІОТЕКИ ===");

            Console.WriteLine(
                $"Унікальних видань: {t.Items}");

            Console.WriteLine(
                $"Усього примірників: {t.Total}");

            Console.WriteLine(
                $"Середня кількість: {t.Average:F2}");

            Console.WriteLine(
                $"Максимальна кількість: {t.Max}");

            break;
        }

        // Демонстрація відкладеного виконання
        case "report-deferred": //dod6
        {
            Console.WriteLine("=== ВІДКЛАДЕНЕ ВИКОНАННЯ ===");

            var source = new List<BookCopy>
            {
                BookCopy.Create("D-01", "ISBN-01", "Книга 1"),
                BookCopy.Create("D-02", "ISBN-02", "Книга 2")
            };

            // Створення запиту без негайного виконання
            var query = ReportService.AvailableBooks(source); //dod6 створення запиту

            Console.WriteLine($"До змін: {query.Count()}");

            // Зміна початкової колекції
            source.Add(
                BookCopy.Create("D-03", "ISBN-03", "Книга 3"));

            Console.WriteLine(
                $"Після додавання: {query.Count()}");

            // Матеріалізація результату
            var snapshot = query.ToList();

            // Очищення початкової колекції
            source.Clear();

            Console.WriteLine(
                $"Після очищення: {query.Count()}");

            Console.WriteLine(
                $"У знімку залишилось: {snapshot.Count}");

            break;
        }
    }

    // Завершення роботи після виконання звіту
    return 0;
}

// ==================================================
// ЛР6. Події та делегати
// ==================================================

// Підписка локальним методом
// Вивід у консоль + запис у logs/app.log
var logPath = Path.Combine(
    AppContext.BaseDirectory, "logs", "app.log"); // dod7

Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

// Перший підписник: логування
void OnLibraryChanged(object? sender, LibraryChangedEventArgs e)
{
    string details = e.Kind switch
    {
        LibraryChangeKind.BookAdded =>
            "додано новий примірник до бібліотеки",

        LibraryChangeKind.CopyIssued =>
            $"видано читачу {e.ReaderId} до дати {e.DueDate:yyyy-MM-dd}",

        LibraryChangeKind.CopyReturned =>
            $"повернуто читачем {e.ReaderId}",

        LibraryChangeKind.LoanCanceled =>
            $"видачу скасовано (читач {e.ReaderId})",

        _ => string.Empty
    };

    var line =
        $"{e.At:HH:mm:ss} {e.Kind,-13} [{e.CopyId}] -> {details}";

    Console.WriteLine($"  [LOG] {line}"); // dod3

    // Виняток у підписнику не повинен ламати бізнес-операцію
    try
    {
        File.AppendAllText(
            logPath, line + Environment.NewLine);
    }
    catch (Exception ex)
        when (ex is IOException or UnauthorizedAccessException)
    {
        Console.WriteLine(
            $"  [LOG] Не вдалося записати у файл: {ex.Message}");
    }
}

service.Changed += OnLibraryChanged; // dod4

// Другий підписник: лічильник подій
int changes = 0;

service.Changed += (_, _) =>
{
    changes++;
    Console.WriteLine($"  [COUNT] {changes}");
};

// КРОК 5: Демонстрація подій та відписки
Console.WriteLine(
    "=== Крок 5: Демонстрація подій та відписки ===");

BookCopy added1 = service.AddBookCopy(
    "978-966-03-1234-5", "Кобзар");

Loan loan1 = service.IssueBook(
    added1.Id, "Reader-Ivan", DateTime.Now);

service.ReturnBook(loan1.Id, added1.Id, DateTime.Now);

Console.WriteLine(
    $"Подій отримано (очікується 3): {changes}\n");

// Відписка логера
service.Changed -= OnLibraryChanged; // dod5

Console.WriteLine(
    "--- Виконано відписку логера " +
    "(service.Changed -= OnLibraryChanged) ---");

BookCopy added2 = service.AddBookCopy(
    "978-966-03-9999-1", "Тіні забутих предків");

Loan loan2 = service.IssueBook(
    added2.Id, "Reader-Olena", DateTime.Now);

Console.WriteLine(
    $"Подій отримано після тихих операцій (очікується 5): {changes}");

Console.WriteLine(
    $"Стан книги '{added2.Title}' у сховищі: " +
    $"{(service.FindBook(added2.Id)?.IsIssued == true
        ? "видана" : "у бібліотеці")}\n");

// Повторна підписка логера
service.Changed += OnLibraryChanged;

// КРОК 6: Сценарій відмови
Console.WriteLine(
    "=== Крок 6: Сценарій відмови (виняток є, події немає) ===");

TryDo("Спроба видати неіснуючий примірник",
    () => service.IssueBook(
        "wrong-id-12345", "Reader-Oleh", DateTime.Now));

TryDo("Спроба повторно видати вже видану книгу",
    () => service.IssueBook(
        added2.Id, "Reader-Petro", DateTime.Now));

TryDo("Спроба додати книгу з порожнім ISBN",
    () => service.AddBookCopy("   ", "Книга без ISBN"));

TryDo("Спроба повернути книгу раніше за дату видачі",
    () => service.ReturnBook(
        loan2.Id, added2.Id, DateTime.Now.AddDays(-30)));

Console.WriteLine(
    $"Лічильник подій після невдалих операцій " +
    $"не змінився (очікується 5): {changes}\n");

// КРОК 6.1: Скасування видачі
Console.WriteLine("=== Крок 6.1: Скасування видачі ===");

BookCopy added3 = service.AddBookCopy(
    "978-966-03-7777-7", "Беззоряне море");

Loan loan3 = service.IssueBook(
    added3.Id, "Reader-Anna", DateTime.Now);

service.CancelLoan(loan3.Id, added3.Id);

Console.WriteLine(
    $"Подій отримано (очікується 8): {changes}");

Console.WriteLine(
    $"Стан книги '{added3.Title}': " +
    $"{(service.FindBook(added3.Id)?.IsIssued == true
        ? "видана" : "у бібліотеці")}\n");

// КРОК 7: Делегат Func<BookCopy, bool>
Console.WriteLine(
    "=== Крок 7: Пошук через Func<BookCopy, bool> ===");

var issuedBooks = service.SearchBooks(b => b.IsIssued);

Console.WriteLine(
    $"Зараз видано книг читачам: {issuedBooks.Count}");

foreach (var book in issuedBooks)
{
    Console.WriteLine($"   - {book}");
}

var availableBooks = service.SearchBooks(b => !b.IsIssued);

Console.WriteLine(
    $"Вільних книг у бібліотеці: {availableBooks.Count}");

Console.WriteLine(
    $"\nФайл журналу збережено за шляхом: {logPath}");

Console.WriteLine("=== Кінець роботи програми ===");

return 0;

// Допоміжний метод для перевірки винятків
static void TryDo(string rule, Action action)
{
    try
    {
        action();

        Console.WriteLine(
            $"{rule}\n    ВИНЯТОК НЕ СПРАЦЮВАВ - інваріант відсутній!");
    }
    catch (Exception ex)
    {
        string message = ex.Message.Split('\n')[0].TrimEnd();

        int p = message.IndexOf(
            " (Parameter", StringComparison.Ordinal);

        if (p >= 0)
            message = message[..p];

        Console.WriteLine(
            $"[Очікувана помилка] {rule} -> " +
            $"{ex.GetType().Name}: {message}");
    }
}
