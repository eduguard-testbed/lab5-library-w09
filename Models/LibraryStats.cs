namespace Library.Models;

// Модель для звіту по найпопулярніших книгах
public class BookPopularity
{
    public Book Book { get; set; } = new();
    public int LoanCount { get; set; }
}

// Інформація про читача з простроченими книгами та сумою штрафу
public class OverdueReaderInfo
{
    public Reader Reader { get; set; } = new();
    public int OverdueBooksCount { get; set; }
    public decimal TotalFine { get; set; }
}

// Кількість видач за конкретний місяць року
public class MonthlyLoanCount
{
    public int Month { get; set; }
    public int Count { get; set; }
}
