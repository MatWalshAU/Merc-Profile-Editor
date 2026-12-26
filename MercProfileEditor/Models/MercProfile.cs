using System;
using System.Collections.Generic;
namespace MercProfileEditor.Models
{
    public class MercProfile
    {
        // Custom key assignments for this profile.
        // Keys without an override inherit their default mapping.
        public Dictionary<string, MercKeyAssignment> KeyAssignments { get; } =
            new(StringComparer.OrdinalIgnoreCase);
        public string Name { get; set; } = string.Empty;

        public bool IsDefault { get; set; }

        public override string ToString()
        {
            return Name;
        }
    }
}