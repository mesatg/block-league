using System;
using System.Security.Cryptography;
using System.Text;

namespace BlockLeague.Core
{
    /// <summary>
    /// Encrypt-then-MAC envelope for the save: [format][IV 16][AES-256-CBC ciphertext][HMAC-SHA256 32].
    /// Keeps casual editing out (spec §6.4); the key ships with the app, so this is not a security boundary.
    /// </summary>
    public sealed class SaveCodec
    {
        private const byte Format = 1;
        private const int IvLength = 16;
        private const int MacLength = 32;
        private const int MinCipherLength = 16;

        private readonly byte[] _encKey;
        private readonly byte[] _macKey;

        public SaveCodec(byte[] key)
        {
            if (key == null || key.Length == 0) throw new ArgumentException("A key is required.", nameof(key));
            using (var kdf = new HMACSHA256(key))
            {
                _encKey = kdf.ComputeHash(Encoding.ASCII.GetBytes("enc"));
                _macKey = kdf.ComputeHash(Encoding.ASCII.GetBytes("mac"));
            }
        }

        public byte[] Encode(string json)
        {
            using (var aes = CreateAes())
            {
                aes.GenerateIV();
                byte[] plain = Encoding.UTF8.GetBytes(json);
                byte[] cipher;
                using (var encryptor = aes.CreateEncryptor()) cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);

                var data = new byte[1 + IvLength + cipher.Length + MacLength];
                data[0] = Format;
                Buffer.BlockCopy(aes.IV, 0, data, 1, IvLength);
                Buffer.BlockCopy(cipher, 0, data, 1 + IvLength, cipher.Length);
                byte[] mac = Mac(data, data.Length - MacLength);
                Buffer.BlockCopy(mac, 0, data, data.Length - MacLength, MacLength);
                return data;
            }
        }

        /// <summary>False for missing, short, unknown-format, tampered or undecryptable data. Never throws.</summary>
        public bool TryDecode(byte[] data, out string json)
        {
            json = null;
            if (data == null || data.Length < 1 + IvLength + MinCipherLength + MacLength || data[0] != Format) return false;

            byte[] expected = Mac(data, data.Length - MacLength);
            if (!FixedTimeEquals(expected, data, data.Length - MacLength)) return false;

            try
            {
                using (var aes = CreateAes())
                {
                    var iv = new byte[IvLength];
                    Buffer.BlockCopy(data, 1, iv, 0, IvLength);
                    aes.IV = iv;
                    int cipherLength = data.Length - 1 - IvLength - MacLength;
                    using (var decryptor = aes.CreateDecryptor())
                    {
                        byte[] plain = decryptor.TransformFinalBlock(data, 1 + IvLength, cipherLength);
                        json = Encoding.UTF8.GetString(plain);
                        return true;
                    }
                }
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        private Aes CreateAes()
        {
            var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = _encKey;
            return aes;
        }

        private byte[] Mac(byte[] data, int length)
        {
            using (var hmac = new HMACSHA256(_macKey)) return hmac.ComputeHash(data, 0, length);
        }

        private static bool FixedTimeEquals(byte[] expected, byte[] data, int offset)
        {
            int diff = 0;
            for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ data[offset + i];
            return diff == 0;
        }
    }

    public static class SaveKeys
    {
        /// <summary>Fixed app key (obfuscation only).</summary>
        public static byte[] Default => Encoding.ASCII.GetBytes("DreamNinja.BlockLeague.save.v1!!");
    }
}
