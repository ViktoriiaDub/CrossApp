namespace Core.Reports;

public sealed record ReaderSummary(
    string ReaderId,
    int LoanCount
);