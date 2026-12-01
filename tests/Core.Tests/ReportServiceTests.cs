using Core.Domain;
using Core.Reports;

namespace Core.Tests;

/// <summary>Звіти тижня 7 — чисті функції: вхід IEnumerable, вихід DTO, без сховища.</summary>
public class ReportServiceTests
{
    [Theory]   // 5) один звіт на кількох наборах вхідних даних
    [InlineData(0, 0)]
    [InlineData(1, 1)]   // ISBN-S1 (доступно 0)
    [InlineData(2, 3)]   // + ISBN-MID (1), ISBN-S2 (1)
    [InlineData(4, 4)]   // усі видання
    public void LowStock_CountsOnlyBelowThreshold(int threshold, int expected) =>
        Assert.Equal(expected, ReportService.LowStock(TestData.Items(), threshold).Count);

    [Fact]   // 6) детермінований топ-N: рівні за кількістю ISBN-S1/ISBN-S2 впорядковані за ISBN
    public void TopEditions_IsDeterministic_RegardlessOfSourceOrder()
    {
        string[] expected = ["ISBN-BIG", "ISBN-MID", "ISBN-S1"];

        var direct = ReportService.TopEditions(TestData.Items(), 3).Select(l => l.Isbn);
        var reversed = ReportService.TopEditions(TestData.Items().Reverse(), 3).Select(l => l.Isbn);

        Assert.Equal(expected, direct);
        Assert.Equal(expected, reversed);
    }

    [Fact]
    public void ByGenre_MergesCaseInsensitively_AndOrdersByCopies()
    {
        var groups = ReportService.ByGenre(TestData.Items());

        // рівні за Copies групи — за Ordinal: «П» (U+041F) раніше за «б» (U+0431)
        Assert.Equal(
            [new GroupSummary("Роман", 2, 5, 4),
             new GroupSummary("Поезія", 1, 1, 0),
             new GroupSummary(ReportService.NoGenre, 1, 1, 1)],
            groups);
    }

    [Fact]
    public void Totals_ComputesAggregates()
    {
        var t = ReportService.Totals(TestData.Items());

        Assert.Equal((4, 7, 1.75, 3), t);
    }

    [Fact]
    public void Totals_OnEmptySource_ReturnsZeros_WithoutException()
    {
        var t = ReportService.Totals([]);

        Assert.Equal((0, 0, 0d, 0), t);
    }

    [Fact]
    public void Overdue_ReturnsOnlyOpenLoansPastDueDate_OldestFirst()
    {
        var today = new DateTime(2026, 11, 30);
        var closedLate = Loan.Open("L-3", "C-3", "R-3", today.AddDays(-40), today.AddDays(-30));
        closedLate.Close(today.AddDays(-1));
        Loan[] loans =
        [
            Loan.Open("L-1", "C-1", "R-1", today.AddDays(-20), today.AddDays(-2)),
            Loan.Open("L-2", "C-2", "R-2", today.AddDays(-30), today.AddDays(-10)),
            closedLate,
            Loan.Open("L-4", "C-4", "R-4", today.AddDays(-1), today.AddDays(13)),
        ];

        var overdue = ReportService.Overdue(loans, today);

        Assert.Equal(["L-2", "L-1"], overdue.Select(o => o.LoanId));
        Assert.Equal([10, 2], overdue.Select(o => o.DaysOverdue));
    }

    // ---- додаткові завдання тижня 7 під тестами ----

    // Синтаксис запитів дає той самий результат, що й ланцюжок методів, ЯКЩО немає:
    //  - жанрів, що відрізняються регістром (group by без StringComparer.OrdinalIgnoreCase);
    //  - груп з однаковою кількістю примірників (orderby summary.Key порівнює за культурою, а не Ordinal).
    [Fact]
    public void ByGenreQuery_MatchesMethodSyntax_WithoutCaseVariantsAndTies()
    {
        var items = TestData.Items().Where(c => c.Genre is "Роман" or "Поезія").ToList();   // 3 і 1 примірник

        Assert.Equal(ReportService.ByGenre(items), ReportService.ByGenreQuery(items));
    }

    [Fact]   // TopBy<T> (метод-розширення) у TopReaders: рівні за кількістю — за ReaderId
    public void TopReaders_UsesTieBreaker_AndCountsOpenLoans()
    {
        var day = new DateTime(2026, 10, 1);
        var closed = Loan.Open("L-1", "C-1", "R-B", day);
        closed.Close(day.AddDays(3));
        Loan[] loans =
        [
            closed,
            Loan.Open("L-2", "C-2", "R-B", day),
            Loan.Open("L-3", "C-3", "R-A", day),
            Loan.Open("L-4", "C-4", "R-A", day),
            Loan.Open("L-5", "C-5", "R-C", day),
        ];

        var top = ReportService.TopReaders(loans, 2);

        Assert.Equal([new ReaderActivity("R-A", 2, 2), new ReaderActivity("R-B", 2, 1)], top);
    }

    [Fact]   // Join лишає тільки пари, GroupJoin — усі примірники, навіть без видач
    public void JoinAndGroupJoin_DifferOnCopiesWithoutLoans()
    {
        var day = new DateTime(2026, 11, 1);
        var copies = TestData.Items();
        Loan[] loans = [Loan.Open("L-1", "T-05", "R-1", day), Loan.Open("L-2", "T-06", "R-2", day.AddDays(1))];

        var joined = ReportService.OpenLoanDetails(copies, loans);
        var circulation = ReportService.Circulation(copies, loans);

        Assert.Equal(["L-1", "L-2"], joined.Select(j => j.LoanId));
        Assert.Equal(copies.Count, circulation.Count);
        Assert.Equal(0, circulation.Single(c => c.CopyId == "T-01").Loans);
        Assert.Null(circulation.Single(c => c.CopyId == "T-01").LastReader);
    }
}
