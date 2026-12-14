
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetroVideoGameStore.Data;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using RetroVideoGameStore.Models;

namespace RetroVideoGameStore.Controllers
{
    public class ShopController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ShopController(ApplicationDbContext context)
        {
            _context = context;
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
