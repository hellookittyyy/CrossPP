using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

/// <summary>Інваріанти сервісу і подія Changed (тижні 5–6). Сховище — InMemoryBookStore, без диска і консолі.</summary>
public class LendingServiceTests
{
    private static readonly DateOnly DueDate = DateOnly.FromDateTime(DateTime.Today).AddDays(14);

    [Fact]   // 1) інваріант аргументу: відмова і незмінний стан
    public void IssueCopy_WithEmptyReader_ThrowsArgumentException_AndKeepsState()
    {
        var store = new InMemoryBookStore();
        var service = new LendingService(store);
        var copy = service.AddBook("978-966-97166-0-2", "Кобзар", id: "K-1");

        Assert.Throws<ArgumentException>(() => service.IssueCopy(copy.Id, "  ", DueDate));

        Assert.False(store.GetById("K-1")!.IsIssued);
    }

    [Fact]   // 2) варіант «Бібліотека»: DomainException «примірник уже видано»
    public void IssueCopy_WhenAlreadyIssued_ThrowsDomainException_AndKeepsFirstIssue()
    {
        var store = new InMemoryBookStore();
        var service = new LendingService(store);
        var copy = service.AddBook("978-966-97166-0-2", "Кобзар", id: "K-1");
        service.IssueCopy(copy.Id, "R-001", DueDate);

        var ex = Assert.Throws<DomainException>(() => service.IssueCopy(copy.Id, "R-002", DueDate));

        Assert.Contains("вже виданий", ex.Message);
        Assert.True(store.GetById("K-1")!.IsIssued);
    }

    [Fact]   // 3) варіант «Бібліотека»: повернення невиданого примірника
    public void ReturnCopy_WhenNotIssued_ThrowsDomainException_AndRaisesNoEvent()
    {
        var store = new InMemoryBookStore();
        var service = new LendingService(store);
        var copy = service.AddBook("978-966-97166-0-2", "Кобзар", id: "K-1");
        var events = new List<LibraryChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        Assert.Throws<DomainException>(() => service.ReturnCopy(copy.Id));

        Assert.Empty(events);
        Assert.False(store.GetById("K-1")!.IsIssued);
    }

    [Fact]
    public void IssueCopy_UnknownId_ThrowsDomainException()
    {
        var service = new LendingService(new InMemoryBookStore());

        var ex = Assert.Throws<DomainException>(() => service.IssueCopy("NOPE", "R-001", DueDate));

        Assert.Contains("NOPE", ex.Message);
    }

    [Fact]   // 4) подія з тижня 6 як спосіб перевірки
    public void AddBook_RaisesChangedExactlyOnce()
    {
        var service = new LendingService(new InMemoryBookStore());
        var events = new List<LibraryChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        service.AddBook("978-966-97166-0-2", "Кобзар", id: "K-1");

        var e = Assert.Single(events);
        Assert.Equal(LibraryChangeKind.BookAdded, e.Kind);
        Assert.Equal("K-1", e.CopyId);
        Assert.Equal(+1, e.Delta);
    }

    [Fact]
    public void IssueCopy_RaisesCopyIssued_WithReaderAndDueDate()
    {
        var service = new LendingService(new InMemoryBookStore());
        var copy = service.AddBook("978-966-97166-0-2", "Кобзар", id: "K-1");
        var events = new List<LibraryChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        service.IssueCopy(copy.Id, "R-007", DueDate);

        var e = Assert.Single(events);
        Assert.Equal((LibraryChangeKind.CopyIssued, -1, "R-007", DueDate, 0),
                     (e.Kind, e.Delta, e.ReaderId, e.DueDate!.Value, e.AvailableAfter));
    }

    [Fact]
    public void AddBook_DuplicateId_ThrowsDomainException_AndKeepsSingleRecord()
    {
        var store = new InMemoryBookStore();
        var service = new LendingService(store);
        service.AddBook("978-966-97166-0-2", "Кобзар", id: "K-1");

        Assert.Throws<DomainException>(() => service.AddBook("978-617-585-113-6", "Тигролови", id: "K-1"));

        Assert.Equal("Кобзар", Assert.Single(store.List()).Title);
    }
}
