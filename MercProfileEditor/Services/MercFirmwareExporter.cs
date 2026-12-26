using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MercProfileEditor.Models;

namespace MercProfileEditor.Services
{
    public static class MercFirmwareExporter
    {
        private static string EscapeCppString(string value)
        {
            var sb = new StringBuilder();

            foreach (char c in value)
            {
                switch (c)
                {
                    case '\\':
                        sb.Append("\\\\");
                        break;

                    case '"':
                        sb.Append("\\\"");
                        break;

                    case '\n':
                        sb.Append("\\n");
                        break;

                    case '\r':
                        sb.Append("\\r");
                        break;

                    case '\t':
                        sb.Append("\\t");
                        break;

                    default:
                        sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }

        public static string Generate(
            IEnumerable<MercProfile> profiles)
        {
            var customProfiles = profiles
                .Where(p => !p.IsDefault)
                .ToList();

            if (customProfiles.Count == 0)
            {
                throw new InvalidOperationException(
                    "At least one custom profile is required for firmware export.");
            }

            var sb = new StringBuilder();

            sb.AppendLine("#pragma once");
            sb.AppendLine("#include \"ProfileManager.h\"");
            sb.AppendLine();
            sb.AppendLine("// ============================================================");
            sb.AppendLine("// SteelSeries Merc USB Adapter");
            sb.AppendLine("// Generated Profile Configuration");
            sb.AppendLine("// Compatible with firmware v1.2");
            sb.AppendLine("// ============================================================");
            sb.AppendLine();
            sb.AppendLine("// Default remains protected at index 0.");
            sb.AppendLine("// Unspecified gaming keys inherit Default mappings.");
            sb.AppendLine();

            // Generate override arrays for customised profiles.
            for (int i = 0; i < customProfiles.Count; i++)
            {
                MercProfile profile = customProfiles[i];

                if (profile.KeyAssignments.Count == 0)
                    continue;

                string arrayName = $"profile{i + 1}Overrides";

                sb.AppendLine(
                    $"static const ProfileOverride {arrayName}[] = {{");

                foreach (MercKeyDefinition definition in MercKeyDefinitions.All)
                {
                    if (!profile.KeyAssignments.TryGetValue(
                        definition.Id, out MercKeyAssignment? assignment))
                    {
                        continue;
                    }

                    sb.AppendLine(
                        $"    {{0x{definition.InputUsagePage:X2}, " +
                        $"0x{definition.InputUsage:X4}, " +
                        $"0x{assignment.OutputKey:X2}, " +
                        $"0x{assignment.Modifiers:X2}}}, " +
                        $"// {definition.Label}");
                }


                sb.AppendLine("};");
                sb.AppendLine();
            }

            // Generate the custom profile list.
            sb.AppendLine(
                "static const ProfileDefinition customProfiles[] = {");

            for (int i = 0; i < customProfiles.Count; i++)
            {
                MercProfile profile = customProfiles[i];

                string arrayName = profile.KeyAssignments.Count == 0
                    ? "nullptr"
                    : $"profile{i + 1}Overrides";

                string count = profile.KeyAssignments.Count == 0
                    ? "0"
                    : $"sizeof({arrayName}) / sizeof({arrayName}[0])";

                string comma = i < customProfiles.Count - 1 ? "," : "";

                string escapedName = EscapeCppString(profile.Name);

                sb.AppendLine(
                    $"    {{\"{escapedName}\", {arrayName}, {count}}}{comma}");
            }

            sb.AppendLine("};");
            sb.AppendLine();

            sb.AppendLine(
                "static constexpr size_t CUSTOM_PROFILE_COUNT =");
            sb.AppendLine(
                "    sizeof(customProfiles) / sizeof(customProfiles[0]);");

            return sb.ToString();
        }
    }
}