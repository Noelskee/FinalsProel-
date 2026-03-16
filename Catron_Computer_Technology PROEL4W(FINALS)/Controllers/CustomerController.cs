// ============================================================
//  CustomerController.cs
//  Namespace: Catron_Computer_Technology_PROEL4W_FINALS_.Controllers
//
//  Purpose:
//    Handles every page a customer sees on the storefront.
//    Also manages the customer's account self-service area.
//
//  Views live in:  Views/Customer/
//    Auth      : Login, Register, ForgotPassword, ResetPassword
//    Public    : Index (Home), About, Contact
//    Products  : (shared Product listing via CustomerController)
//    Shopping  : Cart, Checkout, Pay, ConfirmPayment, Receipt
//    Account   : Dashboard, ManageAccount, MyOrders, OrderDetail,
//                MyWishList, MyReviews, MyReturns
//
//  Session keys used:
//    "CustomerId"    – int   : ID of the logged-in customer
//    "CustomerName"  – string: full name (used in the navbar)
//    "CustomerEmail" – string: email address
//
//  Auth guard:
//    CustId  → nullable int from session.
//    IsLogged → true when CustId has a value.
//    Guard()  → redirects to Login with an optional return URL.
// ============================================================

using Catron_Computer_Technology_PROEL4W_FINALS_.Data;
using Catron_Computer_Technology_PROEL4W_FINALS_.Helpers;
using Catron_Computer_Technology_PROEL4W_FINALS_.Models;
using Catron_Computer_Technology_PROEL4W_FINALS_.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Catron_Computer_Technology_PROEL4W_FINALS_.Controllers
{
    public class CustomerController : Controller
    {
        // ── Injected EF Core database context (registered in Program.cs) ─
        private readonly ApplicationDbContext _db;

        /// <summary>Constructor – receives the ApplicationDbContext via DI.</summary>
        public CustomerController(ApplicationDbContext db) => _db = db;

        // ── Session-based authentication helpers ─────────────────────────

        /// <summary>
        /// Returns the logged-in customer's ID from the session, or null
        /// when no customer is logged in.
        /// </summary>
        private int? CustId => HttpContext.Session.GetInt32("CustomerId");

        /// <summary>True when a customer session is active.</summary>
        private bool IsLogged => CustId.HasValue;

        /// <summary>
        /// Redirects to the Login page. Passes an optional returnUrl so the
        /// customer is sent back to their original destination after logging in.
        /// </summary>
        private IActionResult Guard(string? returnUrl = null) =>
            RedirectToAction("Login", new { returnUrl });

        // ══════════════════════════════════════════════════════════════
        //  HOME / STATIC PAGES
        //  Public pages accessible without login.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Index  (storefront home page)
        /// Shows featured products (8 newest) and the full category list.
        /// </summary>
        public async Task<IActionResult> Index()
        {
            var vm = new HomeViewModel
            {
                // 8 most recently added active products for the featured section
                FeaturedProducts = await _db.Products.AsNoTracking()
                    .Include(p => p.Category)
                    .Where(p => p.IsActive)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(8)
                    .ToListAsync(),

                // All categories for the navigation and category cards
                Categories = await _db.Categories.AsNoTracking()
                    .Where(c => c.IsActive)
                    .ToListAsync()
            };
            return View(vm);
        }

        /// <summary>GET /Customer/About – static about page.</summary>
        public IActionResult About() => View();

        /// <summary>GET /Customer/Contact – contact form page.</summary>
        public IActionResult Contact() => View();

        /// <summary>
        /// POST /Customer/Contact
        /// In a real application this would send an email.
        /// Currently just shows a success flash message.
        /// </summary>
        [HttpPost]
        public IActionResult Contact(string name, string email, string message)
        {
            TempData["Success"] = "Thank you for contacting us! We'll get back to you shortly.";
            return RedirectToAction("Contact");
        }

        // ══════════════════════════════════════════════════════════════
        //  AUTHENTICATION – LOGIN
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Login?returnUrl=...
        /// Shows the login form. If already logged in, redirects to the
        /// home page (or returnUrl if provided).
        /// </summary>
        [HttpGet]
        public IActionResult Login(string? returnUrl)
        {
            if (IsLogged) return RedirectToAction("Index");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        /// <summary>
        /// POST /Customer/Login
        /// Looks up the customer by email, verifies the BCrypt password hash,
        /// sets session keys, and redirects to returnUrl or the home page.
        /// On failure, re-displays the form with a generic error message.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Login(CustomerLoginViewModel model, string? returnUrl)
        {
            if (!ModelState.IsValid) return View(model);

            // Find an active customer with this email address
            var customer = await _db.Customers
                .FirstOrDefaultAsync(c => c.Email == model.Email && c.IsActive);

            // Verify the entered password against the stored BCrypt hash
            if (customer == null || !CustomerPasswordHasher.Verify(model.Password, customer.PasswordHash))
            {
                // Generic message prevents revealing whether the email or password was wrong
                ModelState.AddModelError("", "Invalid email or password.");
                return View(model);
            }

            // Store the customer's identity in the session
            HttpContext.Session.SetInt32("CustomerId", customer.Id);
            HttpContext.Session.SetString("CustomerName", customer.FullName);
            HttpContext.Session.SetString("CustomerEmail", customer.Email);

            // Redirect to the originally requested page or fall back to the home page
            return Redirect(!string.IsNullOrEmpty(returnUrl) ? returnUrl : "/Customer/Index");
        }

        // ══════════════════════════════════════════════════════════════
        //  AUTHENTICATION – REGISTER
        // ══════════════════════════════════════════════════════════════

        /// <summary>GET /Customer/Register – shows the registration form.</summary>
        [HttpGet]
        public IActionResult Register() => View();

        /// <summary>
        /// POST /Customer/Register
        /// Validates the form, checks for duplicate email, creates the customer
        /// account with a BCrypt-hashed password (work factor 12).
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Register(CustomerRegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            // Prevent duplicate accounts with the same email address
            if (await _db.Customers.AnyAsync(c => c.Email == model.Email))
            {
                ModelState.AddModelError("Email", "This email address is already registered.");
                return View(model);
            }

            // Create and persist the new customer record
            _db.Customers.Add(new Customer
            {
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),
                Email = model.Email.Trim().ToLower(),
                PhoneNumber = model.PhoneNumber?.Trim(),
                PasswordHash = CustomerPasswordHasher.Hash(model.Password)
            });
            await _db.SaveChangesAsync();

            TempData["Success"] = "Account created! Please log in.";
            return RedirectToAction("Login");
        }

        // ══════════════════════════════════════════════════════════════
        //  AUTHENTICATION – FORGOT / RESET PASSWORD
        // ══════════════════════════════════════════════════════════════

        /// <summary>GET /Customer/ForgotPassword – shows the email-input form.</summary>
        [HttpGet] public IActionResult ForgotPassword() => View();

        /// <summary>
        /// POST /Customer/ForgotPassword
        /// If the email belongs to an active customer, a reset token is stored.
        /// The same response is shown regardless of whether the email was found
        /// to prevent user enumeration.
        /// (TODO: Send the reset link by email.)
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var c = await _db.Customers.FirstOrDefaultAsync(x => x.Email == model.Email);
            if (c != null)
            {
                // Store a secure random token with a 1-hour expiry
                c.ResetToken = CustomerPasswordHasher.GenerateResetToken();
                c.ResetTokenExpiry = DateTime.UtcNow.AddHours(1);
                await _db.SaveChangesAsync();
                // TODO: email the reset link /Customer/ResetPassword?token=...&email=...
            }

            TempData["Info"] = "If your email is registered, a password reset link has been sent.";
            return RedirectToAction("Login");
        }

        /// <summary>
        /// GET /Customer/ResetPassword?token=...&email=...
        /// Pre-fills the form with the token and email from the email link.
        /// </summary>
        [HttpGet]
        public IActionResult ResetPassword(string token, string email) =>
            View(new ResetPasswordViewModel { Token = token, Email = email });

        /// <summary>
        /// POST /Customer/ResetPassword
        /// Validates the token against the database, applies the new password,
        /// and invalidates the token so it cannot be reused.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            // Verify the token matches and has not expired
            var c = await _db.Customers.FirstOrDefaultAsync(x =>
                x.Email == model.Email &&
                x.ResetToken == model.Token &&
                x.ResetTokenExpiry > DateTime.UtcNow);

            if (c == null)
            {
                ModelState.AddModelError("", "The reset link is invalid or has expired.");
                return View(model);
            }

            // Apply the new BCrypt-hashed password and clear the one-time token
            c.PasswordHash = CustomerPasswordHasher.Hash(model.NewPassword);
            c.ResetToken = null;
            c.ResetTokenExpiry = null;
            await _db.SaveChangesAsync();

            TempData["Success"] = "Password reset successfully. Please log in.";
            return RedirectToAction("Login");
        }

        // ══════════════════════════════════════════════════════════════
        //  AUTHENTICATION – LOGOUT
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Logout
        /// Clears the entire session and redirects to the home page.
        /// </summary>
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index");
        }

        // ══════════════════════════════════════════════════════════════
        //  PRODUCTS
        //  Public product listing with category filter, search,
        //  and pagination.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Products?categoryId=...&search=...&page=...
        /// Returns a paginated list of active products filtered by category
        /// and/or search keyword.  Page size is fixed at 12 products.
        /// </summary>
        public async Task<IActionResult> Products(int? categoryId, string? search, int page = 1)
        {
            const int pageSize = 12; // Products shown per page

            // Base query: only active products
            var q = _db.Products.AsNoTracking()
                .Include(p => p.Category)
                .Where(p => p.IsActive);

            // Apply category filter if provided
            if (categoryId.HasValue)
                q = q.Where(p => p.CategoryId == categoryId);

            // Apply full-text search across name, description, and brand
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(p =>
                    p.Name.Contains(search) ||
                    (p.Description != null && p.Description.Contains(search)) ||
                    (p.Brand != null && p.Brand.Contains(search)));

            // Count total results BEFORE applying pagination (for the page counter)
            int total = await q.CountAsync();

            // Apply pagination: skip previous pages, take one page worth
            var products = await q.OrderBy(p => p.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return View(new ProductListViewModel
            {
                Products = products,
                Categories = await _db.Categories.Where(c => c.IsActive).ToListAsync(),
                SelectedCategoryId = categoryId,
                SearchQuery = search,
                CurrentPage = page,
                TotalPages = (int)Math.Ceiling(total / (double)pageSize),
                TotalItems = total
            });
        }

        /// <summary>
        /// GET /Customer/ProductDetail/{id}
        /// Shows one product's full detail page including reviews, related products,
        /// and whether it is in the logged-in customer's wishlist.
        /// </summary>
        public async Task<IActionResult> ProductDetail(int id)
        {
            // Find the active product
            var product = await _db.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (product == null) return NotFound();

            // Reviews for this product, newest first
            var reviews = await _db.Reviews.Include(r => r.Customer)
                .Where(r => r.ProductId == id)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            // Up to 4 other products in the same category (excluding this one)
            var related = await _db.Products.AsNoTracking().Include(p => p.Category)
                .Where(p => p.CategoryId == product.CategoryId && p.Id != id && p.IsActive)
                .Take(4)
                .ToListAsync();

            // Check if the logged-in customer already has this product in their wishlist
            bool inWishlist = IsLogged &&
                await _db.WishListItems.AnyAsync(w => w.CustomerId == CustId && w.ProductId == id);

            return View(new ProductDetailViewModel
            {
                Product = product,
                Reviews = reviews,
                RelatedProducts = related,
                IsInWishlist = inWishlist,
                AverageRating = reviews.Any() ? reviews.Average(r => r.Rating) : 0
            });
        }

        // ══════════════════════════════════════════════════════════════
        //  CART
        //  Shopping cart CRUD operations.
        //  Most mutations are JSON endpoints consumed by page-level JS
        //  to update totals without a full page reload.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Cart
        /// Shows the logged-in customer's cart items and computed totals.
        /// Redirects to Login if not authenticated.
        /// </summary>
        public async Task<IActionResult> Cart()
        {
            if (!IsLogged) return Guard("/Customer/Cart");

            // Load all cart rows with their Product and Category data
            var items = await _db.CartItems
                .Include(c => c.Product).ThenInclude(p => p.Category)
                .Where(c => c.CustomerId == CustId)
                .ToListAsync();

            return View(new CartViewModel
            {
                CartItems = items,
                TotalAmount = items.Sum(i => i.Product.FinalPrice * i.Quantity),
                TotalItems = items.Sum(i => i.Quantity)
            });
        }

        /// <summary>
        /// POST /Customer/AddToCart  (JSON endpoint)
        /// Adds a product to the cart or increments the quantity if it already exists.
        /// Called via fetch() from the product listing and detail pages.
        /// Returns JSON: { success, message, count } or { success, redirect }.
        /// </summary>
        [HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> AddToCart([FromBody] AddToCartRequest? body, int productId = 0, int quantity = 1)
        {
            // Support both JSON body and form fields
            if (body != null) { productId = body.ProductId; quantity = body.Quantity; }

            // Require login – return a redirect hint for the JS caller
            if (!IsLogged) return Json(new { success = false, redirect = "/Customer/Login", message = "Please log in first." });

            // Validate the product exists and is available
            var product = await _db.Products.FindAsync(productId);
            if (product == null || !product.IsActive)
                return Json(new { success = false, message = "Product is not available." });
            if (product.Stock == 0)
                return Json(new { success = false, message = "This product is out of stock." });

            // Clamp quantity between 1 and the available stock
            quantity = Math.Clamp(quantity, 1, product.Stock);

            // Check if this product is already in the cart
            var existing = await _db.CartItems.FirstOrDefaultAsync(
                c => c.CustomerId == CustId && c.ProductId == productId);

            if (existing != null)
                // Increment quantity, capped at stock
                existing.Quantity = Math.Min(existing.Quantity + quantity, product.Stock);
            else
                // Insert a new cart row
                _db.CartItems.Add(new CartItem
                {
                    CustomerId = CustId!.Value,
                    ProductId = productId,
                    Quantity = quantity,
                    AddedAt = DateTime.UtcNow
                });

            await _db.SaveChangesAsync();

            // Return the updated total item count for the navbar badge
            int count = await _db.CartItems
                .Where(c => c.CustomerId == CustId)
                .SumAsync(c => c.Quantity);

            return Json(new { success = true, message = $"{product.Name} added to cart!", count });
        }

        /// <summary>
        /// POST /Customer/UpdateCartItem  (JSON endpoint)
        /// Updates the quantity of a specific cart item.
        /// Quantity ≤ 0 removes the item entirely.
        /// Returns updated subtotal, grand total, and item count.
        /// </summary>
        [HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> UpdateCartItem([FromBody] UpdateCartRequest? body, int cartItemId = 0, int quantity = 0)
        {
            if (body != null) { cartItemId = body.CartItemId; quantity = body.Quantity; }
            if (!IsLogged) return Json(new { success = false });

            // Load the cart item (verify ownership via CustomerId)
            var item = await _db.CartItems.Include(c => c.Product)
                .FirstOrDefaultAsync(c => c.Id == cartItemId && c.CustomerId == CustId);
            if (item == null) return Json(new { success = false });

            if (quantity <= 0)
                _db.CartItems.Remove(item);           // Remove the row
            else
                item.Quantity = Math.Min(quantity, item.Product.Stock); // Update, capped at stock

            await _db.SaveChangesAsync();

            // Recalculate the entire cart for the updated totals
            var all = await _db.CartItems.Include(c => c.Product)
                .Where(c => c.CustomerId == CustId).ToListAsync();

            return Json(new
            {
                success = true,
                subtotal = item.Product.FinalPrice * (quantity > 0 ? quantity : 0),
                total = all.Sum(i => i.Product.FinalPrice * i.Quantity),
                count = all.Sum(i => i.Quantity)
            });
        }

        /// <summary>
        /// POST /Customer/RemoveCartItem  (JSON endpoint)
        /// Removes a specific item from the cart entirely.
        /// Returns updated grand total and item count.
        /// </summary>
        [HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> RemoveCartItem([FromBody] RemoveCartRequest? body, int cartItemId = 0)
        {
            if (body != null) cartItemId = body.CartItemId;
            if (!IsLogged) return Json(new { success = false });

            // Load and verify ownership
            var item = await _db.CartItems.Include(c => c.Product)
                .FirstOrDefaultAsync(c => c.Id == cartItemId && c.CustomerId == CustId);
            if (item != null)
            {
                _db.CartItems.Remove(item);
                await _db.SaveChangesAsync();
            }

            // Recalculate remaining cart
            var all = await _db.CartItems.Include(c => c.Product)
                .Where(c => c.CustomerId == CustId).ToListAsync();

            return Json(new
            {
                success = true,
                total = all.Sum(i => i.Product.FinalPrice * i.Quantity),
                count = all.Sum(i => i.Quantity)
            });
        }

        /// <summary>
        /// GET /Customer/GetCartCount  (JSON endpoint)
        /// Returns the total number of items in the customer's cart.
        /// Called on page load to populate the navbar cart badge.
        /// </summary>
        public async Task<JsonResult> GetCartCount()
        {
            if (!IsLogged) return Json(new { count = 0 });

            int n = await _db.CartItems.AsNoTracking()
                .Where(c => c.CustomerId == CustId)
                .SumAsync(c => c.Quantity);

            return Json(new { count = n });
        }

        // ══════════════════════════════════════════════════════════════
        //  CHECKOUT
        //  Customer reviews cart, chooses a shipping address,
        //  then places the order.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Checkout
        /// Pre-fills the shipping fields with the customer's default address
        /// and lists all saved addresses as radio-button alternatives.
        /// Redirects to Cart if the cart is empty.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            if (!IsLogged) return Guard("/Customer/Checkout");

            // Abort if the cart is empty
            var cartItems = await _db.CartItems.Include(c => c.Product)
                .Where(c => c.CustomerId == CustId).ToListAsync();
            if (!cartItems.Any()) return RedirectToAction("Cart");

            // Load saved addresses and pre-select the default
            var addrs = await _db.CustomerAddresses
                .Where(a => a.CustomerId == CustId).ToListAsync();
            var def = addrs.FirstOrDefault(a => a.IsDefault);

            return View(new CheckoutViewModel
            {
                CartItems = cartItems,
                TotalAmount = cartItems.Sum(i => i.Product.FinalPrice * i.Quantity),
                SavedAddresses = addrs,
                ShippingFullName = def?.FullName ?? "",
                ShippingAddress = def?.Address ?? "",
                ShippingPhone = def?.PhoneNumber ?? ""
            });
        }

        // ══════════════════════════════════════════════════════════════
        //  PLACE ORDER
        //  Creates the Order, OrderItems, deducts stock, clears cart.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// POST /Customer/PlaceOrder
        /// Resolves the shipping address (saved address takes priority),
        /// creates the Order and OrderItems, deducts stock, clears the cart,
        /// then redirects to the payment page.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> PlaceOrder(CheckoutViewModel model, PaymentMethod paymentMethod)
        {
            if (!IsLogged) return Guard();

            // Re-fetch cart items (never trust client-side totals)
            var cartItems = await _db.CartItems.Include(c => c.Product)
                .Where(c => c.CustomerId == CustId).ToListAsync();
            if (!cartItems.Any()) return RedirectToAction("Cart");

            // ── FIX: If the customer selected a saved address via radio button,
            //         load the address fields from the database instead of relying
            //         on hidden form fields (which may have been cleared by the browser).
            if (model.SelectedAddressId.HasValue && model.SelectedAddressId > 0)
            {
                var saved = await _db.CustomerAddresses.FirstOrDefaultAsync(
                    a => a.Id == model.SelectedAddressId && a.CustomerId == CustId);

                if (saved != null)
                {
                    model.ShippingFullName = saved.FullName;
                    model.ShippingAddress = saved.Address;
                    model.ShippingPhone = saved.PhoneNumber;
                }
            }

            // ── Safety net: if shipping info is still blank, pull from profile ──
            if (string.IsNullOrWhiteSpace(model.ShippingFullName) ||
                string.IsNullOrWhiteSpace(model.ShippingAddress) ||
                string.IsNullOrWhiteSpace(model.ShippingPhone))
            {
                var customer = await _db.Customers.FindAsync(CustId);
                var anyAddr = await _db.CustomerAddresses
                    .FirstOrDefaultAsync(a => a.CustomerId == CustId);

                model.ShippingFullName = anyAddr?.FullName ?? customer?.FullName ?? "N/A";
                model.ShippingAddress = anyAddr?.Address ?? "No address provided";
                model.ShippingPhone = anyAddr?.PhoneNumber ?? customer?.PhoneNumber ?? "N/A";
            }

            // Create the parent Order record
            var order = new Order
            {
                CustomerId = CustId!.Value,
                TotalAmount = cartItems.Sum(i => i.Product.FinalPrice * i.Quantity),
                PaymentMethod = paymentMethod,
                ShippingFullName = model.ShippingFullName,
                ShippingAddress = model.ShippingAddress,
                ShippingPhone = model.ShippingPhone
            };

            _db.Orders.Add(order);
            await _db.SaveChangesAsync();  // Needed to get order.Id for OrderItems

            // Create one OrderItem per cart row and deduct stock
            foreach (var item in cartItems)
            {
                _db.OrderItems.Add(new OrderItem
                {
                    OrderId = order.Id,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = item.Product.FinalPrice   // Snapshot price at time of purchase
                });

                // Deduct the purchased quantity from warehouse stock
                item.Product.Stock = Math.Max(0, item.Product.Stock - item.Quantity);
            }

            // Clear the customer's cart after the order is placed
            _db.CartItems.RemoveRange(cartItems);
            await _db.SaveChangesAsync();

            // Redirect to the payment page for this new order
            return RedirectToAction("Pay", new { orderId = order.Id });
        }

        // ══════════════════════════════════════════════════════════════
        //  PAYMENT
        //  Shows the payment method details and QR code (GCash),
        //  then confirms the payment and generates a receipt.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Pay/{orderId}
        /// Shows the payment confirmation page.  Generates a GCash QR code
        /// when the order's payment method is GCash.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Pay(int orderId)
        {
            if (!IsLogged) return Guard();

            // Load the order – must belong to this customer
            var order = await _db.Orders
                .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                .Include(o => o.Customer)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == CustId);
            if (order == null) return NotFound();

            // Generate a Base64 PNG QR code for GCash payments
            string? qr = null;
            if (order.PaymentMethod == PaymentMethod.GCash)
                qr = QRCodeHelper.GenerateBase64(
                    $"GCash Payment\nAmount: PHP {order.TotalAmount:N0}" +
                    $"\nOrder #{order.OrderNumber}\nCatron Computer Technology");

            return View(new PaymentViewModel
            {
                Order = order,
                SelectedMethod = order.PaymentMethod,
                GCashNumber = "+63 912 345 6789",  // Store GCash number shown to customer
                QrCodeBase64 = qr
            });
        }

        /// <summary>
        /// POST /Customer/ConfirmPayment
        /// Marks the order as Paid, creates a Receipt, adds the initial
        /// delivery tracking event, then redirects to the Receipt page.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ConfirmPayment(int orderId, string? gcashReference)
        {
            if (!IsLogged) return Guard();

            // Verify ownership
            var order = await _db.Orders
                .FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == CustId);
            if (order == null) return NotFound();

            // Update payment and order status
            order.PaymentStatus = PaymentStatus.Paid;
            order.Status = OrderStatus.ToShip;
            order.PaidAt = DateTime.UtcNow;
            order.GCashReference = gcashReference;

            // Create a receipt record
            _db.Receipts.Add(new Receipt
            {
                OrderId = order.Id,
                AmountPaid = order.TotalAmount
            });

            // Add the first delivery tracking milestone automatically
            _db.DeliveryTrackings.Add(new DeliveryTracking
            {
                OrderId = order.Id,
                Status = "Order Confirmed & Payment Received",
                Location = "Catron Warehouse, Cebu City",
                Notes = "Your order has been paid and is being prepared for shipment.",
                TrackingTime = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            return RedirectToAction("Receipt", new { orderId = order.Id });
        }

        /// <summary>
        /// GET /Customer/Receipt/{orderId}
        /// Shows the payment receipt page with order details and receipt number.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Receipt(int orderId)
        {
            if (!IsLogged) return Guard();

            var order = await _db.Orders
                .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                .Include(o => o.Customer)
                .Include(o => o.Receipt)
                .Include(o => o.DeliveryTrackings)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == CustId);

            if (order == null) return NotFound();
            return View(order);
        }

        // ══════════════════════════════════════════════════════════════
        //  ACCOUNT – DASHBOARD
        //  Customer's personal home page after login.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/Dashboard
        /// Shows a welcome summary with the customer's 5 most recent orders.
        /// </summary>
        public async Task<IActionResult> Dashboard()
        {
            if (!IsLogged) return Guard();

            var customer = await _db.Customers.FindAsync(CustId);
            if (customer == null) return Guard();

            var recent = await _db.Orders
                .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                .Where(o => o.CustomerId == CustId)
                .OrderByDescending(o => o.CreatedAt)
                .Take(5)
                .ToListAsync();

            return View(new AccountDashboardViewModel { Customer = customer, RecentOrders = recent });
        }

        // ══════════════════════════════════════════════════════════════
        //  ACCOUNT – MANAGE ACCOUNT
        //  Profile editing, saved addresses, and quick order history.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/ManageAccount
        /// Loads the customer's profile, all saved addresses, and 5 recent orders
        /// into the ManageAccountViewModel for the account settings page.
        /// </summary>
        public async Task<IActionResult> ManageAccount()
        {
            if (!IsLogged) return Guard();

            var customer = await _db.Customers.FindAsync(CustId);
            if (customer == null) return Guard();

            var addrs = await _db.CustomerAddresses.Where(a => a.CustomerId == CustId).ToListAsync();
            var recent = await _db.Orders
                .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                .Where(o => o.CustomerId == CustId)
                .OrderByDescending(o => o.CreatedAt)
                .Take(5)
                .ToListAsync();

            return View(new ManageAccountViewModel
            {
                Customer = customer,
                Addresses = addrs,
                DefaultBillingAddress = addrs.FirstOrDefault(a => a.IsBillingDefault),
                RecentOrders = recent
            });
        }

        /// <summary>
        /// POST /Customer/UpdateProfile
        /// Updates the customer's first name, last name, and phone number.
        /// Also refreshes the CustomerName session key so the navbar stays current.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> UpdateProfile(UpdateProfileViewModel model)
        {
            if (!IsLogged) return Guard();

            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please correct the highlighted errors.";
                return RedirectToAction("ManageAccount");
            }

            var c = await _db.Customers.FindAsync(CustId);
            if (c == null) return Guard();

            // Apply the updated fields
            c.FirstName = model.FirstName.Trim();
            c.LastName = model.LastName.Trim();
            c.PhoneNumber = model.PhoneNumber?.Trim();
            await _db.SaveChangesAsync();

            // Keep the session name in sync with the database
            HttpContext.Session.SetString("CustomerName", c.FullName);
            TempData["Success"] = "Profile updated successfully.";
            return RedirectToAction("ManageAccount");
        }

        /// <summary>
        /// POST /Customer/AddAddress
        /// Adds a new delivery/billing address to the customer's saved addresses.
        /// If IsDefault or IsBillingDefault is true, existing defaults are cleared first.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddAddress(
            string fullName, string address, string phoneNumber,
            bool isDefault = false, bool isBillingDefault = false)
        {
            if (!IsLogged) return Guard();

            // Require all three fields
            if (string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(address) ||
                string.IsNullOrWhiteSpace(phoneNumber))
            {
                TempData["Error"] = "Full name, address, and phone number are all required.";
                return RedirectToAction("ManageAccount");
            }

            // Clear existing default shipping address (only one allowed)
            if (isDefault)
                (await _db.CustomerAddresses
                    .Where(a => a.CustomerId == CustId && a.IsDefault)
                    .ToListAsync())
                    .ForEach(a => a.IsDefault = false);

            // Clear existing default billing address (only one allowed)
            if (isBillingDefault)
                (await _db.CustomerAddresses
                    .Where(a => a.CustomerId == CustId && a.IsBillingDefault)
                    .ToListAsync())
                    .ForEach(a => a.IsBillingDefault = false);

            // Insert the new address record
            _db.CustomerAddresses.Add(new CustomerAddress
            {
                CustomerId = CustId!.Value,
                FullName = fullName.Trim(),
                Address = address.Trim(),
                PhoneNumber = phoneNumber.Trim(),
                IsDefault = isDefault,
                IsBillingDefault = isBillingDefault
            });

            await _db.SaveChangesAsync();
            TempData["Success"] = "Address saved successfully.";
            return RedirectToAction("ManageAccount");
        }

        /// <summary>
        /// POST /Customer/DeleteAddress/{id}
        /// Removes a saved address.  Ownership is verified before deletion.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> DeleteAddress(int id)
        {
            if (!IsLogged) return Guard();

            // Ownership check: ensure this address belongs to the logged-in customer
            var a = await _db.CustomerAddresses
                .FirstOrDefaultAsync(x => x.Id == id && x.CustomerId == CustId);

            if (a != null)
            {
                _db.CustomerAddresses.Remove(a);
                await _db.SaveChangesAsync();
                TempData["Success"] = "Address removed.";
            }
            return RedirectToAction("ManageAccount");
        }

        // ══════════════════════════════════════════════════════════════
        //  MY ORDERS
        //  The customer's full order history with filter tabs.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/MyOrders?filter=All|ToPay|ToShip|...
        /// Shows the customer's orders filtered by status.
        /// </summary>
        public async Task<IActionResult> MyOrders(string filter = "All")
        {
            if (!IsLogged) return Guard();

            // Start with this customer's orders
            var q = _db.Orders
                .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                .Where(o => o.CustomerId == CustId);

            // Apply the tab filter chosen by the customer
            q = filter switch
            {
                "ToPay" => q.Where(o => o.Status == OrderStatus.ToPay),
                "ToShip" => q.Where(o => o.Status == OrderStatus.ToShip),
                "ToReceive" => q.Where(o => o.Status == OrderStatus.ToReceive),
                "ToReview" => q.Where(o => o.Status == OrderStatus.ToReview),
                "ReturnRefund" => q.Where(o => o.Status == OrderStatus.ReturnRefund),
                "Cancelled" => q.Where(o => o.Status == OrderStatus.Cancelled),
                _ => q   // "All" – show everything
            };

            return View(new OrderListViewModel
            {
                Orders = await q.OrderByDescending(o => o.CreatedAt).ToListAsync(),
                Filter = filter
            });
        }

        /// <summary>
        /// GET /Customer/OrderDetail/{id}
        /// Shows the full detail for one of the customer's orders:
        /// line items, delivery tracking timeline, and receipt info.
        /// </summary>
        public async Task<IActionResult> OrderDetail(int id)
        {
            if (!IsLogged) return Guard();

            var order = await _db.Orders
                .Include(o => o.OrderItems).ThenInclude(i => i.Product)
                .Include(o => o.DeliveryTrackings)
                .Include(o => o.Receipt)
                .FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == CustId);

            if (order == null) return NotFound();
            return View(order);
        }

        /// <summary>
        /// POST /Customer/CancelOrder
        /// Allows a customer to cancel an order that is still in ToPay or ToShip status.
        /// Orders that are already in transit or completed cannot be cancelled.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CancelOrder(int orderId)
        {
            if (!IsLogged) return Guard();

            var o = await _db.Orders.FirstOrDefaultAsync(
                x => x.Id == orderId && x.CustomerId == CustId);

            if (o != null && (o.Status == OrderStatus.ToPay || o.Status == OrderStatus.ToShip))
            {
                o.Status = OrderStatus.Cancelled;
                await _db.SaveChangesAsync();
                TempData["Success"] = "Order cancelled successfully.";
            }
            else
            {
                TempData["Error"] = "This order cannot be cancelled at its current stage.";
            }

            return RedirectToAction("MyOrders");
        }

        // ══════════════════════════════════════════════════════════════
        //  WISHLIST
        //  Save products for later.  Toggle endpoint adds/removes
        //  the product with a single button click.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/MyWishList
        /// Shows all products saved in the customer's wishlist.
        /// </summary>
        public async Task<IActionResult> MyWishList()
        {
            if (!IsLogged) return Guard();

            var items = await _db.WishListItems
                .Include(w => w.Product).ThenInclude(p => p.Category)
                .Where(w => w.CustomerId == CustId)
                .ToListAsync();

            return View(items);
        }

        /// <summary>
        /// POST /Customer/ToggleWishlist  (JSON endpoint)
        /// Adds the product to the wishlist if it is not already there,
        /// or removes it if it is (toggle behaviour).
        /// Returns { success, added: bool }.
        /// </summary>
        [HttpPost, IgnoreAntiforgeryToken]
        public async Task<IActionResult> ToggleWishlist([FromBody] WishlistRequest? body, int productId = 0)
        {
            if (body != null) productId = body.ProductId;
            if (!IsLogged) return Json(new { success = false, redirect = "/Customer/Login" });

            // Check if the product is already in the wishlist
            var existing = await _db.WishListItems.FirstOrDefaultAsync(
                w => w.CustomerId == CustId && w.ProductId == productId);

            if (existing != null)
            {
                // Remove from wishlist (toggle off)
                _db.WishListItems.Remove(existing);
                await _db.SaveChangesAsync();
                return Json(new { success = true, added = false });
            }

            // Add to wishlist (toggle on)
            _db.WishListItems.Add(new WishListItem
            {
                CustomerId = CustId!.Value,
                ProductId = productId,
                AddedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            return Json(new { success = true, added = true });
        }

        // ══════════════════════════════════════════════════════════════
        //  REVIEWS
        //  Customers can leave one review per product per order.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/MyReviews
        /// Shows all reviews the customer has submitted, newest first.
        /// </summary>
        public async Task<IActionResult> MyReviews()
        {
            if (!IsLogged) return Guard();

            var reviews = await _db.Reviews.Include(r => r.Product)
                .Where(r => r.CustomerId == CustId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return View(reviews);
        }

        /// <summary>
        /// POST /Customer/AddReview
        /// Submits a star rating and optional comment for a product tied to a specific order.
        /// Duplicate reviews (same customer + product + order) are silently rejected.
        /// Rating is clamped to 1–5 to prevent invalid values from being stored.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddReview(int productId, int orderId, int rating, string comment)
        {
            if (!IsLogged) return Guard();

            // Check for a duplicate review (one per customer per product per order)
            bool exists = await _db.Reviews.AnyAsync(r =>
                r.CustomerId == CustId && r.ProductId == productId && r.OrderId == orderId);

            if (!exists)
            {
                _db.Reviews.Add(new Review
                {
                    CustomerId = CustId!.Value,
                    ProductId = productId,
                    OrderId = orderId,
                    Rating = Math.Clamp(rating, 1, 5),  // Ensure rating is always 1–5
                    Comment = comment?.Trim()
                });
                await _db.SaveChangesAsync();
                TempData["Success"] = "Review submitted successfully!";
            }
            else
            {
                TempData["Error"] = "You have already reviewed this product for this order.";
            }

            return RedirectToAction("MyReviews");
        }

        // ══════════════════════════════════════════════════════════════
        //  RETURNS & REFUNDS
        //  Customers file return requests; admin approves or rejects them.
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// GET /Customer/MyReturns
        /// Lists all return requests the customer has filed, newest first.
        /// </summary>
        public async Task<IActionResult> MyReturns()
        {
            if (!IsLogged) return Guard();

            var returns = await _db.ReturnRequests.Include(r => r.Order)
                .Where(r => r.CustomerId == CustId)
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();

            return View(returns);
        }

        /// <summary>
        /// POST /Customer/RequestReturn
        /// Opens a return/refund request for a delivered order.
        /// Also updates the Order status to ReturnRefund.
        /// One return per order is allowed (duplicates are rejected with a message).
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> RequestReturn(int orderId, string reason)
        {
            if (!IsLogged) return Guard();

            // Verify the order belongs to this customer
            var order = await _db.Orders.FirstOrDefaultAsync(
                o => o.Id == orderId && o.CustomerId == CustId);
            if (order == null) return NotFound();

            // Prevent submitting a second return for the same order
            bool duplicate = await _db.ReturnRequests.AnyAsync(
                r => r.OrderId == orderId && r.CustomerId == CustId);

            if (!duplicate)
            {
                _db.ReturnRequests.Add(new ReturnRequest
                {
                    OrderId = orderId,
                    CustomerId = CustId!.Value,
                    Reason = reason?.Trim() ?? "Customer requested return"
                });

                // Update the order status to flag it for admin review
                order.Status = OrderStatus.ReturnRefund;

                await _db.SaveChangesAsync();
                TempData["Success"] = "Return request submitted. We will review it shortly.";
            }
            else
            {
                TempData["Error"] = "A return request already exists for this order.";
            }

            return RedirectToAction("MyReturns");
        }
    }
}

// ══════════════════════════════════════════════════════════════
//  REQUEST DTOs  (Data Transfer Objects for JSON body parsing)
//  These records map the JSON bodies posted by the cart JS code
//  to strongly-typed C# objects.  Placed at the bottom of this
//  file for convenience (no separate file needed).
// ══════════════════════════════════════════════════════════════

/// <summary>JSON body for AddToCart: { "productId": 5, "quantity": 2 }</summary>
public record AddToCartRequest(int ProductId, int Quantity = 1);

/// <summary>JSON body for UpdateCartItem: { "cartItemId": 3, "quantity": 1 }</summary>
public record UpdateCartRequest(int CartItemId, int Quantity);

/// <summary>JSON body for RemoveCartItem: { "cartItemId": 3 }</summary>
public record RemoveCartRequest(int CartItemId);

/// <summary>JSON body for ToggleWishlist: { "productId": 12 }</summary>
public record WishlistRequest(int ProductId);
