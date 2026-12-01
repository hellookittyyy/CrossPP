namespace Core;

/// <summary>
/// Порушення бізнес-правила бібліотеки: повторна видача вже виданого примірника,
/// повернення невиданого, неіснуючий примірник, некоректний запис у файлі каталогу.
/// Перевірки вхідних аргументів методів лишаються ArgumentException.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
    public DomainException(string message, Exception inner) : base(message, inner) { }
}
