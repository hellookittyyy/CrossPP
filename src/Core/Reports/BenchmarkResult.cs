namespace Core.Reports;

public sealed record BenchmarkResult(string Variant, double Milliseconds, long AllocatedKb, int Rows);
