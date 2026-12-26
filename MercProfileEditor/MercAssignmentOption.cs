namespace MercProfileEditor.Models
{
    public class MercAssignmentOption
    {
        // Category shown in the first dropdown.
        public string Category { get; init; } = string.Empty;

        // Friendly name shown in the assignment dropdown.
        public string Name { get; init; } = string.Empty;

        // USB HID keyboard output usage.
        public byte OutputKey { get; init; }

        // USB HID modifier bitmask.
        public byte Modifiers { get; init; }

        // Friendly display name.
        public override string ToString()
        {
            return Name;
        }
    }
}