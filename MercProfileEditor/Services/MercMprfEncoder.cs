using MercProfileEditor.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MercProfileEditor.Services
{
    public static class MercMprfEncoder
    {
        private const int MaxProfiles = 8;
        private const int MaxOverrides = 34;
        private const int MaxNameLength = 14;
        private const int MaxPayloadSize = 4096;

        public static byte[] Encode(IEnumerable<MercProfile> profiles)
        {
            ArgumentNullException.ThrowIfNull(profiles);

            List<MercProfile> customProfiles = profiles
                .Where(profile => !profile.IsDefault)
                .ToList();

            if (customProfiles.Count < 1 ||
                customProfiles.Count > MaxProfiles)
            {
                throw new InvalidDataException(
                    "MPRF requires between 1 and 8 custom profiles.");
            }

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(
                stream, Encoding.ASCII, leaveOpen: true);

            // MPRF header and format version.
            writer.Write(Encoding.ASCII.GetBytes("MPRF"));
            writer.Write((byte)1);
            writer.Write((byte)customProfiles.Count);

            foreach (MercProfile profile in customProfiles)
            {
                if (string.IsNullOrWhiteSpace(profile.Name) ||
                    profile.Name.Length > MaxNameLength ||
                    profile.Name.Any(c => c < 0x20 || c > 0x7E))
                {
                    throw new InvalidDataException(
                        $"Invalid profile name: {profile.Name}");
                }

                byte[] nameBytes =
                    Encoding.ASCII.GetBytes(profile.Name);

                writer.Write((byte)nameBytes.Length);
                writer.Write(nameBytes);

                if (profile.KeyAssignments.Count > MaxOverrides)
                {
                    throw new InvalidDataException(
                        $"Too many overrides in profile {profile.Name}.");
                }

                writer.Write((byte)profile.KeyAssignments.Count);

                var usedSources = new HashSet<(ushort Page, ushort Usage)>();

                foreach (var assignment in profile.KeyAssignments)
                {
                    MercKeyDefinition? definition =
                        MercKeyDefinitions.All.FirstOrDefault(
                            key => key.Id == assignment.Key);

                    if (definition == null)
                    {
                        throw new InvalidDataException(
                            $"Unknown gaming key: {assignment.Key}");
                    }
                    if (!usedSources.Add((
                        definition.InputUsagePage,
                        definition.InputUsage)))
                    {
                        throw new InvalidDataException(
                            $"Duplicate HID source in profile {profile.Name}: " +
                            assignment.Key);
                    }

                    // BinaryWriter writes ushort values little-endian.
                    writer.Write(definition.InputUsagePage);
                    writer.Write(definition.InputUsage);

                    writer.Write(assignment.Value.OutputKey);
                    writer.Write(assignment.Value.Modifiers);
                }
            }

            writer.Flush();

            if (stream.Length > MaxPayloadSize)
            {
                throw new InvalidDataException(
                    "MPRF payload exceeds 4096 bytes.");
            }

            return stream.ToArray();
        }
    }
}