using Core.Domain;

namespace Core.Tests;

/// <summary>
/// Маленький фіксований набір, оголошений у проєкті тестів (не SampleData і не data/):
///   ISBN-BIG — 3 примірники, доступно 3 (жанр «Роман»)
///   ISBN-MID — 2 примірники, доступно 1 (жанр «роман» — інший регістр, та сама група)
///   ISBN-S1  — 1 примірник,  доступно 0 (жанр «Поезія»)
///   ISBN-S2  — 1 примірник,  доступно 1 (без жанру)
/// Кожен виклик повертає нові об'єкти — тести не ділять стан між собою.
/// </summary>
internal static class TestData
{
    public static IReadOnlyList<BookCopy> Items() =>
    [
        BookCopy.Create("T-01", "ISBN-BIG", false, "Велике видання", genre: "Роман", year: 2001),
        BookCopy.Create("T-02", "ISBN-BIG", false, "Велике видання", genre: "Роман", year: 2001),
        BookCopy.Create("T-03", "ISBN-BIG", false, "Велике видання", genre: "Роман", year: 2001),
        BookCopy.Create("T-04", "ISBN-MID", false, "Середнє видання", genre: "роман", year: 1950),
        BookCopy.Create("T-05", "ISBN-MID", true,  "Середнє видання", genre: "роман", year: 1950),
        BookCopy.Create("T-06", "ISBN-S1",  true,  "Мале видання 1",  genre: "Поезія", year: 1840),
        BookCopy.Create("T-07", "ISBN-S2",  false, "Мале видання 2"),
    ];
}
