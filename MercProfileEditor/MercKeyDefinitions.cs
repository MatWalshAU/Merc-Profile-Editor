using System;
using System.Linq;
using System.Collections.Generic;

namespace MercProfileEditor.Models
{
    public static class MercKeyDefinitions
    {
        public static readonly IReadOnlyList<MercKeyDefinition> All =
            new List<MercKeyDefinition>
            {
                // Gaming number row
                new() { Id = "G_1", Label = "1", InputUsagePage = 0x07, InputUsage = 0x59, DefaultOutputKey = 0x1E },
                new() { Id = "G_2", Label = "2", InputUsagePage = 0x07, InputUsage = 0x5A, DefaultOutputKey = 0x1F },
                new() { Id = "G_3", Label = "3", InputUsagePage = 0x07, InputUsage = 0x5B, DefaultOutputKey = 0x20 },
                new() { Id = "G_4", Label = "4", InputUsagePage = 0x07, InputUsage = 0x5C, DefaultOutputKey = 0x21 },
                new() { Id = "G_5", Label = "5", InputUsagePage = 0x07, InputUsage = 0x5D, DefaultOutputKey = 0x22 },
                new() { Id = "G_6", Label = "6", InputUsagePage = 0x07, InputUsage = 0x5E, DefaultOutputKey = 0x23 },
                new() { Id = "G_7", Label = "7", InputUsagePage = 0x07, InputUsage = 0x5F, DefaultOutputKey = 0x24 },
                new() { Id = "G_8", Label = "8", InputUsagePage = 0x07, InputUsage = 0x60, DefaultOutputKey = 0x25 },
                new() { Id = "G_9", Label = "9", InputUsagePage = 0x07, InputUsage = 0x61, DefaultOutputKey = 0x26 },
                new() { Id = "G_10", Label = "10", InputUsagePage = 0x07, InputUsage = 0x62, DefaultOutputKey = 0x27 },
                new() { Id = "G_11", Label = "11", InputUsagePage = 0x07, InputUsage = 0x57, DefaultOutputKey = 0x2D },

                // Special gaming keys
                new() { Id = "G_Q_LOAD", Label = "Q LOAD", InputUsagePage = 0x07, InputUsage = 0x76, DefaultOutputKey = 0x76 },
                new() { Id = "G_PRT_SCR", Label = "PRT SCR", InputUsagePage = 0x07, InputUsage = 0x46, DefaultOutputKey = 0x46 },
                new() { Id = "G_Q_SAVE", Label = "Q SAVE", InputUsagePage = 0x07, InputUsage = 0x79, DefaultOutputKey = 0x79 },
                new() { Id = "G_CAPS", Label = "CAP", InputUsagePage = 0x07, InputUsage = 0x77, DefaultOutputKey = 0x39 },

                // Gaming modifiers
                new() { Id = "G_L_SHIFT", Label = "L SHIFT", InputUsagePage = 0x07, InputUsage = 0x54, DefaultModifiers = 0x02 },
                new() { Id = "G_L_CTRL", Label = "L CTRL", InputUsagePage = 0x07, InputUsage = 0x63, DefaultModifiers = 0x01 },
                new() { Id = "G_L_ALT", Label = "L ALT", InputUsagePage = 0x0C, InputUsage = 0x018A, DefaultModifiers = 0x04 },

                // Gaming letters
                new() { Id = "G_T", Label = "T", InputUsagePage = 0x07, InputUsage = 0x6B, DefaultOutputKey = 0x17 },
                new() { Id = "G_F", Label = "F", InputUsagePage = 0x07, InputUsage = 0x67, DefaultOutputKey = 0x09 },
                new() { Id = "G_G", Label = "G", InputUsagePage = 0x07, InputUsage = 0x6C, DefaultOutputKey = 0x0A },
                new() { Id = "G_V", Label = "V", InputUsagePage = 0x07, InputUsage = 0x6D, DefaultOutputKey = 0x19 },
                new() { Id = "G_B", Label = "B", InputUsagePage = 0x07, InputUsage = 0x6E, DefaultOutputKey = 0x05 },
                new() { Id = "G_P", Label = "P", InputUsagePage = 0x07, InputUsage = 0x74, DefaultOutputKey = 0x13 },
                new() { Id = "G_C", Label = "C", InputUsagePage = 0x07, InputUsage = 0x6F, DefaultOutputKey = 0x06 },

                // Space
                new() { Id = "G_SPACE", Label = "SPACE", InputUsagePage = 0x07, InputUsage = 0x55, DefaultOutputKey = 0x2C },

                // Consumer Control gaming keys
                new() { Id = "G_Q", Label = "Q", InputUsagePage = 0x0C, InputUsage = 0x0227, DefaultOutputKey = 0x14 },
                new() { Id = "G_W", Label = "W", InputUsagePage = 0x0C, InputUsage = 0x0223, DefaultOutputKey = 0x1A },
                new() { Id = "G_E", Label = "E", InputUsagePage = 0x0C, InputUsage = 0x0221, DefaultOutputKey = 0x08 },
                new() { Id = "G_A", Label = "A", InputUsagePage = 0x0C, InputUsage = 0x0224, DefaultOutputKey = 0x04 },
                new() { Id = "G_S", Label = "S", InputUsagePage = 0x0C, InputUsage = 0x0226, DefaultOutputKey = 0x16 },
                new() { Id = "G_D", Label = "D", InputUsagePage = 0x0C, InputUsage = 0x0225, DefaultOutputKey = 0x07 },
                new() { Id = "G_R", Label = "R", InputUsagePage = 0x0C, InputUsage = 0x022A, DefaultOutputKey = 0x15 },
                new() { Id = "G_TAB", Label = "TAB", InputUsagePage = 0x0C, InputUsage = 0x0192, DefaultOutputKey = 0x2B }
            };
        public static void Validate()
        {
            // Confirm the expected number of gaming keys.
            if (All.Count != 34)
            {
                throw new InvalidOperationException(
                    $"Expected 34 gaming keys, found {All.Count}.");
            }

            // Check for empty identifiers.
            if (All.Any(k => string.IsNullOrWhiteSpace(k.Id)))
            {
                throw new InvalidOperationException(
                    "One or more gaming keys have an empty identifier.");
            }

            // Check for duplicate identifiers.
            var duplicateIds = All
                .GroupBy(k => k.Id, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicateIds.Count > 0)
            {
                throw new InvalidOperationException(
                    "Duplicate gaming key identifiers: " +
                    string.Join(", ", duplicateIds));
            }

            // Check for duplicate HID input combinations.
            var duplicateInputs = All
                .GroupBy(k => (k.InputUsagePage, k.InputUsage))
                .Where(g => g.Count() > 1)
                .Select(g =>
                    $"Page 0x{g.Key.InputUsagePage:X2}, " +
                    $"Usage 0x{g.Key.InputUsage:X4}")
                .ToList();

            if (duplicateInputs.Count > 0)
            {
                throw new InvalidOperationException(
                    "Duplicate HID input mappings: " +
                    string.Join(", ", duplicateInputs));
            }
        }
    }
}