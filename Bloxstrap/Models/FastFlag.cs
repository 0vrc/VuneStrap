namespace Bloxstrap.Models
{
    public class FastFlag
    {
        // public bool Enabled { get; set; }
        public string Name { get; set; } = null!;
        public string Value { get; set; } = null!;

        public override string ToString() => $"{Name}: {Value}"; // what a screen reader calls the row
    }
}
