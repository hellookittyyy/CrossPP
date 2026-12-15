using Api.Contracts;
using Core.Domain;
using FluentValidation;

namespace Api.Validation;

/// <summary>
/// Правила вхідного DTO (додаткове завдання 2: FluentValidation замість ручного TryValidate).
/// Межі беруться з констант доменної сутності, тож Api і Core не розходяться.
/// Ключі словника помилок — імена властивостей DTO (Isbn, Title, ...), як у прикладі методички;
/// Blazor-форма покаже їх біля відповідних полів.
/// </summary>
public sealed class SaveBookRequestValidator : AbstractValidator<SaveBookRequest>
{
    public SaveBookRequestValidator()
    {
        // одна помилка на поле — далі по ланцюжку не йдемо
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.Isbn)
            .NotEmpty().WithMessage("ISBN обов'язковий.")
            .MaximumLength(Book.IsbnMaxLength).WithMessage($"ISBN — до {Book.IsbnMaxLength} символів.")
            .Must(BeIsbnLike).WithMessage("ISBN має містити 10 або 13 цифр (дозволені дефіси і X у кінці).");

        RuleFor(r => r.Title)
            .Must(NotBlank).WithMessage($"Назва обов'язкова, до {Book.TitleMaxLength} символів.")
            .MaximumLength(Book.TitleMaxLength).WithMessage($"Назва обов'язкова, до {Book.TitleMaxLength} символів.");

        RuleFor(r => r.Author)
            .Must(NotBlank).WithMessage($"Автор обов'язковий, до {Book.AuthorMaxLength} символів.")
            .MaximumLength(Book.AuthorMaxLength).WithMessage($"Автор обов'язковий, до {Book.AuthorMaxLength} символів.");

        RuleFor(r => r.Year)
            .NotNull().WithMessage("Рік видання обов'язковий.")
            .Must(y => y >= Book.MinYear && y <= DateTime.Today.Year)
            .WithMessage(_ => $"Рік видання має бути в межах {Book.MinYear}–{DateTime.Today.Year}.");

        RuleFor(r => r.Copies)
            .NotNull().WithMessage("Кількість примірників обов'язкова.")
            .GreaterThanOrEqualTo(0).WithMessage("Кількість примірників не може бути від'ємною.")
            .LessThanOrEqualTo(Book.MaxCopies).WithMessage($"Кількість примірників — не більше {Book.MaxCopies}.");
    }

    private static bool NotBlank(string? value) => !string.IsNullOrWhiteSpace(value);

    private static bool BeIsbnLike(string? isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn)) return false;
        var compact = isbn.Trim().Replace("-", "");
        if (compact.Length is not (10 or 13)) return false;
        // X (контрольна цифра 10) дозволена лише останнім символом ISBN-10
        for (var i = 0; i < compact.Length; i++)
        {
            var c = compact[i];
            if (char.IsAsciiDigit(c)) continue;
            if ((c is 'X' or 'x') && i == compact.Length - 1 && compact.Length == 10) continue;
            return false;
        }
        return true;
    }
}
