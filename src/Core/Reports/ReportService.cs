using System;
using System.Collections.Generic;
using System.Linq; //dod7
using Core.Domain;
using Core.Services;

namespace Core.Reports;
//dod7 LINQ to Objects, робота з колекціями в пам'яті

public static class ReportService
{
    // Прострочені видачі:
    // фільтрація, сортування, проєкція
    public static IReadOnlyList<OverdueLoanLine> OverdueLoans( //dod2, приймання IEnumerable та повернення IReadOnlyList<DTO>
        IEnumerable<Loan> source, DateTime today) =>
        source
            .Where(l => l.Status == LoanStatus.Open && //dod1, фільтрація
                l.IssuedOn.Date.AddDays(LoanService.DefaultLoanDays)
                < today.Date)
            .OrderBy(l => l.IssuedOn)
            .ThenBy(l => l.Id, StringComparer.Ordinal)
            .Select(l => new OverdueLoanLine( //dod1, проєкція 
                l.Id,
                l.CopyId,
                l.ReaderId,
                l.IssuedOn,
                l.IssuedOn.AddDays(LoanService.DefaultLoanDays),
                (today.Date - l.IssuedOn.Date
                    .AddDays(LoanService.DefaultLoanDays)).Days))
            .ToList(); //dod4, порожній список для порожнього джерела

    //Топ-N читачів за кількістю видач
    public static IReadOnlyList<ReaderSummary> TopReaders( //dod2
        IEnumerable<Loan> source, int n) =>
        source
            .Where(l => l.Status != LoanStatus.Cancelled)
            .GroupBy(l => l.ReaderId, StringComparer.Ordinal)
            .Select(g => new ReaderSummary(g.Key, g.Count()))
            .OrderByDescending(r => r.LoanCount)
            .ThenBy(r => r.ReaderId, StringComparer.Ordinal) //dod3
            .Take(n) //dod1, top-n
            .ToList();

    //Групування видань за роком
    public static IReadOnlyList<GroupSummary> ByYear( //dod2
        IEnumerable<BookCopy> source) =>
        source
            .GroupBy(b => b.Year) //dod1, групування 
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

        return list.Count == 0 //dod4, перевірка порожньої колекції
            ? (0, 0, 0d, 0)
            : (list.Count,
               list.Sum(),
               list.Average(),
               list.Max()); //dod1, агрегати
    }

    //Запит із відкладеним виконанням
    public static IEnumerable<BookCopy> AvailableBooks(
        IEnumerable<BookCopy> source) =>
        source.Where(b => !b.IsIssued);
}