using System;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QuickBooksClone.Licensing
{
    /// <summary>
    /// Validates licenses using RSA public key
    /// </summary>
    public class LicenseValidator
    {
        private readonly string _publicKey;

        public LicenseValidator(string publicKey)
        {
            _publicKey = publicKey ?? throw new ArgumentNullException(nameof(publicKey));
        }

        /// <summary>
        /// Validates a license and returns the license information
        /// </summary>
        public (bool IsValid, LicenseInfo? LicenseInfo, string ErrorMessage) ValidateLicense(string license)
        {
            try
            {
                // Decode base64 license
                byte[] licenseBytes = Convert.FromBase64String(license);
                string licenseJson = Encoding.UTF8.GetString(licenseBytes);

                // Parse license package
                var licensePackage = JObject.Parse(licenseJson);
                string dataBase64 = licensePackage["Data"]?.ToString() ?? string.Empty;
                string signatureBase64 = licensePackage["Signature"]?.ToString() ?? string.Empty;

                if (string.IsNullOrEmpty(dataBase64) || string.IsNullOrEmpty(signatureBase64))
                {
                    return (false, null, "Invalid license format");
                }

                byte[] data = Convert.FromBase64String(dataBase64);
                byte[] signature = Convert.FromBase64String(signatureBase64);

                // Verify signature
                if (!VerifySignature(data, signature))
                {
                    return (false, null, "License signature verification failed - license may be tampered");
                }

                // Parse license data
                string dataJson = Encoding.UTF8.GetString(data);
                var licenseData = JObject.Parse(dataJson);

                var licenseInfo = new LicenseInfo
                {
                    CompanyName = licenseData["CompanyName"]?.ToString() ?? string.Empty,
                    Email = licenseData["Email"]?.ToString() ?? string.Empty,
                    IssueDate = DateTime.Parse(licenseData["IssueDate"]?.ToString() ?? DateTime.MinValue.ToString()),
                    ExpirationDate = DateTime.Parse(licenseData["ExpirationDate"]?.ToString() ?? DateTime.MinValue.ToString()),
                    Type = Enum.Parse<LicenseType>(licenseData["Type"]?.ToString() ?? "Trial"),
                    MaxUsers = int.Parse(licenseData["MaxUsers"]?.ToString() ?? "1"),
                    ProductVersion = licenseData["ProductVersion"]?.ToString() ?? "1.0",
                    MachineId = Guid.Parse(licenseData["MachineId"]?.ToString() ?? Guid.Empty.ToString())
                };

                // Check if license is expired
                if (licenseInfo.IsExpired)
                {
                    return (false, licenseInfo, $"License expired on {licenseInfo.ExpirationDate:yyyy-MM-dd}");
                }

                // Check if dates are valid
                if (!licenseInfo.IsValid)
                {
                    return (false, licenseInfo, "Invalid license dates");
                }

                // Optional hardware lock: a non-empty MachineId must match this machine
                if (licenseInfo.MachineId != Guid.Empty &&
                    licenseInfo.MachineId != MachineIdProvider.GetMachineId())
                {
                    return (false, licenseInfo,
                        "This license is locked to a different machine. " +
                        $"This machine's ID is {MachineIdProvider.GetMachineIdDisplay()} - " +
                        "send it to your vendor to obtain a license for this computer.");
                }

                return (true, licenseInfo, "License is valid");
            }
            catch (Exception ex)
            {
                return (false, null, $"License validation error: {ex.Message}");
            }
        }

        private bool VerifySignature(byte[] data, byte[] signature)
        {
            try
            {
                using var rsa = RSA.Create();
                rsa.FromXmlString(_publicKey);

                return rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch
            {
                return false;
            }
        }
    }
}
