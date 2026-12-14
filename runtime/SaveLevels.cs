using System;
using System.IO;
using Game;
using Ionic.Zip;

namespace TNCP
{
    internal static class SaveLevels
    {
        // Deadfire 5.1 writes a component version table, then persistent records.
        // CharacterClassLevelData v2 stores enum, class GUID, subclass GUID, level
        // and power points. Only inspect the party scene. Never deserialize a save
        // into game state or extract files into the player's saved games directory.
        internal static int Read(string path)
        {
            using (var archive = ZipFile.Read(path))
            {
                var entry = archive["crosssceneobjects.lvl"];
                if (entry == null || entry.UncompressedSize < 28 || entry.UncompressedSize > 16777216)
                    return -1;
                var bytes = new byte[(int)entry.UncompressedSize];
                using (var input = entry.OpenReader())
                {
                    int n = 0;
                    while (n < bytes.Length)
                    {
                        int read = input.Read(bytes, n, bytes.Length - n);
                        if (read == 0) return -1;
                        n += read;
                    }
                }
                return HighestLevel(bytes);
            }
        }

        internal static int HighestLevel(byte[] bytes)
        {
            if (bytes.Length < 28 || BitConverter.ToInt32(bytes, 0) != 1) return -1;
            int types = BitConverter.ToInt32(bytes, 4);
            if (types <= 0 || types > (bytes.Length - 12) / 20) return -1;
            var id = CharacterClassLevelData.TypeID.ToByteArray();
            int start = 8 + 20 * types;
            int version = 0;
            for (int i = 8; i < start; i += 20)
                if (Matches(bytes, i, id)) version = BitConverter.ToInt32(bytes, i + 16);
            if (version != 2) return -1;
            int max = -1;
            for (int i = start + 4; i <= bytes.Length - 60; i++)
            {
                if (bytes[i] != id[0] || !Matches(bytes, i, id)) continue;
                int level = BitConverter.ToInt32(bytes, i + 52);
                if (level > 0 && level < 1000) max = Math.Max(max, level);
                i += 59;
            }
            return max;
        }

        private static bool Matches(byte[] bytes, int offset, byte[] id)
        {
            for (int i = 0; i < id.Length; i++)
                if (bytes[offset + i] != id[i]) return false;
            return true;
        }
    }
}
