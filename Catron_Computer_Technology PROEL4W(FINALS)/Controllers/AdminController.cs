// ============================================================
//  AdminController.cs
//  Namespace: Catron_Computer_Technology_PROEL4W_FINALS_.Controllers
//
//  Purpose:
//    Handles ALL admin-panel pages. The first page shown is the
//    login screen (/Admin/Login).
//
//  Views live in:  Views/Admin/
//    Auth            : Login, Register, ForgotPassword, ResetPassword
//    Core            : Dashboard
//    Orders          : Orders, OrderDetail
//    Products        : Products, ProductForm
//    Customers       : Customers, CustomerDetail
//    Returns         : Returns
//    Categories      : Categories, CategoryForm        ← NEW
//    User Management : UserManagement, UserForm        ← NEW
//
//  Session keys used:
//    "AdminId"       – int   : ID of the logged-in admin
//    "AdminUsername" – string: username of the logged-in admin
//
//  Auth guard:
//    Every action that requires login calls IsAdmin.
//    If false it redirects to Login via Guard().
// ============================================================

using Catron_Computer_Technology_PROEL4W_FINALS_.Data;
using Catron_Computer_Technology_PROEL4W_FINALS_.Helpers;
using Catron_Computer_Technology_PROEL4W_FINALS_.Models;
using Catron_Computer_Technology_PROEL4W_FINALS_.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Catron_Computer_Technology_PROEL4W_FINALS_.Controllers
{
    public class AdminController : Controller
    {
        // ── Injected database context (registered in Program.cs) ─────────
        private readonly ApplicationDbContext _db;

        /// <summary>Constructor – receives the EF Core context via dependency injection.</summary>
        public AdminController(ApplicationDbContext db) => _db = db;

        // ── Session-based authentication helpers ─────────────────────────

        /// <summary>
        /// True when an admin is logged in (session contains "AdminId").
        /// Used as a quick guard check at the top of every protected action.
        /// </summary>
        private bool IsAdmin => HttpContext.Session.GetString("AdminId") != null;

        /// <summary>
        /// Redirects unauthenticated requests to the Login page.
        /// Called at the start of every action that requires admin login.
        /// </summary>
        private IActionResult Guard() => RedirectToAction("Login");

        // ══════════════════════════════════════════════════════════════
        //  AUTH – LOGIN
        //  Default action: the first page shown when visiting /Admin/
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Login
        /// Shows the login form. Redirects to Dashboard if already logged in.
        /// </summary>
        [HttpGet]
        public IActionResult Login()
        {
            if (IsAdmin) return RedirectToAction("Dashboard");
            return View();
        }

        /// <summary>
        /// POST /Admin/Login
        /// Validates credentials, sets session keys, and redirects to Dashboard.
        /// On failure, redisplays the form with a generic error message.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Login(AdminLoginViewModel model)
        {
            // Server-side model validation (Required fields, etc.)
            if (!ModelState.IsValid) return View(model);

            // Look up the admin by username
            var admin = await _db.Admins.FirstOrDefaultAsync(a => a.Username == model.Username && a.IsActive);

            // Verify password – use the dedicated AdminPasswordHasher (work factor 13)
            if (admin == null || !AdminPasswordHasher.Verify(model.Password, admin.PasswordHash))
            {
                // Generic message to avoid leaking whether the username or password is wrong
                ModelState.AddModelError("", "Invalid username or password.");
                return View(model);
            }

            // Store admin identity in session
            HttpContext.Session.SetString("AdminId", admin.Id.ToString());
            HttpContext.Session.SetString("AdminUsername", admin.Username);

            return RedirectToAction("Dashboard");
        }

        // ══════════════════════════════════════════════════════════════
        //  AUTH – REGISTER
        //  Creates a new admin account. Accessible without login so the
        //  first admin can be set up, but in production this should be
        //  protected (e.g. require an invitation code).
        // ══════════════════════════════════════════════════════════════

        /// <summary>GET /Admin/Register – shows the registration form.</summary>
        [HttpGet] public IActionResult Register() => View();

        /// <summary>
        /// POST /Admin/Register
        /// Validates the form, checks for duplicate username/email,
        /// creates the admin account with a BCrypt-hashed password.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Register(AdminRegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            // Check whether this username or email is already taken
            if (await _db.Admins.AnyAsync(a => a.Username == model.Username || a.Email == model.Email))
            {
                ModelState.AddModelError("", "Username or email already exists.");
                return View(model);
            }

            // Create and save the new admin with a hashed password
            _db.Admins.Add(new Admin
            {
                Username = model.Username.Trim(),
                Email = model.Email.Trim().ToLower(),
                PasswordHash = AdminPasswordHasher.Hash(model.Password),
                IsActive = true
            });
            await _db.SaveChangesAsync();

            TempData["Success"] = "Admin account created. Please log in.";
            return RedirectToAction("Login");
        }

        // ══════════════════════════════════════════════════════════════
        //  AUTH – FORGOT / RESET PASSWORD
        //  Generates a reset token and (TODO) emails it to the admin.
        // ══════════════════════════════════════════════════════════════

        /// <summary>GET /Admin/ForgotPassword – shows the email-input form.</summary>
        [HttpGet] public IActionResult ForgotPassword() => View();

        /// <summary>
        /// POST /Admin/ForgotPassword
        /// Stores a reset token on the admin record if the email is found.
        /// The response is the same whether the email exists or not
        /// (prevents user enumeration attacks).
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var a = await _db.Admins.FirstOrDefaultAsync(x => x.Email == model.Email);
            if (a != null)
            {
                // Generate a URL-safe random token and set a 1-hour expiry
                a.ResetToken = AdminPasswordHasher.GenerateResetToken();
                a.ResetTokenExpiry = DateTime.UtcNow.AddHours(1);
                await _db.SaveChangesAsync();
                // TODO: send email with link: /Admin/ResetPassword?token=...&email=...
            }

            // Always show this message to prevent account enumeration
            TempData["Info"] = "If that email is registered, a reset link has been sent.";
            return RedirectToAction("Login");
        }

        /// <summary>
        /// GET /Admin/ResetPassword?token=...&email=...
        /// Builds and shows the new-password form with token and email pre-filled.
        /// </summary>
        [HttpGet]
        public IActionResult ResetPassword(string token, string email) =>
            View(new ResetPasswordViewModel { Token = token, Email = email });

        /// <summary>
        /// POST /Admin/ResetPassword
        /// Validates the token, updates the password hash, and invalidates the token.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            // Find the admin whose token matches and has not expired
            var a = await _db.Admins.FirstOrDefaultAsync(x =>
                x.Email == model.Email &&
                x.ResetToken == model.Token &&
                x.ResetTokenExpiry > DateTime.UtcNow);

            if (a == null)
            {
                ModelState.AddModelError("", "Invalid or expired reset link.");
                return View(model);
            }

            // Apply the new password and clear the reset token
            a.PasswordHash = AdminPasswordHasher.Hash(model.NewPassword);
            a.ResetToken = null;
            a.ResetTokenExpiry = null;
            await _db.SaveChangesAsync();

            TempData["Success"] = "Password has been reset. Please log in.";
            return RedirectToAction("Login");
        }

        // ══════════════════════════════════════════════════════════════
        //  AUTH – LOGOUT
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Logout
        /// Clears the admin session keys and redirects to the Login page.
        /// </summary>
        public IActionResult Logout()
        {
            HttpContext.Session.Remove("AdminId");
            HttpContext.Session.Remove("AdminUsername");
            return RedirectToAction("Login");
        }

        // ══════════════════════════════════════════════════════════════
        //  DASHBOARD
        //  Shows KPI summary cards and recent activity tables.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Dashboard
        /// Aggregates stats (customers, orders, revenue, low stock) and
        /// passes them to the AdminDashboardViewModel for the view.
        /// </summary>
        public async Task<IActionResult> Dashboard()
        {
            if (!IsAdmin) return Guard();

            return View(new AdminDashboardViewModel
            {
                // Count of active (non-deactivated) customers
                TotalCustomers = await _db.Customers.CountAsync(c => c.IsActive),

                // Count of all orders regardless of status
                TotalOrders = await _db.Orders.CountAsync(),

                // Count of active (visible) products
                TotalProducts = await _db.Products.CountAsync(p => p.IsActive),

                // Sum of TotalAmount for orders with PaymentStatus = Paid
                TotalRevenue = await _db.Orders
                    .Where(o => o.PaymentStatus == PaymentStatus.Paid)
                    .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m,

                // 10 most recently placed orders with customer and item info
                RecentOrders = await _db.Orders.AsNoTracking()
                    .Include(o => o.Customer).Include(o => o.OrderItems)
                    .OrderByDescending(o => o.CreatedAt).Take(10).ToListAsync(),

                // Active products with fewer than 5 units in stock
                LowStockProducts = await _db.Products.AsNoTracking()
                    .Where(p => p.Stock < 5 && p.IsActive).ToListAsync(),

                // Return requests that have not yet been actioned by admin
                PendingReturns = await _db.ReturnRequests.AsNoTracking()
                    .Include(r => r.Customer).Include(r => r.Order)
                    .Where(r => r.Status == ReturnStatus.Pending).ToListAsync(),

                // 8 newest registered customer accounts
                RecentCustomers = await _db.Customers.AsNoTracking()
                    .Include(c => c.Orders)
                    .OrderByDescending(c => c.CreatedAt).Take(8).ToListAsync()
            });
        }

        // ══════════════════════════════════════════════════════════════
        //  ORDERS
        //  List view with status filter tabs + detail view with
        //  status updates and delivery tracking.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Orders?filter=All|ToPay|ToShip|ToReceive|Completed|Cancelled
        /// Returns a filtered list of orders ordered by most recent first.
        /// ViewBag.Filter is passed to the view to highlight the active tab.
        /// </summary>
        public async Task<IActionResult> Orders(string filter = "All")
        {
            if (!IsAdmin) return Guard();

            // Start with all orders including Customer and OrderItems navigation data
            var q = _db.Orders.AsNoTracking()
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .AsQueryable();

            // Apply the status filter chosen by the admin
            q = filter switch
            {
                "ToPay" => q.Where(o => o.Status == OrderStatus.ToPay),
                "ToShip" => q.Where(o => o.Status == OrderStatus.ToShip),
                "ToReceive" => q.Where(o => o.Status == OrderStatus.ToReceive),
                "Completed" => q.Where(o => o.Status == OrderStatus.Completed),
                "Cancelled" => q.Where(o => o.Status == OrderStatus.Cancelled),
                _ => q  // "All" – no filter applied
            };

            ViewBag.Filter = filter;
            return View(await q.OrderByDescending(o => o.CreatedAt).ToListAsync());
        }

        /// <summary>
        /// GET /Admin/OrderDetail/{id}
        /// Full detail page for a single order: customer info, line items,
        /// delivery tracking timeline, and receipt.
        /// </summary>
        public async Task<IActionResult> OrderDetail(int id)
        {
            if (!IsAdmin) return Guard();

            // Eagerly load all related data needed by the detail view
            var order = await _db.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                .Include(o => o.DeliveryTrackings)
                .Include(o => o.Receipt)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();
            return View(order);
        }

        /// <summary>
        /// POST /Admin/UpdateOrderStatus
        /// Changes the lifecycle status of an order (e.g. ToShip → ToReceive).
        /// Redirects back to OrderDetail after saving.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> UpdateOrderStatus(int orderId, OrderStatus status)
        {
            if (!IsAdmin) return Guard();

            var o = await _db.Orders.FindAsync(orderId);
            if (o != null)
            {
                o.Status = status;
                await _db.SaveChangesAsync();
                TempData["Success"] = $"Order status updated to {status}.";
            }
            return RedirectToAction("OrderDetail", new { id = orderId });
        }

        // ══════════════════════════════════════════════════════════════
        //  DELIVERY TRACKING
        //  Admin adds milestone entries visible to the customer.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// POST /Admin/AddDeliveryTracking
        /// Creates a new DeliveryTracking milestone for an order.
        /// Used by the "Add Tracking Update" form on OrderDetail.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddDeliveryTracking(AddDeliveryTrackingViewModel model)
        {
            if (!IsAdmin) return Guard();

            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please fill in all required tracking fields.";
                return RedirectToAction("OrderDetail", new { id = model.OrderId });
            }

            // Create the tracking entry from the form data
            _db.DeliveryTrackings.Add(new DeliveryTracking
            {
                OrderId = model.OrderId,
                Status = model.Status,
                Location = model.Location,
                Notes = model.Notes,
                TrackingTime = model.TrackingTime
            });
            await _db.SaveChangesAsync();

            TempData["Success"] = "Tracking update added successfully.";
            return RedirectToAction("OrderDetail", new { id = model.OrderId });
        }

        // ══════════════════════════════════════════════════════════════
        //  PRODUCTS
        //  List view + add/edit form + soft-delete toggle.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Products
        /// Lists all products grouped by category then alphabetically by name.
        /// Includes Category navigation for the category name column.
        /// </summary>
        public async Task<IActionResult> Products()
        {
            if (!IsAdmin) return Guard();

            var products = await _db.Products.AsNoTracking()
                .Include(p => p.Category)
                .OrderBy(p => p.Category.Name).ThenBy(p => p.Name)
                .ToListAsync();

            return View(products);
        }

        /// <summary>
        /// GET /Admin/ProductForm/{id?}
        /// Shows a blank form for adding a new product (id is null),
        /// or a pre-filled form for editing an existing product (id provided).
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> ProductForm(int? id)
        {
            if (!IsAdmin) return Guard();

            // Fetch all categories for the dropdown select list
            var cats = await _db.Categories.Where(c => c.IsActive).ToListAsync();

            if (id.HasValue)
            {
                // Edit mode: load the existing product and map to the form view model
                var p = await _db.Products.FindAsync(id);
                if (p == null) return NotFound();

                return View(new ProductFormViewModel
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    Stock = p.Stock,
                    ImageUrl = p.ImageUrl,
                    Brand = p.Brand,
                    IsActive = p.IsActive,
                    CategoryId = p.CategoryId,
                    Categories = cats
                });
            }

            // Add mode: return an empty form with IsActive defaulting to true
            return View(new ProductFormViewModel { IsActive = true, Categories = cats });
        }

        /// <summary>
        /// POST /Admin/ProductForm
        /// Handles both Add (model.Id == 0) and Edit (model.Id > 0) in one action.
        /// Validates the form, then inserts or updates the Product record.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ProductForm(ProductFormViewModel model)
        {
            if (!IsAdmin) return Guard();

            // Re-populate categories for the dropdown in case we return the view on error
            model.Categories = await _db.Categories.Where(c => c.IsActive).ToListAsync();

            if (!ModelState.IsValid) return View(model);

            if (model.Id == 0)
            {
                // INSERT – create a new product record
                _db.Products.Add(new Product
                {
                    Name = model.Name,
                    Description = model.Description,
                    Price = model.Price,
                    DiscountPrice = model.DiscountPrice,
                    Stock = model.Stock,
                    ImageUrl = model.ImageUrl,
                    Brand = model.Brand,
                    IsActive = model.IsActive,
                    CategoryId = model.CategoryId
                });
            }
            else
            {
                // UPDATE – find the existing record and apply changes
                var p = await _db.Products.FindAsync(model.Id);
                if (p == null) return NotFound();

                p.Name = model.Name;
                p.Description = model.Description;
                p.Price = model.Price;
                p.DiscountPrice = model.DiscountPrice;
                p.Stock = model.Stock;
                p.ImageUrl = model.ImageUrl;
                p.Brand = model.Brand;
                p.IsActive = model.IsActive;
                p.CategoryId = model.CategoryId;
            }

            await _db.SaveChangesAsync();
            TempData["Success"] = model.Id == 0 ? "Product added successfully." : "Product updated successfully.";
            return RedirectToAction("Products");
        }

        /// <summary>
        /// POST /Admin/ToggleProductStatus/{id}
        /// Flips the IsActive flag on a product (soft activate/deactivate).
        /// Deactivated products are hidden from customers but preserved in orders.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ToggleProductStatus(int id)
        {
            if (!IsAdmin) return Guard();

            var p = await _db.Products.FindAsync(id);
            if (p != null)
            {
                p.IsActive = !p.IsActive;
                await _db.SaveChangesAsync();
                TempData["Success"] = p.IsActive ? "Product activated." : "Product deactivated.";
            }
            return RedirectToAction("Products");
        }

        // ══════════════════════════════════════════════════════════════
        //  CUSTOMERS
        //  List and detail views for viewing / managing customer accounts.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Customers
        /// Lists all registered customers, newest first, with order counts.
        /// </summary>
        public async Task<IActionResult> Customers()
        {
            if (!IsAdmin) return Guard();

            var customers = await _db.Customers.AsNoTracking()
                .Include(c => c.Orders)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            return View(customers);
        }

        /// <summary>
        /// GET /Admin/CustomerDetail/{id}
        /// Full profile view for one customer: personal info, saved addresses,
        /// and complete order history with line items.
        /// </summary>
        public async Task<IActionResult> CustomerDetail(int id)
        {
            if (!IsAdmin) return Guard();

            var customer = await _db.Customers
                .Include(c => c.Orders).ThenInclude(o => o.OrderItems).ThenInclude(i => i.Product)
                .Include(c => c.Addresses)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (customer == null) return NotFound();

            return View(new CustomerDetailViewModel
            {
                Customer = customer,
                Addresses = customer.Addresses.ToList(),
                Orders = customer.Orders.OrderByDescending(o => o.CreatedAt).ToList()
            });
        }

        /// <summary>
        /// POST /Admin/ToggleCustomerStatus/{id}
        /// Activates or deactivates a customer account.
        /// Deactivated customers cannot log in but their orders are preserved.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ToggleCustomerStatus(int id)
        {
            if (!IsAdmin) return Guard();

            var c = await _db.Customers.FindAsync(id);
            if (c != null)
            {
                c.IsActive = !c.IsActive;
                await _db.SaveChangesAsync();
                TempData["Success"] = c.IsActive ? "Customer activated." : "Customer deactivated.";
            }
            return RedirectToAction("Customers");
        }

        // ══════════════════════════════════════════════════════════════
        //  RETURNS & REFUNDS
        //  Admin reviews return requests and approves or rejects them.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Returns
        /// Lists all return requests ordered by most recent first.
        /// </summary>
        public async Task<IActionResult> Returns()
        {
            if (!IsAdmin) return Guard();

            var returns = await _db.ReturnRequests
                .Include(r => r.Customer)
                .Include(r => r.Order)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return View(returns);
        }

        /// <summary>
        /// POST /Admin/ProcessReturn
        /// Updates a return request's status (Approved / Rejected / Completed)
        /// and saves an optional admin note visible to the customer.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ProcessReturn(int id, ReturnStatus status, string? adminNote)
        {
            if (!IsAdmin) return Guard();

            var r = await _db.ReturnRequests.FindAsync(id);
            if (r != null)
            {
                r.Status = status;
                r.AdminNote = adminNote;
                r.ResolvedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
                TempData["Success"] = $"Return request {status}.";
            }
            return RedirectToAction("Returns");
        }

        // ══════════════════════════════════════════════════════════════
        //  CATEGORY MANAGEMENT  ← NEW SECTION
        //  Allows admins to add, edit, and activate/deactivate categories
        //  that appear in the storefront navigation.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/Categories
        /// Lists all categories (active and inactive) with product counts.
        /// </summary>
        public async Task<IActionResult> Categories()
        {
            if (!IsAdmin) return Guard();

            // Include Products so the view can show how many products are in each category
            var categories = await _db.Categories.AsNoTracking()
                .Include(c => c.Products)
                .OrderBy(c => c.Name)
                .ToListAsync();

            return View(categories);
        }

        /// <summary>
        /// GET /Admin/CategoryForm/{id?}
        /// Shows a blank form to add a new category (id is null),
        /// or a pre-filled form to edit an existing one (id provided).
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> CategoryForm(int? id)
        {
            if (!IsAdmin) return Guard();

            if (id.HasValue)
            {
                // EDIT mode: load the existing category into the form view model
                var cat = await _db.Categories.FindAsync(id);
                if (cat == null) return NotFound();

                return View(new CategoryFormViewModel
                {
                    Id = cat.Id,
                    Name = cat.Name,
                    Description = cat.Description,
                    IconClass = cat.IconClass,
                    IsActive = cat.IsActive
                });
            }

            // ADD mode: return a blank form with IsActive defaulting to true
            return View(new CategoryFormViewModel { IsActive = true });
        }

        /// <summary>
        /// POST /Admin/CategoryForm
        /// Handles both Add (Id == 0) and Edit (Id > 0) in one action.
        /// On success redirects to the Categories list.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CategoryForm(CategoryFormViewModel model)
        {
            if (!IsAdmin) return Guard();

            if (!ModelState.IsValid) return View(model);

            if (model.Id == 0)
            {
                // INSERT – create a new Category record
                _db.Categories.Add(new Category
                {
                    Name = model.Name.Trim(),
                    Description = model.Description?.Trim(),
                    IconClass = model.IconClass?.Trim(),
                    IsActive = model.IsActive
                });
                TempData["Success"] = "Category added successfully.";
            }
            else
            {
                // UPDATE – find the existing record and update its fields
                var cat = await _db.Categories.FindAsync(model.Id);
                if (cat == null) return NotFound();

                cat.Name = model.Name.Trim();
                cat.Description = model.Description?.Trim();
                cat.IconClass = model.IconClass?.Trim();
                cat.IsActive = model.IsActive;

                TempData["Success"] = "Category updated successfully.";
            }

            await _db.SaveChangesAsync();
            return RedirectToAction("Categories");
        }

        /// <summary>
        /// POST /Admin/ToggleCategoryStatus/{id}
        /// Flips IsActive on a category.
        /// Inactive categories are hidden from the storefront navigation.
        /// Existing products in the category are not affected.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ToggleCategoryStatus(int id)
        {
            if (!IsAdmin) return Guard();

            var cat = await _db.Categories.FindAsync(id);
            if (cat != null)
            {
                cat.IsActive = !cat.IsActive;
                await _db.SaveChangesAsync();
                TempData["Success"] = cat.IsActive ? "Category activated." : "Category deactivated.";
            }
            return RedirectToAction("Categories");
        }

        // ══════════════════════════════════════════════════════════════
        //  USER (ADMIN) MANAGEMENT  ← NEW SECTION
        //  Lets a logged-in admin view, add, edit, and
        //  activate/deactivate other admin accounts.
        //
        //  Safety rules enforced here:
        //    • An admin CANNOT deactivate their own account.
        //    • The seed admin (Id = 1) cannot be deactivated.
        //    • Password is only changed when a new one is provided.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Admin/UserManagement
        /// Lists all admin accounts (active and inactive) ordered newest-first.
        /// ViewBag.CurrentAdminId is passed so the view can disable the
        /// self-deactivation button.
        /// </summary>
        public async Task<IActionResult> UserManagement()
        {
            if (!IsAdmin) return Guard();

            var admins = await _db.Admins.AsNoTracking()
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync();

            // Tell the view who is currently logged in so it can highlight their row
            ViewBag.CurrentAdminId = int.Parse(HttpContext.Session.GetString("AdminId")!);

            return View(admins);
        }

        /// <summary>
        /// GET /Admin/UserForm/{id?}
        /// Shows a blank form to create a new admin account (id is null),
        /// or a pre-filled form to edit an existing one (id provided).
        /// When editing, password fields are left blank; fill them only to change the password.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> UserForm(int? id)
        {
            if (!IsAdmin) return Guard();

            if (id.HasValue)
            {
                // EDIT mode – load the existing admin account
                var admin = await _db.Admins.FindAsync(id);
                if (admin == null) return NotFound();

                return View(new UserFormViewModel
                {
                    Id = admin.Id,
                    Username = admin.Username,
                    Email = admin.Email,
                    IsActive = admin.IsActive
                    // Password intentionally left blank for edit mode
                });
            }

            // ADD mode – blank form with IsActive = true by default
            return View(new UserFormViewModel { IsActive = true });
        }

        /// <summary>
        /// POST /Admin/UserForm
        /// Handles both Add (Id == 0) and Edit (Id > 0).
        ///
        /// Add:  Password is required; creates a new Admin record.
        /// Edit: Password is optional; only changes it when provided.
        ///       Username and Email uniqueness are re-checked (excluding self).
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> UserForm(UserFormViewModel model)
        {
            if (!IsAdmin) return Guard();

            // ── Add mode: Password is required ───────────────────────────
            if (model.Id == 0 && string.IsNullOrWhiteSpace(model.Password))
                ModelState.AddModelError("Password", "Password is required for new admin accounts.");

            // ── Edit mode: Only validate password match when a new password is entered ─
            if (model.Id != 0 && !string.IsNullOrWhiteSpace(model.Password) &&
                model.Password != model.ConfirmPassword)
                ModelState.AddModelError("ConfirmPassword", "Passwords do not match.");

            if (!ModelState.IsValid) return View(model);

            if (model.Id == 0)
            {
                // ── INSERT – create a new admin account ──────────────────
                // Check that username and email are not already used
                bool duplicate = await _db.Admins.AnyAsync(a =>
                    a.Username == model.Username || a.Email == model.Email);

                if (duplicate)
                {
                    ModelState.AddModelError("", "Username or email already exists.");
                    return View(model);
                }

                _db.Admins.Add(new Admin
                {
                    Username = model.Username.Trim(),
                    Email = model.Email.Trim().ToLower(),
                    PasswordHash = AdminPasswordHasher.Hash(model.Password!),
                    IsActive = model.IsActive
                });

                TempData["Success"] = $"Admin account '{model.Username}' created successfully.";
            }
            else
            {
                // ── UPDATE – edit an existing admin account ───────────────
                var admin = await _db.Admins.FindAsync(model.Id);
                if (admin == null) return NotFound();

                // Check uniqueness excluding the current record (allow keeping same values)
                bool duplicate = await _db.Admins.AnyAsync(a =>
                    a.Id != model.Id &&
                    (a.Username == model.Username || a.Email == model.Email));

                if (duplicate)
                {
                    ModelState.AddModelError("", "Username or email is already used by another account.");
                    return View(model);
                }

                admin.Username = model.Username.Trim();
                admin.Email = model.Email.Trim().ToLower();
                admin.IsActive = model.IsActive;

                // Only hash and update the password when the admin typed a new one
                if (!string.IsNullOrWhiteSpace(model.Password))
                    admin.PasswordHash = AdminPasswordHasher.Hash(model.Password);

                TempData["Success"] = $"Admin account '{admin.Username}' updated successfully.";
            }

            await _db.SaveChangesAsync();
            return RedirectToAction("UserManagement");
        }

        /// <summary>
        /// POST /Admin/ToggleAdminStatus/{id}
        /// Activates or deactivates another admin account.
        ///
        /// Safety rules:
        ///   • Cannot deactivate your own account (session admin ID check).
        ///   • Cannot deactivate the seed admin (Id == 1) to prevent lockout.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ToggleAdminStatus(int id)
        {
            if (!IsAdmin) return Guard();

            int currentAdminId = int.Parse(HttpContext.Session.GetString("AdminId")!);

            // Prevent self-deactivation
            if (id == currentAdminId)
            {
                TempData["Error"] = "You cannot deactivate your own account.";
                return RedirectToAction("UserManagement");
            }

            // Protect the original seed admin (Id == 1) from being locked out
            if (id == 1)
            {
                TempData["Error"] = "The primary admin account cannot be deactivated.";
                return RedirectToAction("UserManagement");
            }

            var admin = await _db.Admins.FindAsync(id);
            if (admin != null)
            {
                admin.IsActive = !admin.IsActive;
                await _db.SaveChangesAsync();
                TempData["Success"] = admin.IsActive
                    ? $"Admin '{admin.Username}' has been activated."
                    : $"Admin '{admin.Username}' has been deactivated.";
            }

            return RedirectToAction("UserManagement");
        }
    }
}
