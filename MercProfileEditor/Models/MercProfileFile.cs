using System.Collections.Generic;

namespace MercProfileEditor.Models
{
    public class MercProfileFile
    {
        public required int FormatVersion { get; set; }

        public required List<MercSavedProfile> Profiles { get; set; }
            = new();
    }

    public class MercSavedProfile
    {
        public required string Name { get; set; }

        public required Dictionary<string, MercSavedAssignment> KeyAssignments
        { get; set; } = new();
    }

    public class MercSavedAssignment
    {
        public required byte OutputKey { get; set; }

        public required byte Modifiers { get; set; }
    }
}