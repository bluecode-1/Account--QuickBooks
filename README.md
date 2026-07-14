# QuickBooks Clone - Accounting Management System

A comprehensive desktop accounting management application similar to QuickBooks, built with .NET 8, WPF, C#, and featuring an RSA-based licensing system.

## Features

### Core Accounting Features
- **Dashboard** - Overview of financial metrics and key performance indicators
- **Customer Management** - Track customers, contact information, and balances
- **Vendor Management** - Manage vendors and supplier information
- **Invoicing** - Full invoice editor with line items, income account selection, draft/post workflow
- **Bill Management** - Full bill editor with line items, expense account selection, draft/post workflow
- **Chart of Accounts** - Complete accounting system with Assets, Liabilities, Equity, Revenue, and Expenses
- **Journal Entries** - Manual double-entry bookkeeping with debit/credit editor and balance validation
- **Financial Reports** - Full CPA-ready report suite, all date-range filtered and exportable:
  - Profit & Loss (cash or accrual basis)
  - P&L by Period (monthly / quarterly / this-year-vs-last-year columns)
  - Balance Sheet (as of any date, with unclosed net income keeping it balanced)
  - Statement of Cash Flows (Operating / Investing / Financing)
  - Trial Balance (as of any date, debits = credits)
  - General Ledger (every transaction by account with running balances)
  - A/R Aging and A/P Aging (Current / 1-30 / 31-60 / 61-90 / 90+ buckets)
  - Sales Tax Liability by jurisdiction and 1099 Summary
- **Export** - Every report exports to CSV (opens in Excel) or prints; choose the "Microsoft Print to PDF" printer to save a PDF

### Application Quality & Security
- **First-run setup wizard** - Company name, EIN, address, fiscal year, industry-based chart of accounts add-ons (Services, Retail, Construction, Restaurant), and the admin account
- **Multi-user with roles** - Sign-in screen, salted-hash passwords, and three roles: Sales (customers/estimates/invoices), Accountant (everything but users), Admin (everything). Active user count is enforced against the license's MaxUsers seats
- **Audit log** - Every add/change/delete is recorded automatically with user, timestamp, record type, and changed fields; searchable viewer under Company
- **Backup & restore** - Automatic daily backup on startup (last 7 kept), one-click consistent manual backup (SQLite VACUUM INTO), and staged restore applied at next launch with a pre-restore safety copy
- **Search everywhere** - Filter customers, vendors, invoices, bills, and journal entries by name, number, status, exact amount, or date
- **Hardware-locked licensing (optional)** - Licenses may be bound to a machine ID (shown on the activation screen); unlocked licenses work anywhere
- **U.S. formatting guaranteed** - $ currency and MM/DD/YYYY dates regardless of the Windows locale
- **Safety rails** - Confirmation dialogs on every delete, duplicate document-number prevention, activity guards (records in use can't be deleted), and async operations that surface errors instead of crashing

### Business Operations
- **Products & Services (Items)** - Reusable items with default description, price, income account, and taxability; picking an item on an invoice or estimate line fills everything in
- **Estimates/Quotes** - Full estimate editor; mark Accepted/Rejected and convert accepted estimates to draft invoices with one click
- **Recurring Transactions** - Turn any invoice or bill into a weekly/monthly/quarterly/yearly schedule; due occurrences are cloned as drafts automatically at startup (or on demand) for review
- **Invoice Printing & Email** - Professional invoice layout with your company logo and address; print or save to PDF, and compose the customer email in your default mail client
- **Customer Statements** - Balance-forward statements for any date range with opening balance, charges, payments, running balance - printable and exportable
- **Payment Terms Enforcement** - Due dates auto-calculate from the customer's/vendor's terms (Net 15/30/60/90, Due on Receipt)
- **Class/Location Tracking** - Tag invoices and bills by department or location; segmented **P&L by Class** report shows one column per tag
- **Memorized Reports** - Save any report configuration (tab, date range, basis, options) by name and reload it with one click

### Banking & Money Management
- **Undeposited Funds** - Customer payments default into the 1050 Undeposited Funds holding account (QuickBooks-style), then get grouped into bank deposits
- **Make Deposit** - Select held payments, pick the bank account, and record one deposit that matches how the bank statement will show it (Dr Bank / Cr Undeposited Funds)
- **Bank Reconciliation** - Check off transactions against the bank statement; the difference must reach $0.00 before finishing; cleared status is tracked per ledger line
- **Bank Feed Import** - Import OFX/QFX/CSV files; transactions auto-match against uncleared ledger lines (same amount, ±7 days) and matched lines are cleared; unmatched ones can be categorized and posted on the spot
- **Transfer Funds** - Simple account-to-account transfer entry
- **Check Printing** - Print vendor payment checks on U.S. check stock: voucher format (check + 2 stubs listing bills paid) or 3-per-page, with amount-in-words and automatic check numbering

### Double-Entry Accounting Engine
Every transaction automatically posts to the general ledger:

| Transaction | Journal Entry |
|---|---|
| Post Invoice | Dr Accounts Receivable / Cr Income account(s) per line / Cr Sales Tax Payable |
| Post Bill | Dr Expense account(s) per line + Dr Taxes & Licenses / Cr Accounts Payable |
| Receive Payment | Dr Deposit-to account / Cr Accounts Receivable |
| Pay Bills | Dr Accounts Payable / Cr Payment account |
| Void | Reversing entry (originals are never deleted - full audit trail) |
| Close Books | Income/expense accounts zeroed into Retained Earnings, period locked |

### U.S. Tax & Compliance
- **Sales tax by jurisdiction** - Define state/county/city/district tax rates, combine them into tax groups (e.g. "Los Angeles, CA 9.5%"), assign each rate to its tax agency (a vendor), and mark invoice lines taxable or non-taxable
- **Sales Tax Liability report** - Taxable sales and tax collected per jurisdiction with the agency to remit to
- **1099 vendor tracking** - Flag independent contractors as 1099 vendors (NEC/MISC), and get a calendar-year 1099 summary of payments with the $600 filing threshold indicated
- **W-9 tracking** - Mark whether a signed W-9 is on file per vendor; save-time reminder lists 1099 vendors missing one
- **EIN/SSN handling** - Company EIN in settings, vendor tax IDs auto-formatted (EIN XX-XXXXXXX, SSN XXX-XX-XXXX)
- **Fiscal year setting** - Choose the fiscal year start month; report date ranges default to the current fiscal year
- **Cash vs. accrual basis P&L** - Toggle the Profit & Loss between accrual (when invoices/bills post) and cash (when payments actually move)

- **Draft → Post workflow** - Invoices, bills, and journal entries start as editable drafts; posting them writes to the ledger and makes them immutable
- **Receive Payments** - Apply one customer payment across multiple invoices, with partial payment support and auto-apply
- **Pay Bills** - Select open bills across vendors, choose the payment account; one payment is recorded per vendor
- **Void, never delete** - Posted transactions are voided with reversing entries, preserving the audit trail
- **Closing the books** - Period-end close rolls net income into Retained Earnings and locks the closed period against changes
- **Ledger-derived balances** - Account balances are always recalculated from posted journal entry lines, never stored ad hoc

### Technical Features
- **Modern WPF UI** - Clean, intuitive user interface with MVVM architecture
- **SQLite Database** - Lightweight, file-based database with Entity Framework Core
- **RSA Licensing System** - Secure license validation using digital signatures
- **Multi-tier Architecture** - Separated concerns: Core, Data, Licensing, and UI layers

## Project Structure

```
QuickBooksClone/
├── QuickBooksClone/                  # Main WPF Application
│   ├── Views/                        # XAML views
│   ├── ViewModels/                   # MVVM ViewModels
│   ├── Styles/                       # UI styles and themes
│   └── App.xaml                      # Application entry point
├── QuickBooksClone.Core/             # Domain models and business logic
│   └── Models/                       # Entity models
├── QuickBooksClone.Data/             # Data access layer
│   ├── AccountingDbContext.cs        # EF Core DbContext
│   └── Repositories/                 # Repository pattern implementations
├── QuickBooksClone.Licensing/        # RSA licensing system
│   ├── LicenseGenerator.cs           # Generate signed licenses
│   ├── LicenseValidator.cs           # Validate licenses
│   └── LicenseManager.cs             # License management
└── LicenseGeneratorApp/              # Console tool for generating licenses
    └── Program.cs                    # License generation CLI
```

## Prerequisites

- Windows 10/11
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 (Community, Professional, or Enterprise)
- Visual Studio Workloads:
  - .NET desktop development
  - Data storage and processing (optional)

## Getting Started

### 1. Clone the Repository

```bash
git clone <repository-url>
cd Account--QuickBooks
```

### 2. Open in Visual Studio 2022

1. Open `QuickBooksClone.sln` in Visual Studio 2022
2. Wait for NuGet packages to restore automatically
3. Build the solution (Ctrl+Shift+B)

### 3. Generate RSA License Keys

Before running the application, you need to generate RSA key pairs for license signing:

**Option A: Using the License Generator Console App**

```bash
cd LicenseGeneratorApp
dotnet run
# Select option 1: Generate RSA Key Pair
# Follow the prompts
```

**Option B: Using Code**

Create a simple console app or add this to Program.cs temporarily:

```csharp
using QuickBooksClone.Licensing;
RSAKeyGenerator.GenerateAndSaveKeys("public.key", "private.key");
```

This will create:
- `public.key` - Distribute with your application (embed in the app)
- `private.key` - **KEEP SECRET!** Only use for generating licenses

### 4. Configure the Application

1. Copy `public.key` to the `QuickBooksClone` project directory
2. Update `App.xaml.cs` to load your public key:
   - The `LoadPublicKey()` method currently uses a placeholder
   - Replace it with your actual public key or load from the `public.key` file

### 5. Generate a License

**Using the License Generator Tool:**

```bash
cd LicenseGeneratorApp
dotnet run
```

Select:
- **Option 2**: Trial License (30 days)
- **Option 3**: Professional License (1 year, customizable users)
- **Option 4**: Enterprise License (1 year, unlimited users)

Enter the required information (company name, email) and save the generated license key.

### 6. Run the Application

1. Set `QuickBooksClone` as the startup project
2. Press F5 to run
3. When prompted, enter the license key you generated
4. Click "Activate"

The application will:
- Validate the license using RSA signature verification
- Create the SQLite database (`accounting.db`)
- Seed initial Chart of Accounts
- Display the main dashboard

## Usage Guide

### Dashboard
The dashboard provides an overview of your business metrics:
- Total customers and vendors
- Number of invoices
- Total revenue and expenses
- Net income
- Accounts receivable and payable

### Customer Management
1. Navigate to **Customers** from the left menu
2. Click **Add Customer** to create a new customer
3. Edit customer details directly in the grid
4. Use **Delete** to remove selected customer

### Creating Invoices
1. Navigate to **Invoices** and click **New Invoice**
2. Select a customer, set dates and tax rate
3. Add line items with descriptions, quantities, prices, and income accounts
4. Click **Save Draft** to keep editing later, or **Save & Post** to post to the general ledger
5. Posted invoices are immutable - use **Void** to reverse one

### Receiving Payments
1. Navigate to **Invoices** and click **Receive Payment**
2. Select the customer - their open invoices are listed
3. Enter the amount received and click **Auto Apply**, or type amounts per invoice
4. Choose the deposit account and click **Save Payment** - the ledger entry posts automatically

### Entering and Paying Bills
1. Navigate to **Bills**, click **New Bill**, choose a vendor and expense accounts, then **Save & Post**
2. Click **Pay Bills**, tick the bills to pay, choose the payment account, and click **Pay Selected Bills**
3. One payment (one check) is recorded per vendor

### Journal Entries
1. Navigate to **Journal Entries** and click **New Entry**
2. Add lines with account, debit or credit amounts - the balance indicator shows when debits equal credits
3. **Post** only succeeds when the entry balances

### Closing the Books
1. Navigate to **Journal Entries** and click **Close the Books...**
2. Pick the closing date and review the net income preview
3. Confirming posts a closing entry (income/expenses → Retained Earnings) and locks the period:
   nothing dated on or before the closing date can be added, posted, or voided afterward

### Chart of Accounts
The system comes pre-configured with standard accounts:

**Assets (1000-1999)**
- 1000: Cash
- 1200: Accounts Receivable
- 1500: Inventory
- 1700: Equipment

**Liabilities (2000-2999)**
- 2000: Accounts Payable
- 2100: Sales Tax Payable
- 2500: Long-term Loan

**Equity (3000-3999)**
- 3000: Owner's Equity
- 3900: Retained Earnings

**Revenue (4000-4999)**
- 4000: Sales Revenue
- 4100: Service Revenue

**Expenses (5000-6999)**
- 5000: Cost of Goods Sold
- 6000: Rent Expense
- 6100: Utilities Expense
- 6200: Salary Expense

### Financial Reports
Access comprehensive reports:
- **Balance Sheet**: Assets, Liabilities, and Equity
- **Profit & Loss Statement**: Revenue and Expenses

## RSA Licensing System

### How It Works

The application uses RSA (2048-bit) digital signatures for license validation:

1. **Key Generation**: Generate a public/private key pair
2. **License Creation**: Sign license data with the private key
3. **License Distribution**: Send the signed license to customers
4. **Validation**: Application verifies the signature using the public key

### License Types

**Trial License**
- Duration: 30 days
- Max Users: 1
- Full feature access

**Professional License**
- Duration: 1 year
- Max Users: Configurable (default 5)
- Full feature access

**Enterprise License**
- Duration: 1 year
- Max Users: Unlimited
- Full feature access

### Security Best Practices

1. **NEVER share or commit the private key** to version control
2. Store the private key in a secure location (encrypted storage, HSM, etc.)
3. Only use the private key on secure, trusted machines
4. Distribute only the public key with your application
5. Consider embedding the public key as a resource in your application
6. Implement additional machine-specific validation if needed

### License Format

Licenses are Base64-encoded JSON containing:
- Company name and email
- Issue and expiration dates
- License type and user limits
- Product version
- RSA digital signature

The signature ensures the license cannot be tampered with or forged.

## Database

The application uses SQLite with Entity Framework Core:
- **Database File**: `accounting.db` (created in the application directory)
- **Migrations**: Automatic on first run
- **Seed Data**: Pre-populated Chart of Accounts

### Database Schema

- **Accounts**: Chart of accounts
- **Customers**: Customer information
- **Vendors**: Vendor/supplier information
- **Invoices** & **InvoiceLines**: Customer invoices
- **Bills** & **BillLines**: Vendor bills
- **Payments**: Payment records
- **JournalEntries** & **JournalEntryLines**: Manual journal entries

## Architecture

### MVVM Pattern
- **Models**: Business entities in QuickBooksClone.Core
- **ViewModels**: Presentation logic in QuickBooksClone/ViewModels
- **Views**: XAML user interfaces in QuickBooksClone/Views

### Dependency Injection
The application uses Microsoft.Extensions.DependencyInjection:
- DbContext lifecycle management
- Repository pattern
- ViewModel creation

### Repository Pattern
Generic repository implementation for data access:
```csharp
public interface IRepository<T>
{
    Task<T?> GetByIdAsync(int id);
    Task<IEnumerable<T>> GetAllAsync();
    Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate);
    Task<T> AddAsync(T entity);
    Task UpdateAsync(T entity);
    Task DeleteAsync(T entity);
}
```

## Building for Production

### 1. Embed the Public Key

Modify `App.xaml.cs` to embed your public key:

```csharp
private string LoadPublicKey()
{
    // Return your actual public key
    return @"<RSAKeyValue><Modulus>YOUR_PUBLIC_KEY_HERE...</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
}
```

### 2. Build Release Version

```bash
dotnet build -c Release
```

### 3. Publish the Application

```bash
dotnet publish -c Release -r win-x64 --self-contained true
```

This creates a self-contained deployment in:
`QuickBooksClone/bin/Release/net8.0-windows/win-x64/publish/`

### 4. Create an Installer (Optional)

Consider using:
- WiX Toolset
- Inno Setup
- Advanced Installer
- ClickOnce deployment

## Development

### Adding New Features

1. **Add Model**: Create entity in `QuickBooksClone.Core/Models`
2. **Update DbContext**: Add DbSet in `AccountingDbContext.cs`
3. **Create ViewModel**: Add ViewModel in `QuickBooksClone/ViewModels`
4. **Design View**: Create XAML in `QuickBooksClone/Views`
5. **Register Services**: Add to DI container in `App.xaml.cs`

### Running Migrations

```bash
cd QuickBooksClone.Data
dotnet ef migrations add MigrationName --startup-project ../QuickBooksClone
dotnet ef database update --startup-project ../QuickBooksClone
```

## Troubleshooting

### License Activation Fails
- Verify the public key is correctly loaded
- Ensure the license was generated with the matching private key
- Check that the license hasn't expired
- Verify the license format is intact (no line breaks or modifications)

### Database Not Created
- Check file permissions in the application directory
- Verify SQLite is properly installed
- Check for errors in the Output window

### Build Errors
- Ensure .NET 8.0 SDK is installed
- Restore NuGet packages: `dotnet restore`
- Clean and rebuild: `dotnet clean && dotnet build`

## Technology Stack

- **.NET 8.0**: Latest .NET framework
- **WPF**: Windows Presentation Foundation for UI
- **C#**: Primary programming language
- **Entity Framework Core 8.0**: ORM for database access
- **SQLite**: Lightweight, file-based database
- **RSA Cryptography**: License signing and validation
- **MVVM Pattern**: Architectural pattern for UI
- **Dependency Injection**: Service lifecycle management

## License

This is a demonstration/educational project. Modify the license according to your needs.

## Contributing

This is a template project. Feel free to:
- Add new features
- Improve the UI/UX
- Enhance the reporting system
- Add more accounting features (budgeting, reconciliation, etc.)
- Implement multi-company support
- Add export functionality (PDF, Excel, etc.)

## Future Enhancements

Potential features to add:
- [ ] Bank reconciliation
- [ ] Budgeting and forecasting
- [ ] Multi-currency support
- [ ] Email invoice sending
- [ ] PDF invoice generation
- [ ] Excel/CSV export
- [ ] Advanced reporting with charts
- [ ] User roles and permissions
- [ ] Multi-company support
- [ ] Cloud synchronization
- [ ] Mobile companion app
- [ ] Tax calculation and filing
- [ ] Payroll management
- [ ] Inventory management
- [ ] Time tracking
- [ ] Project accounting

## Support

For issues or questions:
1. Check the troubleshooting section
2. Review the code documentation
3. Examine the example data and UI
4. Create an issue in the repository

## Acknowledgments

Inspired by QuickBooks by Intuit, designed for small to medium-sized businesses.

---

**Built with ❤️ using .NET 8, WPF, and C#**
