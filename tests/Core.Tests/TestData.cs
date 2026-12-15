using Core.Domain;

namespace Core.Tests;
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
