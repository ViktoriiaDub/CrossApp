namespace Core.Reports;

public sealed record OverdueLoanLine(
    string LoanId,
    string CopyId,
    string ReaderId,
    DateTime IssuedOn,
    DateTime DueDate,
    int DaysOverdue
);