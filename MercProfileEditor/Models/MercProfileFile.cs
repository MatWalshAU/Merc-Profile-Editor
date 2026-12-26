using System.Collections.Generic;

namespace MercProfileEditor.Models
{
    public class MercProfileFile
    {
        public int FormatVersion { get; set; } = 1;

        public List<MercSavedProfile> Profiles { get; set; } = new();
    }

    public class MercSavedProfile
    {
        public string Name { get; set; } = string.Empty;

        public Dictionary<string, MercSavedAssignment> KeyAssignments
        { get; set; } = new();
    }

    public class MercSavedAssignment
    {
        public byte OutputKey { get; set; }

        public byte Modifiers { get; set; }
    }
}