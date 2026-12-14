using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Core;
using Core.Domain;
using Core.Events;
using Core.Import;
using Core.Reports;
using Core.Services;
using Core.Storage;
using Xunit;

namespace Core.Tests;

public class LibraryTests
{
    // Фіксований набір даних для тестування звітів
    private static Loan[] TestLoans() =>
    [
        Loan.Open("L-1", "B-1", "R-1", new DateTime(2025, 1, 1)),
        Loan.Open("L-2", "B-2", "R-1", new DateTime(2025, 1, 5)),
        Loan.Open("L-3", "B-3", "R-2", new DateTime(2025, 1, 20)),
        Loan.Open("L-4", "B-4", "R-3", new DateTime(2025, 1, 20))
    ];

    // 1. Повернення невиданого примірника
    [Fact]
    public void Return_NotIssued_Throws_AndKeepsState()
    {
        var store = new InMemoryLibraryStore();
        var service = new LoanService(store);

        var book = service.AddBookCopy("ISBN-1", "Test book");

        Assert.Throws<DomainException>(() => book.ReturnCopy());

        Assert.False(store.GetById(book.Id)!.IsIssued);
    }

    // 2. Перевірка події додавання книги
    [Fact]
    public void Add_RaisesChangedExactlyOnce()
    {
        var service = new LoanService(new InMemoryLibraryStore());
        var events = new List<LibraryChangedEventArgs>();

        service.Changed += (_, e) => events.Add(e);

        service.AddBookCopy("ISBN-2", "Test book");

        Assert.Single(events);
        Assert.Equal(LibraryChangeKind.BookAdded, events[0].Kind);
    }

    // 3. Перевірка звіту прострочених видач
    [Theory]
    [InlineData(10, 0)]
    [InlineData(20, 2)]
    public void OverdueLoans_ReturnsExpectedCount(
        int day, int expected)
    {
        var today = new DateTime(2025, 1, day);

        var result = ReportService.OverdueLoans(
            TestLoans(), today);

        Assert.Equal(expected, result.Count);
    }

    // 4. Перевірка детермінованого Top-N
    [Fact]
    public void TopReaders_IsDeterministic()
    {
        var result = ReportService.TopReaders(TestLoans(), 2);

        Assert.Equal(
            new[] { "R-1", "R-2" },
            result.Select(r => r.ReaderId).ToArray());
    }

    // 5. Перевірка скасування імпорту
    [Fact]
    public async Task ImportAsync_WhenAlreadyCancelled_Throws()
    {
        using var cts = new CancellationTokenSource();

        await cts.CancelAsync();

        var service = new LoanService(
            new InMemoryLibraryStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(
                new AsyncBookJsonImporter(),
                "any.json",
                cts.Token));
    }

    // 6. Перевірка некоректного запису JSON
    [Fact]
    public async Task ImportAsync_InvalidBook_ThrowsDomainException()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid() + ".json");

        try
        {
            await File.WriteAllTextAsync(path,
                """
                [
                    {
                        "id": "B-1",
                        "isbn": "ISBN-1",
                        "title": "",
                        "year": 2020
                    }
                ]
                """);

            var service = new LoanService(
                new InMemoryLibraryStore());

            await Assert.ThrowsAsync<DomainException>(
                () => service.ImportAsync(
                    new AsyncBookJsonImporter(), path));

            Assert.Empty(service.AllBooks());
        }
        finally
        {
            File.Delete(path);
        }
    }
}