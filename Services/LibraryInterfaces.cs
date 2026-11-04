using Library.Models;

namespace Library.Services;

// Абстракція часу, щоб можна було тестувати прострочення без очікування реальних днів
public interface IClock
{
    DateTime Now { get; }
}

public class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
}

// Інтерфейс для роботи з каталогом книг
public interface IBookCatalog
{
    void AddBook(Book book);
    void UpdateBook(Book book);
    void RemoveBook(string isbn);
    IReadOnlyList<Book> SearchBooks(string? text, int? year, string? genre, string sortBy);
    IReadOnlyList<Book> GetAllBooks();
    Book? GetBookByIsbn(string isbn);
    int GetAvailableCopies(string isbn);
}

// Інтерфейс для обліку читачів
public interface IReaderRegistry
{
    void AddReader(Reader reader);
    void UpdateReader(Reader reader);
    void RemoveReader(int cardNumber);
    IReadOnlyList<Reader> GetAllReaders();
    Reader? GetReaderByCard(int cardNumber);
}

// Інтерфейс для видачі та повернення книг
public interface ILoanDesk
{
    Loan IssueBook(string isbn, int cardNumber, DateTime now);
    decimal ReturnBook(int loanId, DateTime now);
    IReadOnlyList<Loan> GetActiveLoans();
    IReadOnlyList<Loan> GetAllLoans();
}

// Інтерфейс для статистики бібліотеки
public interface IStatisticsService
{
    IReadOnlyList<BookPopularity> GetTopPopularBooks(int count = 5);
    IReadOnlyList<OverdueReaderInfo> GetOverdueReaders(DateTime now);
    double GetAverageLoanDurationDays();
    IReadOnlyList<MonthlyLoanCount> GetMonthlyLoans(int year);
}
