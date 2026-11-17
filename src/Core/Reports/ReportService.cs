using Core.Domain;

namespace Core.Reports;

public static class ReportService
{
    public const string NoGenre = "без жанру";

    public static IReadOnlyList<ReaderActivity> TopReaders(IEnumerable<Loan> source, int n) =>
        source.GroupBy(l => l.ReaderId, StringComparer.OrdinalIgnoreCase)
              .Select(g => new ReaderActivity(g.Key, g.Count(), g.Count(l => l.Status == LoanStatus.Open)))
              .TopBy(r => r.Loans, n, r => r.ReaderId)
              .ToList();

    public static IReadOnlyList<OverdueLine> Overdue(IEnumerable<Loan> source, DateTime today) =>
        source.Where(l => l.Status == LoanStatus.Open && l.DueDate.Date < today.Date)
              .OrderBy(l => l.DueDate).ThenBy(l => l.Id, StringComparer.Ordinal)
              .Select(l => new OverdueLine(l.Id, l.CopyId, l.ReaderId,
                                           DateOnly.FromDateTime(l.DueDate),
                                           (today.Date - l.DueDate.Date).Days))
              .ToList();

    public static IReadOnlyList<StockLine> LowStock(IEnumerable<BookCopy> source, int threshold) =>
        Editions(source)
            .Where(e => e.Available < threshold)
            .OrderBy(e => e.Available).ThenBy(e => e.Isbn, StringComparer.Ordinal)
            .ToList();

    public static IReadOnlyList<StockLine> TopEditions(IEnumerable<BookCopy> source, int n) =>
        Editions(source)
            .TopBy(e => e.Copies, n, e => e.Isbn)
            .ToList();

    public static IReadOnlyList<GroupSummary> ByGenre(IEnumerable<BookCopy> source) =>
        source.GroupBy(c => c.Genre ?? NoGenre, StringComparer.OrdinalIgnoreCase)
              .Select(g => new GroupSummary(
                  g.Key,
                  g.Select(c => c.Isbn).Distinct().Count(),
                  g.Count(),
                  g.Count(c => !c.IsIssued)))
              .OrderByDescending(s => s.Copies).ThenBy(s => s.Key, StringComparer.Ordinal)
              .ToList();

    public static IReadOnlyList<GroupSummary> ByGenreQuery(IEnumerable<BookCopy> source) =>
        (from copy in source
         group copy by copy.Genre ?? NoGenre into g
         let summary = new GroupSummary(
             g.Key,
             g.Select(c => c.Isbn).Distinct().Count(),
             g.Count(),
             g.Count(c => !c.IsIssued))
         orderby summary.Copies descending, summary.Key
         select summary).ToList();

    public static IReadOnlyList<GroupSummary> ByCentury(IEnumerable<BookCopy> source) =>
        source.Where(c => c.Year is not null)
              .GroupBy(c => (c.Year!.Value - 1) / 100 + 1)
              .OrderBy(g => g.Key)
              .Select(g => new GroupSummary(
                  $"{g.Key} ст.",
                  g.Select(c => c.Isbn).Distinct().Count(),
                  g.Count(),
                  g.Count(c => !c.IsIssued)))
              .ToList();

    public static (int Editions, int Copies, double AverageCopies, int MaxCopies) Totals(IEnumerable<BookCopy> source)
    {
        var perEdition = source.GroupBy(c => c.Isbn, StringComparer.Ordinal)
                               .Select(g => g.Count())
                               .ToList();
        return perEdition.Count == 0
            ? (0, 0, 0d, 0)
            : (perEdition.Count, perEdition.Sum(), perEdition.Average(), perEdition.Max());
    }

    public static IReadOnlyList<LoanLine> OpenLoanDetails(IEnumerable<BookCopy> copies, IEnumerable<Loan> loans) =>
        loans.Where(l => l.Status == LoanStatus.Open)
             .Join(copies,
                   loan => loan.CopyId,
                   copy => copy.Id,
                   (loan, copy) => new LoanLine(loan.Id, loan.ReaderId, copy.Id, copy.Title ?? copy.Isbn,
                                                DateOnly.FromDateTime(loan.IssuedOn),
                                                DateOnly.FromDateTime(loan.DueDate)),
                   StringComparer.OrdinalIgnoreCase)
             .OrderBy(x => x.DueDate).ThenBy(x => x.LoanId, StringComparer.Ordinal)
             .ToList();

    public static IReadOnlyList<CopyCirculation> Circulation(IEnumerable<BookCopy> copies, IEnumerable<Loan> loans) =>
        copies.GroupJoin(loans,
                         copy => copy.Id,
                         loan => loan.CopyId,
                         (copy, copyLoans) => new CopyCirculation(
                             copy.Id,
                             copy.Title ?? copy.Isbn,
                             copyLoans.Count(),
                             copyLoans.OrderByDescending(l => l.IssuedOn)
                                      .Select(l => l.ReaderId)
                                      .FirstOrDefault()),
                         StringComparer.OrdinalIgnoreCase)
              .OrderByDescending(c => c.Loans).ThenBy(c => c.CopyId, StringComparer.Ordinal)
              .ToList();

    public static IEnumerable<string> IssuedIdsQuery(IEnumerable<BookCopy> source) =>
        source.Where(c => c.IsIssued).Select(c => c.Id);

    private static IEnumerable<StockLine> Editions(IEnumerable<BookCopy> source) =>
        source.GroupBy(c => c.Isbn, StringComparer.Ordinal)
              .Select(g => new StockLine(g.Key, g.First().Title ?? "—", g.Count(), g.Count(c => !c.IsIssued)));
}
