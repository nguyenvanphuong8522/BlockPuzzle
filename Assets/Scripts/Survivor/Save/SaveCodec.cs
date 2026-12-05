using System;
using System.Security.Cryptography;
using System.Text;

namespace Survivor
{
    // Turns the save JSON into text that cannot be read or edited by hand, and back.
    // Format: "PRS1:" + Base64( IV (16) | AES-256-CBC cipher | HMAC-SHA256 (32) of IV + cipher ).
    // A new random IV every save; the HMAC is checked before decrypting, so an edited or cut file is refused.
    // The key ships inside the game, so this stops casual editing only: currencies must be checked on a server
    // (UGS Economy / Cloud Code) to stop real cheaters.
    public static class SaveCodec
    {
        public const string Prefix = "PRS1:";

        const int IvSize = 16;
        const int MacSize = 32;

        static readonly byte[] EncKey;
        static readonly byte[] MacKey;

        static SaveCodec()
        {
            // Never change once released: older saves could not be read any more (add a "PRS2:" format instead).
            const string secret = "PalRush.Survivors/save/7f3c91e2a4d84b0c9e15";
            using var sha = SHA256.Create();
            EncKey = sha.ComputeHash(Encoding.UTF8.GetBytes(secret + "|enc"));
            MacKey = sha.ComputeHash(Encoding.UTF8.GetBytes(secret + "|mac"));
        }

        public static string Encode(string json)
        {
            using var aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = EncKey;
            aes.GenerateIV();

            var plain = Encoding.UTF8.GetBytes(json);
            byte[] cipher;
            using (var encryptor = aes.CreateEncryptor()) cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);

            var all = new byte[IvSize + cipher.Length + MacSize];
            Buffer.BlockCopy(aes.IV, 0, all, 0, IvSize);
            Buffer.BlockCopy(cipher, 0, all, IvSize, cipher.Length);
            using (var hmac = new HMACSHA256(MacKey))
            {
                var mac = hmac.ComputeHash(all, 0, IvSize + cipher.Length);
                Buffer.BlockCopy(mac, 0, all, IvSize + cipher.Length, MacSize);
            }
            return Prefix + Convert.ToBase64String(all);
        }

        // False = not this format, edited, cut or damaged.
        public static bool TryDecode(string text, out string json)
        {
            json = null;
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Prefix, StringComparison.Ordinal)) return false;
            try
            {
                var all = Convert.FromBase64String(text.Substring(Prefix.Length));
                var cipherLength = all.Length - IvSize - MacSize;
                if (cipherLength <= 0 || cipherLength % 16 != 0) return false;

                using (var hmac = new HMACSHA256(MacKey))
                {
                    var mac = hmac.ComputeHash(all, 0, IvSize + cipherLength);
                    var diff = 0;
                    for (var i = 0; i < MacSize; i++) diff |= mac[i] ^ all[IvSize + cipherLength + i];
                    if (diff != 0) return false;
                }

                using var aes = Aes.Create();
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = EncKey;
                var iv = new byte[IvSize];
                Buffer.BlockCopy(all, 0, iv, 0, IvSize);
                aes.IV = iv;
                using var decryptor = aes.CreateDecryptor();
                var plain = decryptor.TransformFinalBlock(all, IvSize, cipherLength);
                json = Encoding.UTF8.GetString(plain);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
