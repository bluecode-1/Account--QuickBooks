using System;
using System.IO;

namespace QuickBooksClone.Licensing
{
    /// <summary>
    /// Manages license operations for the application
    /// </summary>
    public class LicenseManager
    {
        private const string LICENSE_FILE = "license.lic";
        private readonly LicenseValidator _validator;

        public LicenseManager(string publicKey)
        {
            _validator = new LicenseValidator(publicKey);
        }

        /// <summary>
        /// Checks if the application is licensed
        /// </summary>
        public (bool IsLicensed, LicenseInfo? LicenseInfo, string Message) CheckLicense()
        {
            if (!File.Exists(LICENSE_FILE))
            {
                return (false, null, "No license file found. Please activate your license.");
            }

            try
            {
                string licenseContent = File.ReadAllText(LICENSE_FILE);
                var result = _validator.ValidateLicense(licenseContent);

                if (result.IsValid)
                {
                    return (true, result.LicenseInfo, $"Licensed to: {result.LicenseInfo?.CompanyName}");
                }
                else
                {
                    return (false, result.LicenseInfo, result.ErrorMessage);
                }
            }
            catch (Exception ex)
            {
                return (false, null, $"Error reading license: {ex.Message}");
            }
        }

        /// <summary>
        /// Activates the application with a license key
        /// </summary>
        public (bool Success, string Message) ActivateLicense(string licenseKey)
        {
            var result = _validator.ValidateLicense(licenseKey);

            if (!result.IsValid)
            {
                return (false, result.ErrorMessage);
            }

            try
            {
                // Save license to file
                File.WriteAllText(LICENSE_FILE, licenseKey);
                return (true, $"License activated successfully for {result.LicenseInfo?.CompanyName}");
            }
            catch (Exception ex)
            {
                return (false, $"Failed to save license: {ex.Message}");
            }
        }

        /// <summary>
        /// Deactivates the current license
        /// </summary>
        public void DeactivateLicense()
        {
            if (File.Exists(LICENSE_FILE))
            {
                File.Delete(LICENSE_FILE);
            }
        }

        /// <summary>
        /// Gets the current license information
        /// </summary>
        public LicenseInfo? GetLicenseInfo()
        {
            var result = CheckLicense();
            return result.LicenseInfo;
        }
    }
}
