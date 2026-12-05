using System;
using System.IO;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Writes a file so a crash never leaves it half-written: the new text goes to ".tmp" first and then replaces the
    /// file. The previous version is kept as ".bak", the last copy known to be good.
    /// </summary>
    internal static class AtomicJsonFile
    {
        public static void WriteAllText(string path, string contents)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, contents);

            if (!File.Exists(path))
            {
                File.Move(temporaryPath, path);
                return;
            }

            string backupPath = path + ".bak";
            try
            {
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }

                File.Replace(temporaryPath, path, backupPath, true);
            }
            catch (PlatformNotSupportedException)
            {
                CopyFallback(temporaryPath, path, backupPath);
            }
            catch (IOException)
            {
                CopyFallback(temporaryPath, path, backupPath);
            }
        }

        /// <summary>Renames a file that cannot be used to "name.corrupt-{ticks}" so it is kept but never read again.</summary>
        public static string Quarantine(string path, string reason = "corrupt")
        {
            if (!File.Exists(path)) return null;
            string target = $"{path}.{reason}-{DateTime.UtcNow.Ticks}";
            File.Move(path, target);
            return target;
        }

        private static void CopyFallback(string temporaryPath, string destinationPath, string backupPath)
        {
            File.Copy(destinationPath, backupPath, true);
            File.Copy(temporaryPath, destinationPath, true);
            File.Delete(temporaryPath);
        }
    }
}
