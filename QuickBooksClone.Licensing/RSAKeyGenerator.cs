using System;
using System.Security.Cryptography;

namespace QuickBooksClone.Licensing
{
    /// <summary>
    /// Generates RSA key pairs for license signing
    /// </summary>
    public static class RSAKeyGenerator
    {
        /// <summary>
        /// Generates a new RSA key pair (2048-bit)
        /// </summary>
        /// <returns>Tuple containing (PublicKey, PrivateKey)</returns>
        public static (string PublicKey, string PrivateKey) GenerateKeyPair()
        {
            using var rsa = RSA.Create(2048);

            string publicKey = rsa.ToXmlString(false);  // Public key only
            string privateKey = rsa.ToXmlString(true);   // Public + Private key

            return (publicKey, privateKey);
        }

        /// <summary>
        /// Generates keys and saves them to files
        /// </summary>
        public static void GenerateAndSaveKeys(string publicKeyPath, string privateKeyPath)
        {
            var (publicKey, privateKey) = GenerateKeyPair();

            File.WriteAllText(publicKeyPath, publicKey);
            File.WriteAllText(privateKeyPath, privateKey);

            Console.WriteLine($"Public key saved to: {publicKeyPath}");
            Console.WriteLine($"Private key saved to: {privateKeyPath}");
            Console.WriteLine("\nWARNING: Keep the private key SECRET! Only distribute the public key with your application.");
        }
    }
}
