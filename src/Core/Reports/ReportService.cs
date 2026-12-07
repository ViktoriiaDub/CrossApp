using System;
using System.Collections.Generic;
using System.Linq;
using Core.Domain;
using Core.Services;

namespace Core.Reports;

public static class ReportService
{
    // 1. Прострочені видачі:
    // фільтрація, сортування, проєкція
    public static IReadOnlyList<OverdueLoanLine> OverdueLoans(
        IEnumerable<Loan> source, DateTime today) =>
        source
            .Where(l => l.Status == LoanStatus.Open &&
                l.IssuedOn.Date.AddDays(LoanService.DefaultLoanDays)
                < today.Date)
            .OrderBy(l => l.IssuedOn)
            .ThenBy(l => l.Id, StringComparer.Ordinal)
            .Select(l => new OverdueLoanLine(
                l.Id,
                l.CopyId,
                l.ReaderId,
                l.IssuedOn,
                l.IssuedOn.AddDays(LoanService.DefaultLoanDays),
                (today.Date - l.IssuedOn.Date
                    .AddDays(LoanService.DefaultLoanDays)).Days))
            .ToList();

    // 2. Топ-N читачів за кількістю видач
    public static IReadOnlyList<ReaderSummary> TopReaders(
        IEnumerable<Loan> source, int n) =>
        source
            .Where(l => l.Status != LoanStatus.Cancelled)
            .GroupBy(l => l.ReaderId, StringComparer.Ordinal)
            .Select(g => new ReaderSummary(g.Key, g.Count()))
            .OrderByDescending(r => r.LoanCount)
            .ThenBy(r => r.ReaderId, StringComparer.Ordinal)
            .Take(n)
            .ToList();

    // 3. Групування видань за роком
    public static IReadOnlyList<GroupSummary> ByYear(
        IEnumerable<BookCopy> source) =>
        source
            .GroupBy(b => b.Year)
            .Select(g => new GroupSummary(
                g.Key,
                g.Select(b => b.Isbn).Distinct().Count(),
                g.Count()))
            .OrderByDescending(g => g.TotalCopies)
            .ThenBy(g => g.Year)
            .ToList();

    // 4. Агрегатні показники бібліотеки
    public static (int Items, int Total, double Average, int Max)
        Totals(IEnumerable<BookCopy> source)
    {
        var list = source
            .GroupBy(b => b.Isbn)
            .Select(g => g.Count())
            .ToList();

        return list.Count == 0
            ? (0, 0, 0d, 0)
            : (list.Count,
               list.Sum(),
               list.Average(),
               list.Max());
    }

    // 5. Запит із відкладеним виконанням
    public static IEnumerable<BookCopy> AvailableBooks(
        IEnumerable<BookCopy> source) =>
        source.Where(b => !b.IsIssued);
}