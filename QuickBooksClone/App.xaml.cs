using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QuickBooksClone.Data;
using QuickBooksClone.Data.Repositories;
using QuickBooksClone.Data.Services;
using QuickBooksClone.Licensing;
using QuickBooksClone.ViewModels;
using QuickBooksClone.Views;
using System.IO;
using System.Windows;

namespace QuickBooksClone
{
    public partial class App : Application
    {
        private readonly IHost _host;

        public App()
        {
            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((context, services) =>
                {
                    // Database
                    services.AddDbContext<AccountingDbContext>(options =>
                        options.UseSqlite("Data Source=accounting.db"));

                    // Repositories
                    services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

                    // Posting engine, reports, banking, and recurring
                    services.AddScoped<PostingService>();
                    services.AddScoped<ReportingService>();
                    services.AddScoped<BankingService>();
                    services.AddScoped<RecurringService>();

                    // ViewModels
                    services.AddTransient<MainViewModel>();
                    services.AddTransient<DashboardViewModel>();
                    services.AddTransient<CustomersViewModel>();
                    services.AddTransient<VendorsViewModel>();
                    services.AddTransient<InvoicesViewModel>();
                    services.AddTransient<BillsViewModel>();
                    services.AddTransient<AccountsViewModel>();
                    services.AddTransient<JournalEntriesViewModel>();
                    services.AddTransient<TaxRatesViewModel>();
                    services.AddTransient<BankingViewModel>();
                    services.AddTransient<ItemsViewModel>();
                    services.AddTransient<EstimatesViewModel>();
                    services.AddTransient<RecurringViewModel>();
                    services.AddTransient<ReportsViewModel>();

                    // Views
                    services.AddTransient<MainWindow>();
                })
                .Build();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            await _host.StartAsync();

            // Check license
            if (!CheckLicense())
            {
                Shutdown();
                return;
            }

            // Initialize database
            await InitializeDatabase();

            // Create drafts for any recurring transactions that came due
            await ProcessRecurringTransactions();

            // Show main window
            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            mainWindow.DataContext = _host.Services.GetRequiredService<MainViewModel>();
            MainWindow = mainWindow;
            mainWindow.Show();

            // Now that the main window exists, let closing it end the application
            ShutdownMode = ShutdownMode.OnMainWindowClose;

            base.OnStartup(e);
        }

        private bool CheckLicense()
        {
            try
            {
                // Load public key (embedded or from file)
                string publicKey = LoadPublicKey();

                if (string.IsNullOrEmpty(publicKey))
                {
                    MessageBox.Show(
                        "License system configuration error. Please contact support.",
                        "License Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return false;
                }

                var licenseManager = new LicenseManager(publicKey);
                var result = licenseManager.CheckLicense();

                if (!result.IsLicensed)
                {
                    // Show license activation window
                    var licenseWindow = new LicenseActivationWindow(licenseManager);
                    bool? activated = licenseWindow.ShowDialog();

                    if (activated != true)
                    {
                        return false;
                    }
                }
                else
                {
                    // Show license info
                    var info = result.LicenseInfo;
                    if (info != null)
                    {
                        int daysRemaining = (info.ExpirationDate - DateTime.Now).Days;
                        if (daysRemaining <= 30)
                        {
                            MessageBox.Show(
                                $"Your license will expire in {daysRemaining} days.\n" +
                                $"Company: {info.CompanyName}\n" +
                                $"License Type: {info.Type}\n" +
                                $"Expiration Date: {info.ExpirationDate:yyyy-MM-dd}",
                                "License Expiring Soon",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"License validation error: {ex.Message}",
                    "License Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
        }

        private string LoadPublicKey()
        {
            // Try to load from file first
            string keyFilePath = "public.key";
            if (File.Exists(keyFilePath))
            {
                return File.ReadAllText(keyFilePath);
            }

            // Fallback to embedded key (you would replace this with your actual public key)
            return @"<RSAKeyValue><Modulus>xYz...</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        }

        private async Task InitializeDatabase()
        {
            using var scope = _host.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AccountingDbContext>();

            // Create the database with the full model on first run.
            // (Do not call MigrateAsync here - with no migrations defined it would
            // create an empty database and EnsureCreated would then skip table creation.)
            await context.Database.EnsureCreatedAsync();
        }

        private async Task ProcessRecurringTransactions()
        {
            try
            {
                using var scope = _host.Services.CreateScope();
                var recurringService = scope.ServiceProvider.GetRequiredService<RecurringService>();
                int created = await recurringService.ProcessDueTemplatesAsync();

                if (created > 0)
                {
                    MessageBox.Show(
                        $"{created} recurring draft document(s) were created and are ready for review " +
                        "on the Invoices/Bills screens.",
                        "Recurring Transactions",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch
            {
                // Recurring processing must never block application startup
            }
        }

        protected override async void OnExit(ExitEventArgs e)
        {
            using (_host)
            {
                await _host.StopAsync();
            }

            base.OnExit(e);
        }
    }
}
