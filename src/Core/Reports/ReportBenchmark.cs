using System.Diagnostics;
using Core.Domain;

namespace Core.Reports;

public static class ReportBenchmark
{
    public static IReadOnlyList<BenchmarkResult> Run(IReadOnlyList<BookCopy> source, int iterations = 5)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);

        return
        [
            Measure("ByGenre: ланцюжок без ToList", iterations,
                () => ReportService.ByGenre(source).Count),

            Measure("ByGenre: ToList після кожного кроку", iterations,
                () => source.ToList()
                            .GroupBy(c => c.Genre ?? ReportService.NoGenre, StringComparer.OrdinalIgnoreCase).ToList()
                            .Select(g => new GroupSummary(g.Key, g.Select(c => c.Isbn).Distinct().Count(),
                                                          g.Count(), g.Count(c => !c.IsIssued))).ToList()
                            .OrderByDescending(s => s.Copies).ThenBy(s => s.Key, StringComparer.Ordinal)
                            .ToList()
                            .Count),

            Measure("Where→Select→Count без ToList", iterations,
                () => source.Where(c => c.IsIssued).Select(c => c.Year ?? 0).Count(y => y >= 1900)),

            Measure("Where→ToList→Select→ToList→Count", iterations,
                () => source.Where(c => c.IsIssued).ToList().Select(c => c.Year ?? 0).ToList().Count(y => y >= 1900)),

            Measure("3 агрегати по невиконаному запиту", iterations, () =>
            {
                var query = source.Where(c => !c.IsIssued).Select(c => c.Year ?? 0);
                int count = query.Count();
                int max = query.Max();
                double avg = query.Average();
                return count + max + (int)avg;
            }),

            Measure("ToList один раз + 3 агрегати", iterations, () =>
            {
                var years = source.Where(c => !c.IsIssued).Select(c => c.Year ?? 0).ToList();
                return years.Count + years.Max() + (int)years.Average();
            }),
        ];
    }

    private static BenchmarkResult Measure(string variant, int iterations, Func<int> run)
    {
        int rows = run();
        double bestMs = double.MaxValue;
        long bestBytes = long.MaxValue;

        for (int i = 0; i < iterations; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            var sw = Stopwatch.StartNew();
            rows = run();
            sw.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            bestMs = Math.Min(bestMs, sw.Elapsed.TotalMilliseconds);
            bestBytes = Math.Min(bestBytes, allocated);
        }

        return new BenchmarkResult(variant, bestMs, bestBytes / 1024, rows);
    }
}
