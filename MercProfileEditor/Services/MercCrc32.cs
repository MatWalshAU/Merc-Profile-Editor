using System;

namespace MercProfileEditor.Services
{
    public static class MercCrc32
    {
        public static uint Calculate(ReadOnlySpan<byte> data)
        {
            uint crc = 0xFFFFFFFF;

            foreach (byte value in data)
            {
                crc ^= value;

                for (int bit = 0; bit < 8; bit++)
                {
                    if ((crc & 1) != 0)
                    {
                        crc = (crc >> 1) ^ 0xEDB88320;
                    }
                    else
                    {
                        crc >>= 1;
                    }
                }
            }

            return crc ^ 0xFFFFFFFF;
        }
    }
}