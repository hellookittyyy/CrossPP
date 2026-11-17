namespace Core.Dto;

public record BookCopyDto(
    string Id,
    string Isbn,
    bool IsIssued,
    string? Title = null,
    string? Author = null,
    string? Genre = null,
    int? Year = null);
