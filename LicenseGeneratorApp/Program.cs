using QuickBooksClone.Licensing;

namespace LicenseGeneratorApp
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=".PadRight(80, '='));
            Console.WriteLine("QuickBooks Clone - License Generator Tool");
            Console.WriteLine("=".PadRight(80, '='));
            Console.WriteLine();

            while (true)
            {
                Console.WriteLine("\nMain Menu:");
                Console.WriteLine("1. Generate RSA Key Pair");
                Console.WriteLine("2. Generate Trial License (30 days)");
                Console.WriteLine("3. Generate Professional License (1 year)");
                Console.WriteLine("4. Generate Enterprise License (1 year, unlimited users)");
                Console.WriteLine("5. Exit");
                Console.Write("\nSelect option: ");

                string? choice = Console.ReadLine();

                try
                {
                    switch (choice)
                    {
                        case "1":
                            GenerateKeys();
                            break;
                        case "2":
                            GenerateLicense(LicenseType.Trial);
                            break;
                        case "3":
                            GenerateLicense(LicenseType.Professional);
                            break;
                        case "4":
                            GenerateLicense(LicenseType.Enterprise);
                            break;
                        case "5":
                            Console.WriteLine("\nGoodbye!");
                            return;
                        default:
                            Console.WriteLine("\nInvalid option. Please try again.");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"\nError: {ex.Message}");
                }

                Console.WriteLine("\nPress any key to continue...");
                Console.ReadKey();
                Console.Clear();
            }
        }

        static void GenerateKeys()
        {
            Console.WriteLine("\n" + "=".PadRight(80, '='));
            Console.WriteLine("Generate RSA Key Pair");
            Console.WriteLine("=".PadRight(80, '='));
            Console.WriteLine("\nThis will generate a new public/private key pair for license signing.");
            Console.WriteLine("\nWARNING: Keep the private key absolutely SECRET!");
            Console.WriteLine("Only the public key should be distributed with your application.");
            Console.Write("\nContinue? (yes/no): ");

            if (Console.ReadLine()?.ToLower() != "yes")
            {
                Console.WriteLine("Operation cancelled.");
                return;
            }

            Console.Write("\nPublic key filename (default: public.key): ");
            string publicKeyFile = Console.ReadLine() ?? "public.key";
            if (string.IsNullOrWhiteSpace(publicKeyFile))
                publicKeyFile = "public.key";

            Console.Write("Private key filename (default: private.key): ");
            string privateKeyFile = Console.ReadLine() ?? "private.key";
            if (string.IsNullOrWhiteSpace(privateKeyFile))
                privateKeyFile = "private.key";

            RSAKeyGenerator.GenerateAndSaveKeys(publicKeyFile, privateKeyFile);

            Console.WriteLine("\n✓ Keys generated successfully!");
            Console.WriteLine($"\nPublic key:  {Path.GetFullPath(publicKeyFile)}");
            Console.WriteLine($"Private key: {Path.GetFullPath(privateKeyFile)}");
            Console.WriteLine("\nIMPORTANT:");
            Console.WriteLine("- Store the private key in a SECURE location");
            Console.WriteLine("- NEVER share or distribute the private key");
            Console.WriteLine("- Include the public key in your application");
        }

        static void GenerateLicense(LicenseType type)
        {
            Console.WriteLine("\n" + "=".PadRight(80, '='));
            Console.WriteLine($"Generate {type} License");
            Console.WriteLine("=".PadRight(80, '='));

            string privateKeyFile = "private.key";
            if (!File.Exists(privateKeyFile))
            {
                Console.Write("\nPrivate key file path: ");
                privateKeyFile = Console.ReadLine() ?? "";
                if (!File.Exists(privateKeyFile))
                {
                    Console.WriteLine("\nERROR: Private key file not found.");
                    Console.WriteLine("Please generate keys first (Option 1).");
                    return;
                }
            }

            Console.Write("\nCompany Name: ");
            string? companyName = Console.ReadLine();

            Console.Write("Email Address: ");
            string? email = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(companyName) || string.IsNullOrWhiteSpace(email))
            {
                Console.WriteLine("\nERROR: Company name and email are required.");
                return;
            }

            int maxUsers = 1;
            if (type == LicenseType.Professional)
            {
                Console.Write("Max Users (default: 5): ");
                string? maxUsersInput = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(maxUsersInput))
                {
                    if (!int.TryParse(maxUsersInput, out maxUsers) || maxUsers < 1)
                    {
                        Console.WriteLine("Invalid number. Using default: 5");
                        maxUsers = 5;
                    }
                }
                else
                {
                    maxUsers = 5;
                }
            }

            Console.Write("Machine ID to lock license to (blank = any machine): ");
            string? machineIdInput = Console.ReadLine();
            Guid machineId = Guid.Empty;
            if (!string.IsNullOrWhiteSpace(machineIdInput) && !Guid.TryParse(machineIdInput.Trim(), out machineId))
            {
                Console.WriteLine("Invalid machine ID format. Generating an unlocked license instead.");
                machineId = Guid.Empty;
            }

            string privateKey = File.ReadAllText(privateKeyFile);
            var generator = new LicenseGenerator(privateKey);

            string license = type switch
            {
                LicenseType.Trial => generator.GenerateTrialLicense(companyName, email, machineId),
                LicenseType.Professional => generator.GenerateProfessionalLicense(companyName, email, maxUsers, machineId),
                LicenseType.Enterprise => generator.GenerateEnterpriseLicense(companyName, email, machineId),
                _ => throw new ArgumentException("Invalid license type")
            };

            // Save to file
            string safeCompanyName = string.Join("_", companyName.Split(Path.GetInvalidFileNameChars()));
            string filename = $"license_{safeCompanyName}_{type}_{DateTime.Now:yyyyMMdd}.lic";
            File.WriteAllText(filename, license);

            Console.WriteLine("\n" + "=".PadRight(80, '='));
            Console.WriteLine("✓ License Generated Successfully!");
            Console.WriteLine("=".PadRight(80, '='));
            Console.WriteLine($"\nLicense Details:");
            Console.WriteLine($"  Company:  {companyName}");
            Console.WriteLine($"  Email:    {email}");
            Console.WriteLine($"  Type:     {type}");
            if (type == LicenseType.Professional)
                Console.WriteLine($"  Max Users: {maxUsers}");
            else if (type == LicenseType.Enterprise)
                Console.WriteLine($"  Max Users: Unlimited");
            else
                Console.WriteLine($"  Duration: 30 days");

            Console.WriteLine($"\nLicense saved to: {Path.GetFullPath(filename)}");

            Console.WriteLine("\nLicense Key (send this to customer):");
            Console.WriteLine("=".PadRight(80, '='));

            // Display license in chunks for readability
            int chunkSize = 80;
            for (int i = 0; i < license.Length; i += chunkSize)
            {
                int length = Math.Min(chunkSize, license.Length - i);
                Console.WriteLine(license.Substring(i, length));
            }

            Console.WriteLine("=".PadRight(80, '='));

            Console.WriteLine("\nInstructions for customer:");
            Console.WriteLine("1. Copy the entire license key above");
            Console.WriteLine("2. Launch QuickBooks Clone application");
            Console.WriteLine("3. When prompted for license, paste the key");
            Console.WriteLine("4. Click 'Activate'");
        }
    }
}
