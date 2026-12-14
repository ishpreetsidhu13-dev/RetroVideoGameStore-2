
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetroVideoGameStore.Data;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using RetroVideoGameStore.Models;
using Stripe.Checkout;

namespace RetroVideoGameStore.Controllers
{
    public class ShopController : Controller
    {
        private readonly ApplicationDbContext _context;

        private readonly IConfiguration _configuration;

        public ShopController(
            ApplicationDbContext context,
            IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // GET: Shop/Index
        public IActionResult Index()
        {
            var categories = _context.Categories
                .OrderBy(c => c.Name)
                .ToList();

            return View(categories);
        }

        // GET: Shop/Browse/3
        public IActionResult Browse(int id)
        {
            var category = _context.Categories.Find(id);

            if (category == null)
            {
                return NotFound();
            }

            ViewBag.CategoryName = category.Name;

            var products = _context.Products
                .Where(p => p.CategoryId == id)
                .OrderBy(p => p.Name)
                .ToList();

            return View(products);
        }

        // POST: Shop/AddToCart
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddToCart(int ProductId, int Quantity)
        {
            var customerId = GetCustomerId();

            var product = _context.Products.Find(ProductId);

            if (product == null)
            {
                return NotFound();
            }

            if (Quantity < 1 || Quantity > 99)
            {
                return BadRequest();
            }

            var cartItem = _context.Carts.FirstOrDefault(c =>
                c.ProductId == ProductId &&
                c.CustomerId == customerId);

            if (cartItem != null)
            {
                // Update quantity if the product already exists
                cartItem.Quantity = Math.Min(
                    99, cartItem.Quantity + Quantity);

                _context.Update(cartItem);
            }
            else
            {
                // Create a new shopping cart item
                var cart = new Cart
                {
                    ProductId = ProductId,
                    Quantity = Quantity,
                    Price = Math.Round((decimal)product.Price, 2),
                    CustomerId = customerId,
                    DateCreated = DateTime.Now
                };

                _context.Carts.Add(cart);
            }

            _context.SaveChanges();

            return RedirectToAction("Cart");
        }


        // POST: Shop/ProcessPayment
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ProcessPayment(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var order = _context.Orders.FirstOrDefault(o =>
                o.Id == id && o.CustomerId == userId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.IsPaid)
            {
                return RedirectToAction("OrderDetails",
                    new { id = order.Id });
            }

            var secretKey = _configuration["Stripe:SecretKey"];

            if (string.IsNullOrEmpty(secretKey) ||
                !secretKey.StartsWith("sk_test_"))
            {
                TempData["Error"] = "Configure your Stripe test key first.";

                return RedirectToAction("Payment",
                    new { id = order.Id });
            }

            var service = new SessionService(
                new Stripe.StripeClient(secretKey));

            try
            {
                // Reuse an existing payment session
                if (!string.IsNullOrEmpty(order.StripeSessionId))
                {
                    var existingSession = service.Get(order.StripeSessionId);

                    if (existingSession.PaymentStatus == "paid")
                    {
                        return RedirectToAction("SaveOrder",
                            new { session_id = existingSession.Id });
                    }

                    if (existingSession.Status == "open" &&
                        !string.IsNullOrEmpty(existingSession.Url))
                    {
                        return Redirect(existingSession.Url);
                    }

                    return BadRequest(
                        "Payment session expired. Please start checkout again.");
                }

                var baseUrl = Request.Scheme + "://" +
                    Request.Host + Request.PathBase;

                var options = new SessionCreateOptions
                {
                    AllowedPaymentMethodTypes = new List<string>
            {
                "card"
            },

                    Mode = "payment",

                    ClientReferenceId = order.CheckoutToken,

                    LineItems = new List<SessionLineItemOptions>
            {
                new SessionLineItemOptions
                {
                    Quantity = 1,

                    PriceData =
                        new SessionLineItemPriceDataOptions
                        {
                            Currency = "cad",

                            UnitAmount =
                                (long)(order.OrderTotal * 100),

                            ProductData =
                                new SessionLineItemPriceDataProductDataOptions
                                {
                                    Name = "Retro Video Game Store Order"
                                }
                        }
                }
            },

                    SuccessUrl = baseUrl +
                        "/Shop/SaveOrder?session_id={CHECKOUT_SESSION_ID}",

                    CancelUrl = baseUrl + "/Shop/Cart"
                };

                var session = service.Create(
                    options,
                    new Stripe.RequestOptions
                    {
                        IdempotencyKey = order.CheckoutToken
                    });

                order.StripeSessionId = session.Id;

                _context.SaveChanges();

                if (string.IsNullOrEmpty(session.Url))
                {
                    return BadRequest("Payment URL was not created.");
                }

                return Redirect(session.Url);
            }
            catch (Stripe.StripeException)
            {
                TempData["Error"] = "Unable to start Stripe payment.";

                return RedirectToAction("Payment",
                    new { id = order.Id });
            }
        }

        // GET: Shop/SaveOrder
        [Authorize]
        public IActionResult SaveOrder(string session_id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(session_id))
            {
                return BadRequest();
            }

            var order = _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefault(o =>
                    o.StripeSessionId == session_id &&
                    o.CustomerId == userId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.IsPaid)
            {
                return RedirectToAction("OrderDetails",
                    new { id = order.Id });
            }

            var secretKey = _configuration["Stripe:SecretKey"];

            if (string.IsNullOrEmpty(secretKey) ||
                !secretKey.StartsWith("sk_test_"))
            {
                return BadRequest("Stripe test key is not configured.");
            }

            var service = new SessionService(
                new Stripe.StripeClient(secretKey));

            Stripe.Checkout.Session session;

            try
            {
                session = service.Get(session_id);
            }
            catch (Stripe.StripeException)
            {
                TempData["Error"] = "Unable to verify payment.";

                return RedirectToAction("Payment",
                    new { id = order.Id });
            }

            // Verify the payment with Stripe
            if (session.PaymentStatus != "paid" ||
                session.Livemode ||
                session.Currency != "cad" ||
                session.ClientReferenceId != order.CheckoutToken ||
                session.AmountTotal != (long)(order.OrderTotal * 100))
            {
                return BadRequest("Payment was not verified.");
            }

            using var transaction = _context.Database.BeginTransaction(
                System.Data.IsolationLevel.Serializable);

            _context.Entry(order).Reload();

            if (!order.IsPaid)
            {
                order.IsPaid = true;
                order.OrderDate = DateTime.Now;

                var cartItems = _context.Carts
                    .Where(c => c.CustomerId == order.CartCustomerId)
                    .ToList();

                foreach (var detail in order.OrderDetails)
                {
                    var item = cartItems.FirstOrDefault(c =>
                        c.ProductId == detail.ProductId);

                    if (item != null)
                    {
                        item.Quantity -= detail.Quantity;

                        if (item.Quantity <= 0)
                        {
                            _context.Carts.Remove(item);
                        }
                    }
                }

                _context.SaveChanges();
            }

            transaction.Commit();

            if (HttpContext.Session.GetString("CustomerId") ==
                order.CartCustomerId)
            {
                var itemCount = _context.Carts
                    .Where(c => c.CustomerId == order.CartCustomerId)
                    .Sum(c => c.Quantity);

                HttpContext.Session.SetInt32("ItemCount", itemCount);
            }

            return RedirectToAction("OrderDetails",
                new { id = order.Id });
        }

        // GET: Shop/Orders
        [Authorize]
        public IActionResult Orders()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var orders = _context.Orders.AsQueryable();

            if (!User.IsInRole("Administrator"))
            {
                orders = orders.Where(o => o.CustomerId == userId);
            }

            return View(orders
                .OrderByDescending(o => o.OrderDate)
                .ToList());
        }

        // GET: Shop/OrderDetails/5
        [Authorize]
        public IActionResult OrderDetails(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var isAdmin = User.IsInRole("Administrator");

            var order = _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefault(o =>
                    o.Id == id &&
                    (o.CustomerId == userId || isAdmin));

            if (order == null)
            {
                return NotFound();
            }

            if (!order.IsPaid)
            {
                return BadRequest("This order has not been paid.");
            }

            return View(order);
        }


        // GET: Shop/Cart
        public IActionResult Cart()
        {
            var customerId = GetCustomerId();

            var cartItems = _context.Carts
                .Include(c => c.Product)
                .Where(c => c.CustomerId == customerId)
                .ToList();

            // Count all items in the shopping cart
            var itemCount = cartItems.Sum(c => c.Quantity);

            HttpContext.Session.SetInt32(
                "ItemCount", itemCount);

            return View(cartItems);
        }

        // POST: Shop/UpdateCart
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateCart(int id, int Quantity)
        {
            var customerId = GetCustomerId();

            var cartItem = _context.Carts.FirstOrDefault(c =>
                c.Id == id &&
                c.CustomerId == customerId);

            if (cartItem == null)
            {
                return NotFound();
            }

            if (Quantity < 1 || Quantity > 99)
            {
                return BadRequest();
            }

            cartItem.Quantity = Quantity;

            _context.Update(cartItem);
            _context.SaveChanges();

            return RedirectToAction("Cart");
        }

        // POST: Shop/RemoveFromCart
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveFromCart(int id)
        {
            var customerId = GetCustomerId();

            var cartItem = _context.Carts.FirstOrDefault(c =>
                c.Id == id &&
                c.CustomerId == customerId);

            if (cartItem != null)
            {
                _context.Carts.Remove(cartItem);
                _context.SaveChanges();
            }

            return RedirectToAction("Cart");
        }

        // Generate a unique customer identifier
        private string GetCustomerId()
        {
            var customerId = HttpContext.Session
                .GetString("CustomerId");

            if (customerId == null)
            {
                customerId = Guid.NewGuid().ToString();

                HttpContext.Session.SetString(
                    "CustomerId", customerId);
            }

            return customerId;
        }

        // GET: Shop/Checkout
        [Authorize]
        public IActionResult Checkout()
        {
            var customerId = GetCustomerId();

            var cartItems = _context.Carts
                .Where(c => c.CustomerId == customerId)
                .ToList();

            if (!cartItems.Any())
            {
                return RedirectToAction("Cart");
            }

            ViewBag.Total = cartItems.Sum(c =>
                c.Quantity * c.Price);

            return View(new Order());
        }

        // POST: Shop/Checkout
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Checkout(
            [Bind("FirstName,LastName,Address,City,Province,PostalCode,Phone")]
    Order order)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (userId == null)
            {
                return Challenge();
            }

            var customerId = GetCustomerId();

            var cartItems = _context.Carts
                .Include(c => c.Product)
                .Where(c => c.CustomerId == customerId)
                .ToList();

            if (!cartItems.Any())
            {
                return RedirectToAction("Cart");
            }

            ViewBag.Total = cartItems.Sum(c =>
                c.Quantity * c.Price);

            if (ModelState.IsValid)
            {
                order.OrderDate = DateTime.Now;
                order.CustomerId = userId;
                order.CartCustomerId = customerId;

                order.OrderTotal = cartItems.Sum(c =>
                    c.Quantity * c.Price);

                order.IsPaid = false;

                order.CheckoutToken = Guid.NewGuid().ToString();

                foreach (var item in cartItems)
                {
                    order.OrderDetails.Add(new OrderDetail
                    {
                        ProductId = item.ProductId,
                        ProductName = item.Product?.Name ?? "Game",
                        Quantity = item.Quantity,
                        Price = item.Price
                    });
                }

                _context.Orders.Add(order);
                _context.SaveChanges();

                HttpContext.Session.SetInt32("OrderId", order.Id);

                return RedirectToAction("Payment",
                    new { id = order.Id });
            }

            return View(order);
        }

        // GET: Shop/Payment
        [Authorize]
        public IActionResult Payment(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var order = _context.Orders
                .Include(o => o.OrderDetails)
                .FirstOrDefault(o =>
                    o.Id == id && o.CustomerId == userId);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

    }
}
