using System.Security.Cryptography;

namespace RemControl;
public static class Ref
{
    public const string ShopRole = "Механик цеха", Chief = "Главный механик", Draft = "Черновик", Pending = "На согласовании", Approved = "Утверждено", Rejected = "Отклонено", Active = "Выполняется", Done = "Завершено", Cancel = "Отменено", To = "Техническое обслуживание";
    public static readonly string[] Types = ["Текущий ремонт", "Плановый ремонт", "Капитальный ремонт", To], States = ["Исправно", "Требует обслуживания", "На ремонте", "Неработоспособно"], Statuses = [Draft, Pending, Approved, Rejected, Active, Done, Cancel], Categories = ["Токарные станки", "Фрезерные станки", "Сверлильные станки", "Шлифовальные станки", "Станки с ЧПУ", "Гидравлические прессы", "Компрессорное оборудование", "Подъемное оборудование", "Сварочное оборудование", "Прочее оборудование"], Priorities = ["Обычный", "Высокий", "Срочный"], Outcomes = ["Работы выполнены, оборудование исправно", "Работы выполнены частично", "Неисправность не устранена"];
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return Convert.ToBase64String(salt) + "." + Convert.ToBase64String(Key(password, salt));
    }

    static byte[] Key(string p, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(p, salt, 150000, HashAlgorithmName.SHA256, 32);
    public static bool Verify(string p, string stored)
    {
        var a = stored.Split('.');
        return CryptographicOperations.FixedTimeEquals(Key(p, Convert.FromBase64String(a[0])), Convert.FromBase64String(a[1]));
    }
}

public record Row
{
    public int Id { get; set; }
}

public record Shop : Row
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Archived { get; set; }
}

public record Person : Row
{
    public string Login { get; set; } = "";
    public string Name { get; set; } = "";
    public string Role { get; set; } = Ref.ShopRole;
    public int? ShopId { get; set; }
    public string Hash { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public record Machine : Row
{
    public string Number { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = Ref.Categories[0];
    public int ShopId { get; set; }
    public string Model { get; set; } = "";
    public string Serial { get; set; } = "";
    public string Maker { get; set; } = "";
    public int? Year { get; set; }
    public DateTime? Commissioned { get; set; }
    public int? Interval { get; set; }
    public string State { get; set; } = Ref.States[0];
    public string Notes { get; set; } = "";
    public bool Archived { get; set; }
}

public record Job : Row
{
    public int ShopId { get; set; }
    public int MachineId { get; set; }
    public int PersonId { get; set; }
    public string Type { get; set; } = Ref.Types[0];
    public string Status { get; set; } = Ref.Draft;
    public DateTime Start { get; set; } = DateTime.Today;
    public DateTime End { get; set; } = DateTime.Today;
    public string Reason { get; set; } = "";
    public string Plan { get; set; } = "";
    public string Priority { get; set; } = Ref.Priorities[0];
    public bool Stop { get; set; }
    public string Estimate { get; set; } = "";
    public string Notes { get; set; } = "";
    public int? ParentId { get; set; }
    public DateTime? Began { get; set; }
    public DateTime? Finished { get; set; }
    public string Actual { get; set; } = "";
    public string Result { get; set; } = "";
    public string Problems { get; set; } = "";
    public string Advice { get; set; } = "";
    public string Parts { get; set; } = "";
    public string Materials { get; set; } = "";
    public decimal Downtime { get; set; }
    public string? FinalState { get; set; }
    public bool Repeat { get; set; }
    public string Number => "РМ-" + Id.ToString("D6");
    public bool Closed => Status is Ref.Done or Ref.Cancel;
    public bool Scheduled => Status is Ref.Approved or Ref.Active;
    public int Late => Scheduled ? Math.Max(0, (DateTime.Today - End.Date).Days) : 0;
}

public record Request : Row
{
    public int JobId { get; set; }
    public int PersonId { get; set; }
    public string Kind { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public string Decision { get; set; } = Ref.Pending;
}

public record Entry : Row
{
    public DateTime Time { get; set; } = DateTime.Now;
    public int PersonId { get; set; }
    public string Entity { get; set; } = "";
    public int Target { get; set; }
    public string Action { get; set; } = "";
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
}

public class State
{
    public List<Shop> Shops { get; set; } = [];
    public List<Person> People { get; set; } = [];
    public List<Machine> Machines { get; set; } = [];
    public List<Job> Jobs { get; set; } = [];
    public List<Request> Requests { get; set; } = [];
    public List<Entry> Log { get; set; } = [];
    public int Version { get; set; }
}
