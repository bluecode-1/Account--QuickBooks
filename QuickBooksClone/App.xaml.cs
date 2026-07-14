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
using System.Linq;
using System.Windows;

namespace QuickBooksClone
{
    public partial class App : Application
    {
        private readonly IHost _host;

        public App()
        {
            // U.S. formatting everywhere ($ currency, MM/DD/YYYY dates),
            // regardless of the Windows locale - this is a U.S. accounting app.
            var enUs = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            System.Threading.Thread.CurrentThread.CurrentCulture = enUs;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = enUs;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = enUs;
            FrameworkElement.LanguageProperty.OverrideMetadata(
                typeof(FrameworkElement),
                new FrameworkPropertyMetadata(
                    System.Windows.Markup.XmlLanguage.GetLanguage(enUs.IetfLanguageTag)));

            _host = Host.CreateDefaultBuilder()
                .ConfigureServices((context, services) =>
                {
                    // Database. A factory is registered for code that needs an
                    // isolated context (backups, background work), and ONE
                    // shared context is registered as an explicit singleton:
                    // this is a single-user desktop app where all data access
                    // happens on the UI thread, so one unit-of-work keeps
                    // tracked entities consistent across screens. (Previously
                    // the context was Scoped but resolved from the root scope,
                    // which made it an accidental singleton - now intentional.)
                    services.AddDbContextFactory<AccountingDbContext>(options =>
                        options.UseSqlite("Data Source=accounting.db"));
                    services.AddSingleton<AccountingDbContext>(sp =>
                        sp.GetRequiredService<IDbContextFactory<AccountingDbContext>>().CreateDbContext());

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

        /// <summary>The validated license for this session (null while unlicensed).</summary>
        public static LicenseInfo? CurrentLicense { get; private set; }

        protected override async void OnStartup(StartupEventArgs e)
        {
            // Apply a staged restore and take the daily auto-backup BEFORE any
            // database connection is opened.
            ApplyPendingRestore();
            AutoBackup();

            await _host.StartAsync();

            // Check license
            if (!CheckLicense())
            {
                Shutdown();
                return;
            }

            // Initialize database
            await InitializeDatabase();

            // First-run company setup wizard, then sign-in
            if (!await RunSetupIfNeededAsync())
            {
                Shutdown();
                return;
            }
            if (!await SignInAsync())
            {
                Shutdown();
                return;
            }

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

        /// <summary>Completes a restore staged from the Backup window (item is applied at startup while the file is unlocked).</summary>
        private static void ApplyPendingRestore()
        {
            try
            {
                if (!File.Exists(Views.BackupWindow.RestorePendingFile)) return;

                if (File.Exists(Views.BackupWindow.DatabaseFile))
                    File.Copy(Views.BackupWindow.DatabaseFile, "accounting_pre_restore.db", overwrite: true);

                File.Copy(Views.BackupWindow.RestorePendingFile, Views.BackupWindow.DatabaseFile, overwrite: true);
                File.Delete(Views.BackupWindow.RestorePendingFile);

                MessageBox.Show(
                    "The staged backup has been restored. The previous file was kept as accounting_pre_restore.db.",
                    "Restore Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Restore failed: {ex.Message}", "Restore",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>Keeps one automatic backup per day (last 7) - small businesses lose data constantly.</summary>
        private static void AutoBackup()
        {
            try
            {
                if (!File.Exists(Views.BackupWindow.DatabaseFile)) return;

                Directory.CreateDirectory("Backups");
                string target = Path.Combine("Backups", $"auto_{DateTime.Today:yyyyMMdd}.db");
                if (!File.Exists(target))
                    File.Copy(Views.BackupWindow.DatabaseFile, target);

                foreach (var old in Directory.GetFiles("Backups", "auto_*.db")
                             .OrderByDescending(f => f)
                             .Skip(7))
                {
                    File.Delete(old);
                }
            }
            catch
            {
                // Auto-backup must never block startup
            }
        }

        private bool _setupJustCompleted;

        private async Task<bool> RunSetupIfNeededAsync()
        {
            var context = _host.Services.GetRequiredService<AccountingDbContext>();
            var settings = await context.CompanySettings.FirstOrDefaultAsync();

            if (settings?.SetupCompleted == true)
                return true;

            var wizard = new SetupWizardWindow(context,
                _host.Services.GetRequiredService<PostingService>());
            bool completed = wizard.ShowDialog() == true;
            _setupJustCompleted = completed;
            return completed;
        }

        private async Task<bool> SignInAsync()
        {
            // The setup wizard signs in the admin it just created
            if (_setupJustCompleted) return true;

            var context = _host.Services.GetRequiredService<AccountingDbContext>();

            // No user accounts (legacy data): the Windows user runs as Admin
            bool anyUsers = await context.Users.AnyAsync(u => u.IsActive);
            if (!anyUsers) return true;

            var login = new LoginWindow(context);
            return login.ShowDialog() == true;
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
                CurrentLicense = result.LicenseInfo;

                if (!result.IsLicensed)
                {
                    // Show license activation window
                    var licenseWindow = new LicenseActivationWindow(licenseManager);
                    bool? activated = licenseWindow.ShowDialog();

                    if (activated != true)
                    {
                        return false;
                    }

                    CurrentLicense = licenseManager.GetLicenseInfo();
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
