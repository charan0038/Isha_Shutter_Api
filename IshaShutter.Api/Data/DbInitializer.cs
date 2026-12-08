using IshaShutter.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace IshaShutter.Api.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(AppDbContext db)
    {
        await db.Database.MigrateAsync();

        if (!await db.AppLicenses.AnyAsync())
        {
            var startDate = DateOnly.FromDateTime(DateTime.Today);
            db.AppLicenses.Add(new AppLicense
            {
                StartDate = startDate,
                EndDate = startDate.AddYears(1),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // 1. CompanyProfile & BankAccount
        if (!await db.CompanyProfiles.IgnoreQueryFilters().AnyAsync())
        {
            var company = new CompanyProfile
            {
                CompanyName = "Isha Shutter",
                Tagline = "Manufacturers & Suppliers of Rolling Shutters, Grills & Fabrication Works",
                Gstin = "33AABCI1234F1Z5",
                AddressLine1 = "No. 42, Industrial Estate, Sidco Main Road",
                AddressLine2 = "Ambattur",
                City = "Chennai",
                State = "Tamil Nadu",
                StateCode = "33",
                Pincode = "600098",
                Phone = "9876543210",
                Email = "billing@ishashutter.com",
                Website = "www.ishashutter.com",
                LogoPath = "/uploads/isha-shutters-logo.jpg"
            };
            db.CompanyProfiles.Add(company);
            await db.SaveChangesAsync();

            db.BankAccounts.Add(new BankAccount
            {
                CompanyId = company.CompanyId,
                BankName = "State Bank of India",
                AccountName = "Isha Shutter",
                AccountNumber = "30987654321",
                IfscCode = "SBIN0004321",
                Branch = "Ambattur Industrial Estate",
                IsDefault = true,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }
        else
        {
            var existingCompany = await db.CompanyProfiles.FirstOrDefaultAsync();
            if (existingCompany != null && string.IsNullOrWhiteSpace(existingCompany.LogoPath))
            {
                existingCompany.LogoPath = "/uploads/isha-shutters-logo.jpg";
                await db.SaveChangesAsync();
            }
        }

        // 2. Roles
        if (!await db.Roles.IgnoreQueryFilters().AnyAsync())
        {
            db.Roles.AddRange(
                new Role { RoleName = "Admin", Description = "Full system administrator", IsActive = true },
                new Role { RoleName = "Billing Staff", Description = "Quotations, Invoices, Customers & Payments", IsActive = true },
                new Role { RoleName = "Viewer", Description = "Read-only reporting and print access", IsActive = true }
            );
            await db.SaveChangesAsync();
        }

        // 3. Menus
        if (!await db.Menus.IgnoreQueryFilters().AnyAsync())
        {
            var menus = new List<Menu>
            {
                new() { MenuCode = "DASHBOARD", MenuName = "Dashboard", RoutePath = "/", IconName = "LayoutDashboard", SortOrder = 1 },
                new() { MenuCode = "QUOTATIONS", MenuName = "Quotations", RoutePath = "/quotations", IconName = "FileSpreadsheet", SortOrder = 2 },
                new() { MenuCode = "INVOICES", MenuName = "Invoices", RoutePath = "/invoices", IconName = "Receipt", SortOrder = 3 },
                new() { MenuCode = "CUSTOMERS", MenuName = "Customers", RoutePath = "/customers", IconName = "Users", SortOrder = 4 },
                new() { MenuCode = "ITEMS", MenuName = "Items & Units", RoutePath = "/items", IconName = "Package", SortOrder = 5 },
                new() { MenuCode = "MASTERS_SETTINGS", MenuName = "Terms & Sequences", RoutePath = "/masters", IconName = "SlidersHorizontal", SortOrder = 6 },
                new() { MenuCode = "COMPANY", MenuName = "Company & Bank", RoutePath = "/company", IconName = "Building2", SortOrder = 7 },
                new() { MenuCode = "SECURITY", MenuName = "Users & Privileges", RoutePath = "/security", IconName = "ShieldCheck", SortOrder = 8 },
                new() { MenuCode = "AUDIT", MenuName = "Audit Logs", RoutePath = "/audit", IconName = "History", SortOrder = 9 }
            };
            db.Menus.AddRange(menus);
            await db.SaveChangesAsync();
        }

        // 4. RolePrivileges
        if (!await db.RolePrivileges.IgnoreQueryFilters().AnyAsync())
        {
            var adminRole = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == "Admin");
            var staffRole = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == "Billing Staff");
            var viewerRole = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == "Viewer");
            var allMenus = await db.Menus.ToListAsync();

            var privileges = new List<RolePrivilege>();
            foreach (var menu in allMenus)
            {
                if (adminRole != null)
                {
                    privileges.Add(new RolePrivilege
                    {
                        RoleId = adminRole.RoleId,
                        MenuId = menu.MenuId,
                        CanView = true, CanAdd = true, CanEdit = true, CanDelete = true, CanPrint = true
                    });
                }

                if (staffRole != null)
                {
                    var isBilling = menu.MenuCode is "DASHBOARD" or "QUOTATIONS" or "INVOICES" or "CUSTOMERS" or "ITEMS";
                    privileges.Add(new RolePrivilege
                    {
                        RoleId = staffRole.RoleId,
                        MenuId = menu.MenuId,
                        CanView = isBilling,
                        CanAdd = menu.MenuCode is "QUOTATIONS" or "INVOICES" or "CUSTOMERS",
                        CanEdit = menu.MenuCode is "QUOTATIONS" or "INVOICES" or "CUSTOMERS",
                        CanDelete = false,
                        CanPrint = menu.MenuCode is "QUOTATIONS" or "INVOICES"
                    });
                }

                if (viewerRole != null)
                {
                    var isReadable = menu.MenuCode is "DASHBOARD" or "QUOTATIONS" or "INVOICES" or "CUSTOMERS";
                    privileges.Add(new RolePrivilege
                    {
                        RoleId = viewerRole.RoleId,
                        MenuId = menu.MenuId,
                        CanView = isReadable,
                        CanAdd = false, CanEdit = false, CanDelete = false,
                        CanPrint = menu.MenuCode is "QUOTATIONS" or "INVOICES"
                    });
                }
            }
            db.RolePrivileges.AddRange(privileges);
            await db.SaveChangesAsync();
        }

        // 5. Default Admin User (admin / Admin@123)
        if (!await db.Users.IgnoreQueryFilters().AnyAsync())
        {
            var adminUser = new User
            {
                FullName = "Isha Administrator",
                UserName = "admin",
                Email = "admin@ishashutter.com",
                Mobile = "9876543210",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                IsActive = true
            };
            db.Users.Add(adminUser);
            await db.SaveChangesAsync();

            var adminRole = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == "Admin");
            if (adminRole != null)
            {
                db.UserRoles.Add(new UserRole { UserId = adminUser.UserId, RoleId = adminRole.RoleId });
                await db.SaveChangesAsync();
            }
        }

        // 6. Units
        if (!await db.Units.IgnoreQueryFilters().AnyAsync())
        {
            db.Units.AddRange(
                new Unit { UnitName = "Sq.Ft" },
                new Unit { UnitName = "Nos" },
                new Unit { UnitName = "Set" },
                new Unit { UnitName = "Kg" },
                new Unit { UnitName = "Mtr" }
            );
            await db.SaveChangesAsync();
        }

        // 7. Sample Items (Rolling Shutter & Fabrication materials)
        if (!await db.Items.IgnoreQueryFilters().AnyAsync())
        {
            var sqftUnit = await db.Units.FirstAsync(u => u.UnitName == "Sq.Ft");
            var nosUnit = await db.Units.FirstAsync(u => u.UnitName == "Nos");
            var setUnit = await db.Units.FirstAsync(u => u.UnitName == "Set");

            db.Items.AddRange(
                new Item { ItemCode = "SH-GI-20", ItemName = "GI Rolling Shutter (20 Gauge)", Description = "Galvanized Iron interlocking lath rolling shutter with guide channels & spring", HsnCode = "7308", UnitId = sqftUnit.UnitId, DefaultRate = 185m, GstPercent = 18m, IsAreaBased = true },
                new Item { ItemCode = "SH-GI-18", ItemName = "Heavy Duty GI Rolling Shutter (18 Gauge)", Description = "Heavy gauge industrial rolling shutter complete with side channels", HsnCode = "7308", UnitId = sqftUnit.UnitId, DefaultRate = 225m, GstPercent = 18m, IsAreaBased = true },
                new Item { ItemCode = "SH-PERF", ItemName = "Perforated Rolling Shutter", Description = "See-through perforated GI rolling shutter for showrooms", HsnCode = "7308", UnitId = sqftUnit.UnitId, DefaultRate = 260m, GstPercent = 18m, IsAreaBased = true },
                new Item { ItemCode = "SH-GEAR", ItemName = "Gear Box & Chain Pulley Mechanism", Description = "Heavy duty worm gear box with manual crank handle", HsnCode = "8483", UnitId = setUnit.UnitId, DefaultRate = 4500m, GstPercent = 18m, IsAreaBased = false },
                new Item { ItemCode = "SH-MOTOR", ItemName = "Motorized Side Motor 600kg with Remote", Description = "AC side motor with limit switch, push button & 2 remotes", HsnCode = "8501", UnitId = setUnit.UnitId, DefaultRate = 18500m, GstPercent = 18m, IsAreaBased = false },
                new Item { ItemCode = "SH-LOCK", ItemName = "Center Lock & Side Lock Arrangement", Description = "Heavy duty shutter locking bracket set", HsnCode = "8301", UnitId = nosUnit.UnitId, DefaultRate = 1200m, GstPercent = 18m, IsAreaBased = false },
                new Item { ItemCode = "SH-ERECT", ItemName = "Erection & Installation Charges", Description = "On-site welding, fixing and alignment charges", HsnCode = "9954", UnitId = nosUnit.UnitId, DefaultRate = 2500m, GstPercent = 18m, IsAreaBased = false }
            );
            await db.SaveChangesAsync();
        }

        // 8. Sample Customers
        if (!await db.Customers.IgnoreQueryFilters().AnyAsync())
        {
            db.Customers.AddRange(
                new Customer { CustomerCode = "CUST-001", CustomerName = "Sri Murugan Traders", Phone = "9840112233", Email = "murugan@traders.in", Gstin = "33AABCM4567K1Z2", AddressLine1 = "18, Anna Salai", City = "Chennai", State = "Tamil Nadu", StateCode = "33", Pincode = "600002", IsActive = true },
                new Customer { CustomerCode = "CUST-002", CustomerName = "Lakshmi Warehousing Pvt Ltd", Phone = "9841223344", Email = "accounts@lakshmiwarehousing.com", Gstin = "29AABCL9876M1Z9", AddressLine1 = "Plot 12, Peenya Industrial Area", City = "Bengaluru", State = "Karnataka", StateCode = "29", Pincode = "560058", IsActive = true }
            );
            await db.SaveChangesAsync();
        }

        // 9. TermsTemplates
        if (!await db.TermsTemplates.IgnoreQueryFilters().AnyAsync())
        {
            db.TermsTemplates.AddRange(
                new TermsTemplate
                {
                    Title = "Standard Quotation Terms",
                    DocType = "QUOTATION",
                    TermsText = "1. Payment Terms: 80% Advance along with work order, 20% Balance against delivery & installation.\n2. Validity: This quotation is valid for 15 days from the date of issue.\n3. Delivery: 7 to 10 working days from receipt of advance payment.\n4. Power supply & scaffolding at site to be arranged by client.",
                    IsDefault = true,
                    IsActive = true
                },
                new TermsTemplate
                {
                    Title = "Standard Tax Invoice Terms",
                    DocType = "INVOICE",
                    TermsText = "1. Payment Terms: 80% Advance & 20% Balance upon completion.\n2. Goods once sold will not be taken back.\n3. Interest @ 18% p.a. will be charged on overdue bills.\n4. Subject to Chennai jurisdiction only.",
                    IsDefault = true,
                    IsActive = true
                }
            );
            await db.SaveChangesAsync();
        }

        // 10. DocumentSequence
        if (!await db.DocumentSequences.IgnoreQueryFilters().AnyAsync())
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var startYear = today.Month >= 4 ? today.Year : today.Year - 1;
            var finYear = $"{startYear}-{(startYear + 1) % 100:D2}";

            db.DocumentSequences.AddRange(
                new DocumentSequence { DocType = "QUOTATION", Prefix = "EST-", FinYear = finYear, LastNumber = 0 },
                new DocumentSequence { DocType = "INVOICE", Prefix = "INV-", FinYear = finYear, LastNumber = 0 }
            );
            await db.SaveChangesAsync();
        }
    }
}
