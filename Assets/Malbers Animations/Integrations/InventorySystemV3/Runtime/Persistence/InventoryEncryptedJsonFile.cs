using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Optional authenticated save encryption. The caller supplies the secret at runtime;
    /// no key or IV is embedded in the package or serialized into an asset.
    /// </summary>
    public static class InventoryEncryptedJsonFile
    {
        private static readonly byte[] Header = Encoding.ASCII.GetBytes("MIV3E1");

        public static void WriteAllText(string path, string json, string passphrase)
        {
            if (string.IsNullOrEmpty(passphrase)) throw new ArgumentException("A passphrase is required.", nameof(passphrase));
            AtomicJsonFile.WriteAllText(path, Convert.ToBase64String(Encrypt(Encoding.UTF8.GetBytes(json), passphrase)));
        }

        public static string ReadAllText(string path, string passphrase)
        {
            if (string.IsNullOrEmpty(passphrase)) throw new ArgumentException("A passphrase is required.", nameof(passphrase));
            byte[] payload = Convert.FromBase64String(File.ReadAllText(path));
            return Encoding.UTF8.GetString(Decrypt(payload, passphrase));
        }

        private static byte[] Encrypt(byte[] clear, string passphrase)
        {
            byte[] salt = RandomBytes(16);
            byte[] iv = RandomBytes(16);
            DeriveKeys(passphrase, salt, out byte[] encryptionKey, out byte[] authenticationKey);
            byte[] cipher;
            using (Aes aes = Aes.Create())
            {
                aes.Key = encryptionKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (ICryptoTransform encryptor = aes.CreateEncryptor()) cipher = encryptor.TransformFinalBlock(clear, 0, clear.Length);
            }

            byte[] unsigned = Combine(Header, salt, iv, cipher);
            using (var hmac = new HMACSHA256(authenticationKey))
            {
                return Combine(unsigned, hmac.ComputeHash(unsigned));
            }
        }

        private static byte[] Decrypt(byte[] payload, string passphrase)
        {
            if (payload == null || payload.Length < Header.Length + 16 + 16 + 32) throw new CryptographicException("Encrypted save is incomplete.");
            for (int i = 0; i < Header.Length; i++) if (payload[i] != Header[i]) throw new CryptographicException("Encrypted save header is invalid.");
            byte[] salt = Slice(payload, Header.Length, 16);
            byte[] iv = Slice(payload, Header.Length + 16, 16);
            int cipherLength = payload.Length - Header.Length - 16 - 16 - 32;
            byte[] cipher = Slice(payload, Header.Length + 32, cipherLength);
            byte[] signature = Slice(payload, payload.Length - 32, 32);
            byte[] unsigned = Slice(payload, 0, payload.Length - 32);
            DeriveKeys(passphrase, salt, out byte[] encryptionKey, out byte[] authenticationKey);
            using (var hmac = new HMACSHA256(authenticationKey))
            {
                if (!FixedTimeEquals(signature, hmac.ComputeHash(unsigned))) throw new CryptographicException("Encrypted save authentication failed.");
            }
            using (Aes aes = Aes.Create())
            {
                aes.Key = encryptionKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (ICryptoTransform decryptor = aes.CreateDecryptor()) return decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
            }
        }

        private static void DeriveKeys(string passphrase, byte[] salt, out byte[] encryption, out byte[] authentication)
        {
            using (var derive = new Rfc2898DeriveBytes(passphrase, salt, 100000, HashAlgorithmName.SHA256))
            {
                encryption = derive.GetBytes(32);
                authentication = derive.GetBytes(32);
            }
        }

        private static byte[] RandomBytes(int count)
        {
            var value = new byte[count];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(value);
            return value;
        }

        private static byte[] Combine(params byte[][] arrays)
        {
            int length = 0;
            foreach (byte[] array in arrays) length += array.Length;
            var result = new byte[length];
            int offset = 0;
            foreach (byte[] array in arrays)
            {
                Buffer.BlockCopy(array, 0, result, offset, array.Length);
                offset += array.Length;
            }
            return result;
        }

        private static byte[] Slice(byte[] source, int offset, int count)
        {
            var result = new byte[count];
            Buffer.BlockCopy(source, offset, result, 0, count);
            return result;
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int difference = 0;
            for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }
    }
}
