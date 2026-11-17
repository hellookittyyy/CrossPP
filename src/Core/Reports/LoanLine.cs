namespace Core.Reports;

public sealed record LoanLine(string LoanId, string ReaderId, string CopyId, string Title,
                              DateOnly IssuedOn, DateOnly DueDate);
