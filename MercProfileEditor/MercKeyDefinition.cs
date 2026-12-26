namespace MercProfileEditor.Models
{
    public class MercKeyDefinition
    {
        // Physical gaming key identifier, e.g. G_W.
        public string Id { get; init; } = string.Empty;

        // Original label displayed on the key.
        public string Label { get; init; } = string.Empty;

        // USB HID input identification.
        public ushort InputUsagePage { get; init; }
        public ushort InputUsage { get; init; }

        // Default keyboard output.
        public byte DefaultOutputKey { get; init; }

        // Default modifier bitmask.
        public byte DefaultModifiers { get; init; }
    }
}