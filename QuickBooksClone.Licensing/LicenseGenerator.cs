using System;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace QuickBooksClone.Licensing
{
    /// <summary>
    /// Generates signed licenses using RSA private key
    /// </summary>
    public class LicenseGenerator
    {
        private readonly string _privateKey;

        public LicenseGenerator(string privateKey)
        {
            _privateKey = privateKey ?? throw new ArgumentNullException(nameof(privateKey));
        }

        /// <summary>
        /// Generates a signed license
        /// </summary>
        public string GenerateLicense(LicenseInfo licenseInfo)
        {
            // Create license data
            var licenseData = new
            {
                licenseInfo.CompanyName,
                licenseInfo.Email,
                IssueDate = licenseInfo.IssueDate.ToString("O"),
                ExpirationDate = licenseInfo.ExpirationDate.ToString("O"),
                Type = licenseInfo.Type.ToString(),
                licenseInfo.MaxUsers,
                licenseInfo.ProductVersion,
                MachineId = licenseInfo.MachineId.ToString()
            };

            // Serialize to JSON
            string jsonData = JsonConvert.SerializeObject(licenseData);
            byte[] dataBytes = Encoding.UTF8.GetBytes(jsonData);

            // Sign the data with private key
            byte[] signature = SignData(dataBytes);

            // Create final license package
            var licensePackage = new
            {
                Data = Convert.ToBase64String(dataBytes),
                Signature = Convert.ToBase64String(signature)
            };

            string license = JsonConvert.SerializeObject(licensePackage);
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(license));
        }

        private byte[] SignData(byte[] data)
        {
            using var rsa = RSA.Create();
            rsa.FromXmlString(_privateKey);

            return rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }

        /// <summary>
        /// Creates a trial license (30 days).
        /// Pass a machineId to lock the license to one computer; Guid.Empty (default) = any machine.
        /// </summary>
        public string GenerateTrialLicense(string companyName, string email, Guid machineId = default)
        {
            var licenseInfo = new LicenseInfo
            {
                CompanyName = companyName,
                Email = email,
                IssueDate = DateTime.Now,
                ExpirationDate = DateTime.Now.AddDays(30),
                Type = LicenseType.Trial,
                MaxUsers = 1,
                ProductVersion = "1.0",
                MachineId = machineId
            };

            return GenerateLicense(licenseInfo);
        }

        /// <summary>
        /// Creates a professional license (1 year).
        /// Pass a machineId to lock the license to one computer; Guid.Empty (default) = any machine.
        /// </summary>
        public string GenerateProfessionalLicense(string companyName, string email, int maxUsers = 5, Guid machineId = default)
        {
            var licenseInfo = new LicenseInfo
            {
                CompanyName = companyName,
                Email = email,
                IssueDate = DateTime.Now,
                ExpirationDate = DateTime.Now.AddYears(1),
                Type = LicenseType.Professional,
                MaxUsers = maxUsers,
                ProductVersion = "1.0",
                MachineId = machineId
            };

            return GenerateLicense(licenseInfo);
        }

        /// <summary>
        /// Creates an enterprise license (unlimited users, 1 year).
        /// Pass a machineId to lock the license to one computer; Guid.Empty (default) = any machine.
        /// </summary>
        public string GenerateEnterpriseLicense(string companyName, string email, Guid machineId = default)
        {
            var licenseInfo = new LicenseInfo
            {
                CompanyName = companyName,
                Email = email,
                IssueDate = DateTime.Now,
                ExpirationDate = DateTime.Now.AddYears(1),
                Type = LicenseType.Enterprise,
                MaxUsers = -1, // Unlimited
                ProductVersion = "1.0",
                MachineId = machineId
            };

            return GenerateLicense(licenseInfo);
        }
    }
}
