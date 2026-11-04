using Library.Models;
using Library.Storage;

namespace Library.Services;

// Основний сервіс бібліотеки, який реалізує всі операції та бізнес-правила
public class LibraryService : ILibraryService, IBookCatalog, IReaderRegistry, ILoanDesk, IStatisticsService
{
    public const int MaxLoansPerReader = 3;
    public const int LoanDurationDays = 14;
    public const decimal DailyFineAmount = 5m;

    private readonly IRepository _repository;
    private readonly IClock _clock;
    private readonly LibraryData _data;
    private int _nextLoanId;

    public LibraryService(IRepository repository, IClock clock)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _data = _repository.Load();
        _nextLoanId = _data.Loans.Count > 0 ? _data.Loans.Max(l => l.Id) + 1 : 1;
    }

    public void AddBook(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);
        ValidateBook(book);

        if (FindBook(book.Isbn) is not null)
        {
            throw new InvalidOperationException($"Книга з ISBN '{book.Isbn}' вже існує.");
        }

        _data.Books.Add(new Book
        {
            Isbn = book.Isbn.Trim(),
            Title = book.Title.Trim(),
            Author = book.Author.Trim(),
            Year = book.Year,
            Genre = book.Genre.Trim(),
            Copies = book.Copies
        });

        _repository.Save(_data);
    }

    public void UpdateBook(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);
        ValidateBook(book);

        Book existing = FindBook(book.Isbn)
            ?? throw new InvalidOperationException($"Книгу з ISBN '{book.Isbn}' не знайдено.");

        int activeCount = CountActiveLoansForBook(existing.Isbn);
        if (book.Copies < activeCount)
        {
            throw new InvalidOperationException(
                $"Не можна зменшити кількість примірників до {book.Copies}, бо зараз видано {activeCount} шт.");
        }

        existing.Title = book.Title.Trim();
        existing.Author = book.Author.Trim();
        existing.Year = book.Year;
        existing.Genre = book.Genre.Trim();
        existing.Copies = book.Copies;

        _repository.Save(_data);
    }

    public void RemoveBook(string isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn))
        {
            throw new ArgumentException("ISBN не може бути порожнім.", nameof(isbn));
        }

        Book existing = FindBook(isbn)
            ?? throw new InvalidOperationException($"Книгу з ISBN '{isbn}' не знайдено.");

        if (CountActiveLoansForBook(existing.Isbn) > 0)
        {
            throw new InvalidOperationException("Не можна видалити книгу, яка зараз видана читачу.");
        }

        _data.Books.Remove(existing);
        _repository.Save(_data);
    }

    public IReadOnlyList<Book> GetAllBooks() => _data.Books.ToList();

    public Book? GetBookByIsbn(string isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn))
        {
            return null;
        }

        return FindBook(isbn);
    }

    public int GetAvailableCopies(string isbn)
    {
        Book? book = GetBookByIsbn(isbn);
        if (book is null)
        {
            return 0;
        }

        int issued = CountActiveLoansForBook(book.Isbn);
        return Math.Max(0, book.Copies - issued);
    }

    public void AddReader(Reader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ValidateReader(reader);

        if (FindReader(reader.CardNumber) is not null)
        {
            throw new InvalidOperationException($"Читач з квитком №{reader.CardNumber} вже зареєстрований.");
        }

        _data.Readers.Add(new Reader
        {
            CardNumber = reader.CardNumber,
            FullName = reader.FullName.Trim(),
            Phone = reader.Phone.Trim(),
            RegisteredAt = reader.RegisteredAt == default ? _clock.Now : reader.RegisteredAt
        });

        _repository.Save(_data);
    }

    public void UpdateReader(Reader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ValidateReader(reader);

        Reader existing = FindReader(reader.CardNumber)
            ?? throw new InvalidOperationException($"Читача з квитком №{reader.CardNumber} не знайдено.");

        existing.FullName = reader.FullName.Trim();
        existing.Phone = reader.Phone.Trim();
        if (reader.RegisteredAt != default)
        {
            existing.RegisteredAt = reader.RegisteredAt;
        }

        _repository.Save(_data);
    }

    public void RemoveReader(int cardNumber)
    {
        Reader existing = FindReader(cardNumber)
            ?? throw new InvalidOperationException($"Читача з квитком №{cardNumber} не знайдено.");

        if (CountActiveLoansForReader(cardNumber) > 0)
        {
            throw new InvalidOperationException("Не можна видалити читача, у якого є невернуті книги.");
        }

        _data.Readers.Remove(existing);
        _repository.Save(_data);
    }

    public IReadOnlyList<Reader> GetAllReaders() => _data.Readers.ToList();

    public Reader? GetReaderByCard(int cardNumber) => FindReader(cardNumber);

    public Loan IssueBook(string isbn, int cardNumber, DateTime now)
    {
        Book book = FindBook(isbn)
            ?? throw new InvalidOperationException($"Книгу з ISBN '{isbn}' не знайдено.");
        Reader reader = FindReader(cardNumber)
            ?? throw new InvalidOperationException($"Читача з квитком №{cardNumber} не знайдено.");

        if (CountActiveLoansForReader(reader.CardNumber) >= MaxLoansPerReader)
        {
            throw new InvalidOperationException(
                $"Читач не може мати більше {MaxLoansPerReader} книг одночасно.");
        }

        if (book.Copies - CountActiveLoansForBook(book.Isbn) <= 0)
        {
            throw new InvalidOperationException($"Вільних примірників книги '{book.Title}' немає.");
        }

        var loan = new Loan
        {
            Id = _nextLoanId++,
            Isbn = book.Isbn,
            CardNumber = reader.CardNumber,
            IssuedAt = now,
            DueAt = now.AddDays(LoanDurationDays),
            ReturnedAt = null
        };

        _data.Loans.Add(loan);
        _repository.Save(_data);
        return loan;
    }

    public decimal ReturnBook(int loanId, DateTime now)
    {
        Loan loan = _data.Loans.FirstOrDefault(l => l.Id == loanId)
            ?? throw new InvalidOperationException($"Видачу №{loanId} не знайдено.");

        if (loan.ReturnedAt.HasValue)
        {
            throw new InvalidOperationException($"Книга за видачею №{loanId} вже була повернута.");
        }

        loan.ReturnedAt = now;
        decimal fine = CalculateFine(loan.DueAt, now);

        _repository.Save(_data);
        return fine;
    }

    public IReadOnlyList<Loan> GetActiveLoans() =>
        _data.Loans.Where(l => !l.ReturnedAt.HasValue).ToList();

    public IReadOnlyList<Loan> GetAllLoans() => _data.Loans.ToList();

    public IReadOnlyList<Book> SearchBooks(string? text, int? year, string? genre, string sortBy)
    {
        IEnumerable<Book> query = _data.Books;

        if (!string.IsNullOrWhiteSpace(text))
        {
            string trimmed = text.Trim();
            query = query.Where(b =>
                b.Title.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                b.Author.Contains(trimmed, StringComparison.OrdinalIgnoreCase));
        }

        if (year.HasValue)
        {
            query = query.Where(b => b.Year == year.Value);
        }

        if (!string.IsNullOrWhiteSpace(genre))
        {
            string trimmedGenre = genre.Trim();
            query = query.Where(b => b.Genre.Equals(trimmedGenre, StringComparison.OrdinalIgnoreCase));
        }

        query = (sortBy ?? "").Trim().ToLowerInvariant() switch
        {
            "author" or "автор" => query.OrderBy(b => b.Author, StringComparer.OrdinalIgnoreCase)
                                        .ThenBy(b => b.Title, StringComparer.OrdinalIgnoreCase),
            "year" or "рік" => query.OrderBy(b => b.Year)
                                     .ThenBy(b => b.Title, StringComparer.OrdinalIgnoreCase),
            _ => query.OrderBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
        };

        return query.ToList();
    }

    public IReadOnlyList<BookPopularity> GetTopPopularBooks(int count = 5)
    {
        if (count <= 0)
        {
            return Array.Empty<BookPopularity>();
        }

        var bookLookup = _data.Books.ToDictionary(b => b.Isbn, StringComparer.OrdinalIgnoreCase);

        return _data.Loans
            .GroupBy(l => l.Isbn, StringComparer.OrdinalIgnoreCase)
            .Where(g => bookLookup.ContainsKey(g.Key))
            .Select(g => new BookPopularity
            {
                Book = bookLookup[g.Key],
                LoanCount = g.Count()
            })
            .OrderByDescending(x => x.LoanCount)
            .ThenBy(x => x.Book.Title, StringComparer.OrdinalIgnoreCase)
            .Take(count)
            .ToList();
    }

    public IReadOnlyList<OverdueReaderInfo> GetOverdueReaders(DateTime now)
    {
        var readerLookup = _data.Readers.ToDictionary(r => r.CardNumber);

        return _data.Loans
            .Where(l => !l.ReturnedAt.HasValue && now.Date > l.DueAt.Date)
            .GroupBy(l => l.CardNumber)
            .Where(g => readerLookup.ContainsKey(g.Key))
            .Select(g => new OverdueReaderInfo
            {
                Reader = readerLookup[g.Key],
                OverdueBooksCount = g.Count(),
                TotalFine = g.Sum(l => CalculateFine(l.DueAt, now))
            })
            .OrderByDescending(x => x.TotalFine)
            .ThenBy(x => x.Reader.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public double GetAverageLoanDurationDays()
    {
        var returned = _data.Loans.Where(l => l.ReturnedAt.HasValue).ToList();
        if (returned.Count == 0)
        {
            return 0.0;
        }

        return returned.Average(l => Math.Max(0.0, (l.ReturnedAt!.Value - l.IssuedAt).TotalDays));
    }

    public IReadOnlyList<MonthlyLoanCount> GetMonthlyLoans(int year)
    {
        var countsByMonth = _data.Loans
            .Where(l => l.IssuedAt.Year == year)
            .GroupBy(l => l.IssuedAt.Month)
            .ToDictionary(g => g.Key, g => g.Count());

        var result = new List<MonthlyLoanCount>(12);
        for (int month = 1; month <= 12; month++)
        {
            result.Add(new MonthlyLoanCount
            {
                Month = month,
                Count = countsByMonth.GetValueOrDefault(month, 0)
            });
        }

        return result;
    }

    private Book? FindBook(string isbn) =>
        _data.Books.FirstOrDefault(b => b.Isbn.Equals(isbn.Trim(), StringComparison.OrdinalIgnoreCase));

    private Reader? FindReader(int cardNumber) =>
        _data.Readers.FirstOrDefault(r => r.CardNumber == cardNumber);

    private int CountActiveLoansForBook(string isbn) =>
        _data.Loans.Count(l => !l.ReturnedAt.HasValue && l.Isbn.Equals(isbn, StringComparison.OrdinalIgnoreCase));

    private int CountActiveLoansForReader(int cardNumber) =>
        _data.Loans.Count(l => !l.ReturnedAt.HasValue && l.CardNumber == cardNumber);

    private static decimal CalculateFine(DateTime dueAt, DateTime returnedAt)
    {
        int overdueDays = (returnedAt.Date - dueAt.Date).Days;
        return overdueDays > 0 ? overdueDays * DailyFineAmount : 0m;
    }

    private void ValidateBook(Book book)
    {
        if (string.IsNullOrWhiteSpace(book.Isbn)) throw new ArgumentException("ISBN книги не може бути порожнім.");
        if (string.IsNullOrWhiteSpace(book.Title)) throw new ArgumentException("Назва книги не може бути порожньою.");
        if (string.IsNullOrWhiteSpace(book.Author)) throw new ArgumentException("Автор книги не може бути порожнім.");
        if (string.IsNullOrWhiteSpace(book.Genre)) throw new ArgumentException("Жанр книги не може бути порожнім.");
        if (book.Year < 1450 || book.Year > _clock.Now.Year + 1)
            throw new ArgumentException($"Некоректний рік видання: {book.Year}.");
        if (book.Copies < 0) throw new ArgumentException("Кількість примірників не може бути від'ємною.");
    }

    private static void ValidateReader(Reader reader)
    {
        if (reader.CardNumber <= 0) throw new ArgumentException("Номер читацького квитка має бути додатним числом.");
        if (string.IsNullOrWhiteSpace(reader.FullName)) throw new ArgumentException("ПІБ читача не може бути порожнім.");
        if (string.IsNullOrWhiteSpace(reader.Phone)) throw new ArgumentException("Телефон читача не може бути порожнім.");
    }
}
