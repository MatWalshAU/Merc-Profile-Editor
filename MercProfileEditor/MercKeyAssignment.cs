namespace MercProfileEditor.Models
{
    public class MercKeyAssignment
    {
        // Physical gaming key identifier, e.g. G_W.
        public string KeyId { get; set; } = string.Empty;

        // USB HID keyboard output usage.
        // Zero indicates no ordinary key output.
        public byte OutputKey { get; set; }

        // USB HID modifier bitmask.
        public byte Modifiers { get; set; }
    }
}