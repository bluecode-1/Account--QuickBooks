using System;
using System.IO;

namespace QuickBooksClone.Licensing
{
    /// <summary>
    /// Command-line tool for generating RSA keys and licenses
    /// </summary>
    public class LicenseGeneratorTool
    {
        /// <summary>
        /// Interactive console interface for license generation
        /// </summary>
        public static void Run(string[] args)
        {
            Console.WriteLine("=== QuickBooks Clone - License Generator Tool ===\n");

            if (args.Length > 0 && args[0] == "--generate-keys")
            {
                GenerateKeys();
                return;
            }

            Console.WriteLine("1. Generate RSA Key Pair");
            Console.WriteLine("2. Generate Trial License");
            Console.WriteLine("3. Generate Professional License");
            Console.WriteLine("4. Generate Enterprise License");
            Console.WriteLine("5. Exit");
            Console.Write("\nSelect option: ");

            string? choice = Console.ReadLine();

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
                    return;
                default:
                    Console.WriteLine("Invalid option");
                    break;
            }
        }

        private static void GenerateKeys()
        {
            Console.WriteLine("\n=== Generate RSA Key Pair ===");
            Console.WriteLine("This will generate a new public/private key pair for license signing.");
            Console.WriteLine("\nWARNING: Keep the private key absolutely SECRET!");
            Console.WriteLine("Only the public key should be distributed with your application.\n");

            RSAKeyGenerator.GenerateAndSaveKeys("public.key", "private.key");

            Console.WriteLine("\nKeys generated successfully!");
            Console.WriteLine("- public.key: Distribute this with your application");
            Console.WriteLine("- private.key: KEEP THIS SECRET! Use only for generating licenses");
        }

        private static void GenerateLicense(LicenseType type)
        {
            Console.WriteLine($"\n=== Generate {type} License ===");

            if (!File.Exists("private.key"))
            {
                Console.WriteLine("ERROR: private.key not found. Please generate keys first (Option 1).");
                return;
            }

            Console.Write("Company Name: ");
            string? companyName = Console.ReadLine();

            Console.Write("Email: ");
            string? email = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(companyName) || string.IsNullOrWhiteSpace(email))
            {
                Console.WriteLine("ERROR: Company name and email are required.");
                return;
            }

            string privateKey = File.ReadAllText("private.key");
            var generator = new LicenseGenerator(privateKey);

            string license = type switch
            {
                LicenseType.Trial => generator.GenerateTrialLicense(companyName, email),
                LicenseType.Professional => generator.GenerateProfessionalLicense(companyName, email),
                LicenseType.Enterprise => generator.GenerateEnterpriseLicense(companyName, email),
                _ => throw new ArgumentException("Invalid license type")
            };

            string filename = $"license_{companyName.Replace(" ", "_")}_{type}.lic";
            File.WriteAllText(filename, license);

            Console.WriteLine($"\n✓ License generated successfully!");
            Console.WriteLine($"File: {filename}");
            Console.WriteLine($"\nLicense Key (send this to customer):");
            Console.WriteLine("=".PadRight(80, '='));
            Console.WriteLine(license);
            Console.WriteLine("=".PadRight(80, '='));
        }
    }
}
