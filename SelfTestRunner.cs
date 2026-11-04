using Library.Models;
using Library.Services;
using Library.Storage;

namespace Library;

// Простий режим самоперевірки для швидкого тестування всіх вимог (--selftest)
public static class SelfTestRunner
{
    private sealed class FakeClock : IClock
    {
        public DateTime Now { get; set; }
    }

    public static bool Run()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"library_selftest_{Guid.NewGuid():N}.json");
        try
        {
            var clock = new FakeClock { Now = new DateTime(2026, 3, 1, 10, 0, 0) };
            IRepository repo = new JsonFileRepository(tempFile);
            var service = new LibraryService(repo, clock);

            // 1. Додавання та редагування книг (усі дані вигадані)
            service.AddBook(new Book { Isbn = "ISBN-001", Title = "Тіні старого лісу", Author = "Олег Вітер", Year = 2020, Genre = "Фантастика", Copies = 2 });
            service.AddBook(new Book { Isbn = "ISBN-002", Title = "Алгоритми просто", Author = "Марія Степова", Year = 2022, Genre = "Навчальна", Copies = 1 });
            service.AddBook(new Book { Isbn = "ISBN-003", Title = "Зимова дорога", Author = "Олег Вітер", Year = 2018, Genre = "Роман", Copies = 1 });
            service.AddBook(new Book { Isbn = "ISBN-004", Title = "Основи баз даних", Author = "Тарас Гай", Year = 2021, Genre = "Навчальна", Copies = 1 });

            service.UpdateBook(new Book { Isbn = "ISBN-004", Title = "Основи баз даних", Author = "Тарас Гай", Year = 2021, Genre = "Навчальна", Copies = 2 });

            // 2. Додавання читачів (усі дані вигадані)
            service.AddReader(new Reader { CardNumber = 101, FullName = "Олена Квіткова", Phone = "+380001112233", RegisteredAt = clock.Now });
            service.AddReader(new Reader { CardNumber = 102, FullName = "Дмитро Сокіл", Phone = "+380004445566", RegisteredAt = clock.Now });

            // 3. Видача книг та обмеження (не більше 3 книг, лише наявні примірники)
            Loan loan1 = service.IssueBook("ISBN-001", 101, clock.Now);
            Loan loan2 = service.IssueBook("ISBN-002", 101, clock.Now);
            Loan loan3 = service.IssueBook("ISBN-003", 101, clock.Now);

            AssertThrows<InvalidOperationException>(() => service.IssueBook("ISBN-004", 101, clock.Now), "Читач не може взяти 4-ту книгу");
            AssertThrows<InvalidOperationException>(() => service.IssueBook("ISBN-002", 102, clock.Now), "Не можна видати відсутній примірник");
            AssertThrows<InvalidOperationException>(() => service.RemoveBook("ISBN-002"), "Не можна видалити видану книгу");
            AssertThrows<InvalidOperationException>(() => service.RemoveReader(101), "Не можна видалити читача з невернутими книгами");

            // 4. Перевірка повернення без прострочення та зі штрафом (14 днів, 5 грн/день)
            decimal fineOnTime = service.ReturnBook(loan1.Id, clock.Now.AddDays(14));
            AssertEqual(0m, fineOnTime, "Штраф при поверненні рівно через 14 днів має бути 0");

            // Прострочення на 3 дні => 15 грн
            var overdueList = service.GetOverdueReaders(clock.Now.AddDays(17));
            AssertEqual(1, overdueList.Count, "Має бути 1 читач із простроченням");
            AssertEqual(30m, overdueList[0].TotalFine, "Дві прострочені книги по 3 дні = 30 грн");

            decimal fineOverdue = service.ReturnBook(loan2.Id, clock.Now.AddDays(17));
            AssertEqual(15m, fineOverdue, "Штраф за 3 дні прострочення має бути 15 грн");

            // 5. Пошук та сортування
            var foundByAuthor = service.SearchBooks("вітер", null, null, "year");
            AssertEqual(2, foundByAuthor.Count, "Пошук за автором 'вітер' без урахування регістру");
            AssertEqual("ISBN-003", foundByAuthor[0].Isbn, "Сортування за роком: 2018 перед 2020");

            var foundByGenre = service.SearchBooks(null, 2022, "навчальна", "title");
            AssertEqual(1, foundByGenre.Count, "Пошук за роком та жанром");

            // 6. Статистика
            var top = service.GetTopPopularBooks(5);
            AssertEqual(3, top.Count, "У топі має бути 3 книги, які видавались");
            double avgDays = service.GetAverageLoanDurationDays();
            AssertTrue(avgDays > 15.0 && avgDays < 16.0, "Середня тривалість між 14 і 17 днями = 15.5");
            var monthly = service.GetMonthlyLoans(2026);
            AssertEqual(3, monthly.First(m => m.Month == 3).Count, "У березні 2026 має бути 3 видачі");

            // 7. Перевірка збереження та завантаження з JSON
            var reloadedService = new LibraryService(new JsonFileRepository(tempFile), clock);
            AssertEqual(4, reloadedService.GetAllBooks().Count, "Після завантаження JSON має бути 4 книги");
            AssertEqual(2, reloadedService.GetAllReaders().Count, "Після завантаження JSON має бути 2 читачі");
            AssertEqual(1, reloadedService.GetActiveLoans().Count, "Після завантаження JSON має бути 1 активна видача");

            Console.WriteLine("SELFTEST: Усі перевірки пройдено успішно.");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"SELFTEST FAILED: {ex.Message}");
            return false;
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"AssertTrue failed: {message}");
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"AssertEqual failed ({message}): expected '{expected}', got '{actual}'");
        }
    }

    private static void AssertThrows<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException($"AssertThrows<{typeof(TException).Name}> failed: {message}");
    }
}
