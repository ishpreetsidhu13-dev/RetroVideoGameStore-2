
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using RetroVideoGameStore.Data;
using RetroVideoGameStore.Models;

[Authorize(Roles = "Administrator")]
public class ProductsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ProductsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET: Products
    public async Task<IActionResult> Index()
    {
        return View(await _context.Products
            .Include(p => p.Category)
            .OrderBy(p => p.Name)
            .ToListAsync());
    }

    // GET: Products/Details/5
    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var product = await _context.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (product == null)
        {
            return NotFound();
        }

        return View(product);
    }

    // GET: Products/Create
    public IActionResult Create()
    {
        ViewData["CategoryId"] = new SelectList(
            _context.Categories.OrderBy(c => c.Name),
            "Id", "Name");

        return View();
    }

    // POST: Products/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Id,Name,Price,CategoryId,Description")] Product product,
        IFormFile? Photo)
    {
        if (Photo != null && !ValidPhoto(Photo))
        {
            ModelState.AddModelError(
                "Photo", "Please select a valid image.");
        }

        if (!await _context.Categories.AnyAsync(
            c => c.Id == product.CategoryId))
        {
            ModelState.AddModelError(
                "CategoryId", "Please select a valid category.");
        }

        if (ModelState.IsValid)
        {
            if (Photo != null && Photo.Length > 0)
            {
                product.Photo = await SavePhoto(Photo);
            }

            _context.Add(product);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        ViewData["CategoryId"] = new SelectList(
            _context.Categories.OrderBy(c => c.Name),
            "Id", "Name", product.CategoryId);

        return View(product);
    }

    // GET: Products/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var product = await _context.Products.FindAsync(id);

        if (product == null)
        {
            return NotFound();
        }

        ViewData["CategoryId"] = new SelectList(
            _context.Categories.OrderBy(c => c.Name),
            "Id", "Name", product.CategoryId);

        return View(product);
    }

    // POST: Products/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("Id,Name,Price,CategoryId,Description")] Product product,
        IFormFile? Photo)
    {
        if (id != product.Id)
        {
            return NotFound();
        }

        var existingProduct = await _context.Products.FindAsync(id);

        if (existingProduct == null)
        {
            return NotFound();
        }

        if (Photo != null && !ValidPhoto(Photo))
        {
            ModelState.AddModelError(
                "Photo", "Please select a valid image.");
        }

        if (!await _context.Categories.AnyAsync(
            c => c.Id == product.CategoryId))
        {
            ModelState.AddModelError(
                "CategoryId", "Please select a valid category.");
        }

        if (ModelState.IsValid)
        {
            existingProduct.Name = product.Name;
            existingProduct.Price = product.Price;
            existingProduct.CategoryId = product.CategoryId;
            existingProduct.Description = product.Description;

            // Process a new image only when one is selected
            if (Photo != null && Photo.Length > 0)
            {
                existingProduct.Photo = await SavePhoto(Photo);
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        product.Photo = existingProduct.Photo;

        ViewData["CategoryId"] = new SelectList(
            _context.Categories.OrderBy(c => c.Name),
            "Id", "Name", product.CategoryId);

        return View(product);
    }

    // GET: Products/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var product = await _context.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (product == null)
        {
            return NotFound();
        }

        return View(product);
    }

    // POST: Products/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var product = await _context.Products.FindAsync(id);

        if (product != null)
        {
            _context.Products.Remove(product);
        }

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    // Validate uploaded image
    private bool ValidPhoto(IFormFile photo)
    {
        var extension = Path.GetExtension(photo.FileName)
            .ToLowerInvariant();

        return photo.Length > 0 &&
               photo.Length <= 5 * 1024 * 1024 &&
               (extension == ".jpg" ||
                extension == ".jpeg" ||
                extension == ".png" ||
                extension == ".webp");
    }

    // Process and save uploaded image
    private async Task<string> SavePhoto(IFormFile photo)
    {
        var fileName = Guid.NewGuid() +
            Path.GetExtension(photo.FileName);

        var uploadFolder = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "img",
            "product-uploads");

        Directory.CreateDirectory(uploadFolder);

        var uploadPath = Path.Combine(uploadFolder, fileName);

        using var stream = new FileStream(
            uploadPath, FileMode.Create);

        await photo.CopyToAsync(stream);

        return fileName;
    }
}
