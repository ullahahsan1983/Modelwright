namespace Modelwright.Tests.Domain;

public enum Status { Open, Closed }

public class BaseEntity
{
    public Guid Id { get; set; }
    public DateTime Created { get; set; }
}

public class Order : BaseEntity
{
    public string Number { get; set; } = "";
    public Status Status { get; set; }
    public int? Priority { get; set; }
    public decimal Amount { get; set; }
    public List<Task> Tasks { get; set; } = [];
    public Task[] TaskArray { get; set; } = [];
    public IEnumerable<string> Labels { get; set; } = [];
    public Dictionary<string, int> Counters { get; set; } = new();
    public IReadOnlyDictionary<Status, List<Task>> TasksByStatus { get; set; } = new Dictionary<Status, List<Task>>();
    public byte[] Blob { get; set; } = [];
    public Unmapped? Unmapped { get; set; }
    public Guid? ParentId { get; set; }
    public string this[int index] => "";
}

public class Task
{
    public string Code { get; set; } = "";
    public DateTime? Done { get; set; }
}

public class Unmapped
{
    public string Value { get; set; } = "";
}

public class Hiding : BaseEntity
{
    public new string Created { get; set; } = "";
    public string Extra { get; set; } = "";
}

public class Ledger
{
    public int Id { get; set; }
    public string Owner { get; set; } = "";
    public decimal Balance { get; set; }
    public string Display => Owner + " " + Balance;
    public Unmapped Details { get; set; } = new();
}
