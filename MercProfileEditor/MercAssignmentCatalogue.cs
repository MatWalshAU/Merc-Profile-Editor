using System;
using System.Collections.Generic;
using System.Linq;

namespace MercProfileEditor.Models
{
    public static class MercAssignmentCatalogue
    {
        private static readonly List<MercAssignmentOption> _options = new();

        public static IReadOnlyList<MercAssignmentOption> All => _options;

        public static IReadOnlyList<string> Categories =>
            _options
                .Select(o => o.Category)
                .Distinct()
                .ToList();

        static MercAssignmentCatalogue()
        {
            // Letters A-Z
            for (byte i = 0; i < 26; i++)
            {
                Add("Letters",
                    ((char)('A' + i)).ToString(),
                    (byte)(0x04 + i));
            }

            // Numbers 1-9
            for (byte i = 0; i < 9; i++)
            {
                Add("Numbers",
                    (i + 1).ToString(),
                    (byte)(0x1E + i));
            }

            Add("Numbers", "0", 0x27);

            // Function keys F1-F12
            for (byte i = 0; i < 12; i++)
            {
                Add("Function Keys",
                    $"F{i + 1}",
                    (byte)(0x3A + i));
            }

            // Symbols and punctuation
            Add("Symbols", "Minus (-)", 0x2D);
            Add("Symbols", "Equals (=)", 0x2E);
            Add("Symbols", "Plus (+)", 0x2E, 0x02);
            Add("Symbols", "Left Bracket ([)", 0x2F);
            Add("Symbols", "Right Bracket (])", 0x30);
            Add("Symbols", "Backslash", 0x31);
            Add("Symbols", "Semicolon (;)", 0x33);
            Add("Symbols", "Apostrophe (')", 0x34);
            Add("Symbols", "Grave Accent (`)", 0x35);
            Add("Symbols", "Comma (,)", 0x36);
            Add("Symbols", "Period (.)", 0x37);
            Add("Symbols", "Slash (/)", 0x38);

            // Numeric keypad operators
            Add("Numpad", "Divide (/)", 0x54);
            Add("Numpad", "Multiply (*)", 0x55);
            Add("Numpad", "Subtract (-)", 0x56);
            Add("Numpad", "Add (+)", 0x57);
            Add("Numpad", "Decimal (.)", 0x63);

            // Function keys F13-F24
            for (byte i = 0; i < 12; i++)
            {
                Add("Function Keys",
                    $"F{i + 13}",
                    (byte)(0x68 + i));
            }

            // Navigation
            Add("Navigation", "Right Arrow", 0x4F);
            Add("Navigation", "Left Arrow", 0x50);
            Add("Navigation", "Down Arrow", 0x51);
            Add("Navigation", "Up Arrow", 0x52);
            Add("Navigation", "Home", 0x4A);
            Add("Navigation", "End", 0x4D);
            Add("Navigation", "Page Up", 0x4B);
            Add("Navigation", "Page Down", 0x4E);

            // Editing
            Add("Editing", "Enter", 0x28);
            Add("Editing", "Escape", 0x29);
            Add("Editing", "Backspace", 0x2A);
            Add("Editing", "Tab", 0x2B);
            Add("Editing", "Space", 0x2C);
            Add("Editing", "Insert", 0x49);
            Add("Editing", "Delete", 0x4C);
            Add("Editing", "Print Screen", 0x46);

            // Toggles
            Add("Toggles", "Caps Lock", 0x39);
            Add("Toggles", "Num Lock", 0x53);
            Add("Toggles", "Scroll Lock", 0x47);

            // Modifier-only assignments
            Add("Modifiers", "Left Ctrl", 0, 0x01);
            Add("Modifiers", "Left Shift", 0, 0x02);
            Add("Modifiers", "Left Alt", 0, 0x04);
            Add("Modifiers", "Left Windows", 0, 0x08);
            Add("Modifiers", "Right Ctrl", 0, 0x10);
            Add("Modifiers", "Right Shift", 0, 0x20);
            Add("Modifiers", "Right Alt", 0, 0x40);
            Add("Modifiers", "Right Windows", 0, 0x80);

            // Windows shortcuts
            Add("Windows Shortcuts", "Copy (Ctrl+C)", 0x06, 0x01);
            Add("Windows Shortcuts", "Cut (Ctrl+X)", 0x1B, 0x01);
            Add("Windows Shortcuts", "Paste (Ctrl+V)", 0x19, 0x01);
            Add("Windows Shortcuts", "Undo (Ctrl+Z)", 0x1D, 0x01);
            Add("Windows Shortcuts", "Redo (Ctrl+Y)", 0x1C, 0x01);
            Add("Windows Shortcuts", "Select All (Ctrl+A)", 0x04, 0x01);
            Add("Windows Shortcuts", "Save (Ctrl+S)", 0x16, 0x01);
            Add("Windows Shortcuts", "Find (Ctrl+F)", 0x09, 0x01);
            Add("Windows Shortcuts", "Switch Apps (Alt+Tab)", 0x2B, 0x04);
            Add("Windows Shortcuts", "Show Desktop (Win+D)", 0x07, 0x08);
            Add("Windows Shortcuts", "Lock PC (Win+L)", 0x0F, 0x08);
            Add("Windows Shortcuts", "File Explorer (Win+E)", 0x08, 0x08);

            // Presentation shortcuts
            Add("Presentation", "Start Slideshow (F5)", 0x3E);
            Add("Presentation", "Start From Current (Shift+F5)", 0x3E, 0x02);
            Add("Presentation", "Next Slide (Page Down)", 0x4E);
            Add("Presentation", "Previous Slide (Page Up)", 0x4B);
            Add("Presentation", "End Slideshow (Esc)", 0x29);

            // Browser shortcuts
            Add("Browser", "Back (Alt+Left)", 0x50, 0x04);
            Add("Browser", "Forward (Alt+Right)", 0x4F, 0x04);
            Add("Browser", "Refresh (Ctrl+R)", 0x15, 0x01);
            Add("Browser", "New Tab (Ctrl+T)", 0x17, 0x01);
            Add("Browser", "Close Tab (Ctrl+W)", 0x1A, 0x01);
            Add("Browser", "Reopen Tab (Ctrl+Shift+T)", 0x17, 0x03);
        }

        private static void Add(
            string category,
            string name,
            byte outputKey,
            byte modifiers = 0)
        {
            _options.Add(new MercAssignmentOption
            {
                Category = category,
                Name = name,
                OutputKey = outputKey,
                Modifiers = modifiers
            });
        }

        public static IReadOnlyList<MercAssignmentOption> GetByCategory(
            string category)
        {
            return _options
                .Where(o => string.Equals(
                    o.Category,
                    category,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        public static MercAssignmentOption? Find(
            byte outputKey,
            byte modifiers)
        {
            return _options.FirstOrDefault(o =>
                o.OutputKey == outputKey &&
                o.Modifiers == modifiers);
        }
    }
}