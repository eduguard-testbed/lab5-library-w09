using Library.Models;
using Library.Services;

namespace Library.UI;

// Консольне меню для взаємодії користувача з бібліотекою
public class ConsoleMenu
{
    private readonly IBookCatalog _books;
    private readonly IReaderRegistry _readers;
    private readonly ILoanDesk _loans;
    private readonly IStatisticsService _stats;
    private readonly IClock _clock;

    public ConsoleMenu(
        IBookCatalog books,
        IReaderRegistry readers,
        ILoanDesk loans,
        IStatisticsService stats,
        IClock clock)
    {
        _books = books;
        _readers = readers;
        _loans = loans;
        _stats = stats;
        _clock = clock;
    }

    public void Run()
    {
        while (true)
        {
            Console.WriteLine("\n=== Бібліотека ===");
            Console.WriteLine("1. Книги");
            Console.WriteLine("2. Читачі");
            Console.WriteLine("3. Видача й повернення");
            Console.WriteLine("4. Пошук");
            Console.WriteLine("5. Статистика");
            Console.WriteLine("0. Вихід");
            Console.Write("> ");

            string? choice = Console.ReadLine()?.Trim();
            if (choice == "0" || choice is null)
            {
                break;
            }

            try
            {
                switch (choice)
                {
                    case "1": ShowBooksMenu(); break;
                    case "2": ShowReadersMenu(); break;
                    case "3": ShowLoansMenu(); break;
                    case "4": ShowSearchMenu(); break;
                    case "5": ShowStatsMenu(); break;
                    default: Console.WriteLine("Невідомий пункт меню. Спробуйте ще раз."); break;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                Console.WriteLine($"Помилка: {ex.Message}");
            }
        }
    }

    private void ShowBooksMenu()
    {
        Console.WriteLine("\n--- Книги ---");
        Console.WriteLine("1. Список усіх книг");
        Console.WriteLine("2. Додати книгу");
        Console.WriteLine("3. Редагувати книгу");
        Console.WriteLine("4. Видалити книгу");
        Console.WriteLine("0. Назад");
        Console.Write("> ");

        switch (Console.ReadLine()?.Trim())
        {
            case "1": PrintBooks(_books.GetAllBooks()); break;
            case "2": AddBookFlow(); break;
            case "3": UpdateBookFlow(); break;
            case "4":
                _books.RemoveBook(ReadRequired("Введіть ISBN книги для видалення: "));
                Console.WriteLine("Книгу видалено.");
                break;
            case "0": break;
            default: Console.WriteLine("Невірний вибір."); break;
        }
    }

    private void AddBookFlow()
    {
        string isbn = ReadRequired("ISBN: ");
        string title = ReadRequired("Назва: ");
        string author = ReadRequired("Автор: ");
        int year = ReadInt("Рік видання: ");
        string genre = ReadRequired("Жанр: ");
        int copies = ReadInt("Кількість примірників: ");

        _books.AddBook(new Book
        {
            Isbn = isbn,
            Title = title,
            Author = author,
            Year = year,
            Genre = genre,
            Copies = copies
        });

        Console.WriteLine("Книгу успішно додано.");
    }

    private void UpdateBookFlow()
    {
        string isbn = ReadRequired("Введіть ISBN книги для редагування: ");
        Book? existing = _books.GetBookByIsbn(isbn);
        if (existing is null)
        {
            Console.WriteLine("Книгу не знайдено.");
            return;
        }

        Console.WriteLine("Залиште поле порожнім, щоб зберегти поточне значення.");
        string title = ReadOptional($"Назва ({existing.Title}): ") ?? existing.Title;
        string author = ReadOptional($"Автор ({existing.Author}): ") ?? existing.Author;
        int year = ReadOptionalInt($"Рік ({existing.Year}): ") ?? existing.Year;
        string genre = ReadOptional($"Жанр ({existing.Genre}): ") ?? existing.Genre;
        int copies = ReadOptionalInt($"Примірники ({existing.Copies}): ") ?? existing.Copies;

        _books.UpdateBook(new Book
        {
            Isbn = existing.Isbn,
            Title = title,
            Author = author,
            Year = year,
            Genre = genre,
            Copies = copies
        });

        Console.WriteLine("Дані книги оновлено.");
    }

    private void ShowReadersMenu()
    {
        Console.WriteLine("\n--- Читачі ---");
        Console.WriteLine("1. Список читачів");
        Console.WriteLine("2. Додати читача");
        Console.WriteLine("3. Редагувати читача");
        Console.WriteLine("4. Видалити читача");
        Console.WriteLine("0. Назад");
        Console.Write("> ");

        switch (Console.ReadLine()?.Trim())
        {
            case "1":
                var list = _readers.GetAllReaders();
                if (list.Count == 0) { Console.WriteLine("Читачів поки немає."); return; }
                foreach (Reader r in list)
                    Console.WriteLine($"Квиток №{r.CardNumber} | {r.FullName} | Тел: {r.Phone} | Зареєстр.: {r.RegisteredAt:yyyy-MM-dd}");
                break;
            case "2":
                _readers.AddReader(new Reader
                {
                    CardNumber = ReadInt("Номер читацького квитка: "),
                    FullName = ReadRequired("ПІБ: "),
                    Phone = ReadRequired("Телефон: "),
                    RegisteredAt = _clock.Now
                });
                Console.WriteLine("Читача додано.");
                break;
            case "3": UpdateReaderFlow(); break;
            case "4":
                _readers.RemoveReader(ReadInt("Номер квитка для видалення: "));
                Console.WriteLine("Читача видалено.");
                break;
            case "0": break;
            default: Console.WriteLine("Невірний вибір."); break;
        }
    }

    private void UpdateReaderFlow()
    {
        int card = ReadInt("Номер квитка для редагування: ");
        Reader? existing = _readers.GetReaderByCard(card);
        if (existing is null)
        {
            Console.WriteLine("Читача не знайдено.");
            return;
        }

        Console.WriteLine("Залиште поле порожнім, щоб не змінювати значення.");
        string name = ReadOptional($"ПІБ ({existing.FullName}): ") ?? existing.FullName;
        string phone = ReadOptional($"Телефон ({existing.Phone}): ") ?? existing.Phone;

        _readers.UpdateReader(new Reader
        {
            CardNumber = existing.CardNumber,
            FullName = name,
            Phone = phone,
            RegisteredAt = existing.RegisteredAt
        });
        Console.WriteLine("Дані читача оновлено.");
    }

    private void ShowLoansMenu()
    {
        Console.WriteLine("\n--- Видача й повернення ---");
        Console.WriteLine("1. Видати книгу");
        Console.WriteLine("2. Повернути книгу");
        Console.WriteLine("3. Активні видачі");
        Console.WriteLine("0. Назад");
        Console.Write("> ");

        switch (Console.ReadLine()?.Trim())
        {
            case "1":
                string isbn = ReadRequired("ISBN книги: ");
                int card = ReadInt("Номер квитка читача: ");
                Loan loan = _loans.IssueBook(isbn, card, _clock.Now);
                Console.WriteLine($"Видачу №{loan.Id} оформлено. Повернути до {loan.DueAt:yyyy-MM-dd}.");
                break;
            case "2":
                int loanId = ReadInt("Номер видачі (ID): ");
                decimal fine = _loans.ReturnBook(loanId, _clock.Now);
                Console.WriteLine(fine > 0
                    ? $"Книгу повернуто. Штраф за прострочення: {fine:F2} грн."
                    : "Книгу повернуто вчасно. Штрафу немає.");
                break;
            case "3":
                var active = _loans.GetActiveLoans();
                if (active.Count == 0)
                {
                    Console.WriteLine("Активних видач немає.");
                    return;
                }
                foreach (Loan l in active)
                {
                    Console.WriteLine($"ID {l.Id} | ISBN: {l.Isbn} | Квиток №{l.CardNumber} | Видано: {l.IssuedAt:yyyy-MM-dd} | До: {l.DueAt:yyyy-MM-dd}");
                }
                break;
            case "0":
                break;
            default:
                Console.WriteLine("Невірний вибір.");
                break;
        }
    }

    private void ShowSearchMenu()
    {
        Console.WriteLine("\n--- Пошук книг ---");
        string? text = ReadOptional("Частина назви або автора (Enter — пропустити): ");
        int? year = ReadOptionalInt("Рік видання (Enter — пропустити): ");
        string? genre = ReadOptional("Жанр (Enter — пропустити): ");
        string sortBy = ReadOptional("Сортування (title / author / year): ") ?? "title";

        var results = _books.SearchBooks(text, year, genre, sortBy);
        PrintBooks(results);
    }

    private void ShowStatsMenu()
    {
        Console.WriteLine("\n--- Статистика ---");
        Console.WriteLine("1. Топ-5 найпопулярніших книг");
        Console.WriteLine("2. Читачі з простроченими книгами");
        Console.WriteLine("3. Середня тривалість видачі (днів)");
        Console.WriteLine("4. Кількість видач за місяцями року");
        Console.WriteLine("0. Назад");
        Console.Write("> ");

        switch (Console.ReadLine()?.Trim())
        {
            case "1":
                var top = _stats.GetTopPopularBooks(5);
                if (top.Count == 0) { Console.WriteLine("Видач ще не було."); return; }
                foreach (var item in top)
                    Console.WriteLine($"{item.Book.Title} ({item.Book.Author}) — {item.LoanCount} видач");
                break;
            case "2":
                var overdue = _stats.GetOverdueReaders(_clock.Now);
                if (overdue.Count == 0) { Console.WriteLine("Прострочених видач немає."); return; }
                foreach (var item in overdue)
                    Console.WriteLine($"Квиток №{item.Reader.CardNumber} | {item.Reader.FullName} | Прострочено книг: {item.OverdueBooksCount} | Штраф: {item.TotalFine:F2} грн");
                break;
            case "3":
                Console.WriteLine($"Середня тривалість видачі: {_stats.GetAverageLoanDurationDays():F2} дн.");
                break;
            case "4":
                int year = ReadInt("Введіть рік: ");
                foreach (var m in _stats.GetMonthlyLoans(year))
                    Console.WriteLine($"Місяць {m.Month,2}: {m.Count} видач");
                break;
            case "0": break;
            default: Console.WriteLine("Невірний вибір."); break;
        }
    }

    private void PrintBooks(IReadOnlyList<Book> books)
    {
        if (books.Count == 0)
        {
            Console.WriteLine("Книги не знайдено.");
            return;
        }

        foreach (Book b in books)
        {
            int available = _books.GetAvailableCopies(b.Isbn);
            Console.WriteLine($"[{b.Isbn}] \"{b.Title}\" — {b.Author} ({b.Year}, {b.Genre}) | Доступно: {available}/{b.Copies}");
        }
    }

    private static string ReadRequired(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }
            Console.WriteLine("Поле не може бути порожнім.");
        }
    }

    private static string? ReadOptional(string prompt)
    {
        Console.Write(prompt);
        string? input = Console.ReadLine();
        return string.IsNullOrWhiteSpace(input) ? null : input.Trim();
    }

    private static int ReadInt(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int value))
            {
                return value;
            }
            Console.WriteLine("Введіть коректне ціле число.");
        }
    }

    private static int? ReadOptionalInt(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }
            if (int.TryParse(input, out int value))
            {
                return value;
            }
            Console.WriteLine("Введіть коректне ціле число або натисніть Enter.");
        }
    }
}
