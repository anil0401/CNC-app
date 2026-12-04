using System;
using System.Security.Cryptography;
using System.Text;

namespace AnilAndonV2.Security
{
    public static class PasswordHelper
    {
        private const int SaltSizeBytes = 16;
        private const int HashSizeBytes = 32;
        private const int Pbkdf2Iterations = 100_000;
        private const string Pbkdf2Prefix = "PBKDF2";

        /// <summary>
        /// Hashes a password using PBKDF2 with HMAC-SHA256 and 100,000 iterations.
        /// Stored format: "PBKDF2:{iterations}:{saltBase64}:{hashBase64}"
        /// </summary>
        public static string HashPassword(string password)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));

            byte[] saltBytes = RandomNumberGenerator.GetBytes(SaltSizeBytes);
            byte[] hashBytes = Rfc2898DeriveBytes.Pbkdf2(
                password,
                saltBytes,
                Pbkdf2Iterations,
                HashAlgorithmName.SHA256,
                HashSizeBytes);

            string saltBase64 = Convert.ToBase64String(saltBytes);
            string hashBase64 = Convert.ToBase64String(hashBytes);

            return $"{Pbkdf2Prefix}:{Pbkdf2Iterations}:{saltBase64}:{hashBase64}";
        }

        /// <summary>
        /// Verifies a password against a stored hash using constant-time comparison.
        /// Supports both new PBKDF2 hashes and legacy SHA256 hashes for seamless migration.
        /// </summary>
        public static bool VerifyPassword(string password, string storedSaltAndHash)
        {
            if (string.IsNullOrEmpty(storedSaltAndHash) || password == null) return false;

            try
            {
                // New PBKDF2 format: "PBKDF2:{iterations}:{saltBase64}:{hashBase64}"
                if (storedSaltAndHash.StartsWith(Pbkdf2Prefix + ":", StringComparison.OrdinalIgnoreCase))
                {
                    string[] parts = storedSaltAndHash.Split(':');
                    if (parts.Length != 4) return false;

                    if (!int.TryParse(parts[1], out int iterations) || iterations <= 0) return false;
                    byte[] saltBytes = Convert.FromBase64String(parts[2]);
                    byte[] expectedHashBytes = Convert.FromBase64String(parts[3]);

                    byte[] actualHashBytes = Rfc2898DeriveBytes.Pbkdf2(
                        password,
                        saltBytes,
                        iterations,
                        HashAlgorithmName.SHA256,
                        expectedHashBytes.Length);

                    return CryptographicOperations.FixedTimeEquals(actualHashBytes, expectedHashBytes);
                }

                // Legacy format: "{saltBase64}:{hashBase64}" (SHA256)
                string[] legacyParts = storedSaltAndHash.Split(':');
                if (legacyParts.Length == 2)
                {
                    string salt = legacyParts[0];
                    byte[] expectedHashBytes = Convert.FromBase64String(legacyParts[1]);

                    using (var sha = SHA256.Create())
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(salt + password);
                        byte[] actualHashBytes = sha.ComputeHash(bytes);
                        return CryptographicOperations.FixedTimeEquals(actualHashBytes, expectedHashBytes);
                    }
                }
            }
            catch
            {
                // Any format/decoding exception rejects authentication safely
                return false;
            }

            return false;
        }
    }
}
