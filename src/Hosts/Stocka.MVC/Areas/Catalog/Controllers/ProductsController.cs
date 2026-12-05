using Catalog.Contracts.DTOs.Product;
using Catalog.Contracts.Services;
using Catalog.Contracts.UseCases.ProductCases;
using Catalog.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Hosting;
using Stocka.MVC.Localization;
using Stocka.MVC.Models;
using System.Diagnostics;

namespace Stocka.MVC.Areas.Catalog.Controllers
{
    [Area("Catalog")]
    [Route("[area]/[controller]")]
    [Authorize(Roles = "Owner")]
    public class ProductsController : Controller
    {
        private readonly ICatalogServices _catalogServices;
        private readonly IWebHostEnvironment _environment;

        public ProductsController(ICatalogServices catalogServices, IWebHostEnvironment environment)
        {
            _catalogServices = catalogServices;
            _environment = environment;
        }

        // GET: /Catalog/Products  or /Catalog/Products/Index
        // UseCase: ListProducts
        [HttpGet("")]
        [HttpGet("Index")]
        public async Task<IActionResult> Index()
        {
            ViewBag.Title = (Loc.IsEn ? "Products" : "المنتجات");
            var products = await _catalogServices.ListProductsAsync();

            if (products == null || !products.Any())
            {
                products = new List<ProductDto>();
                ViewBag.Status = "No Data";
            }

            return View(products);
        }

        // GET: /Catalog/Products/Details/{id}
        // UseCase: RetrieveProduct
        [HttpGet("Details/{id:guid}")]
        public async Task<IActionResult> Details(Guid id)
        {
            if (id == Guid.Empty)
                return Error();

            try
            {
                ViewBag.Title = (Loc.IsEn ? "Product details" : "تفاصيل المنتج");
                var product = await _catalogServices.RetrieveProductAsync(id);
                return View(product);
            }
            catch (Exception ex) when (ex is KeyNotFoundException or AggregateException)
            {
                return RedirectToAction(nameof(Handler), new
                {
                    HandlerText = (Loc.IsEn ? "We're sorry, but the product you're looking for isn't available right now. It might have been moved, deleted, or the link could be incorrect." : "نعتذر، لكن المنتج الذي تبحث عنه غير متاح حالياً. ربما تم نقله أو حذفه أو أن الرابط غير صحيح."),
                    Title = (Loc.IsEn ? "Product not found" : "المنتج غير موجود")
                });
            }
        }

        // GET: /Catalog/Products/SearchByName?name=...
        // UseCase: RetrieveProductByName
        [HttpGet("SearchByName")]
        public async Task<IActionResult> SearchByName(string? name)
        {
            ViewBag.Title = (Loc.IsEn ? "Search product" : "بحث عن منتج");
            if (string.IsNullOrWhiteSpace(name))
                return View(null);

            try
            {
                var product = await _catalogServices.RetrieveProductByNameAsync(name);
                return View(product);
            }
            catch (KeyNotFoundException ex)
            {
                ViewBag.NotFound = ex.Message;
                return View(null);
            }
            catch (ArgumentException ex)
            {
                ViewBag.Error = ex.Message;
                return View(null);
            }
        }

        // GET: /Catalog/Products/Create
        // UseCase: RegisterProductCommand (GET)
        [HttpGet("Create")]
        public async Task<IActionResult> Create()
        {
            await PopulateCategoriesAsync();
            ViewBag.Title = (Loc.IsEn ? "Create product" : "إنشاء منتج");
            return View(new RegisterProductCommand());
        }

        // POST: /Catalog/Products/Create
        // UseCase: RegisterProductCommand
        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RegisterProductCommand command, IFormFile? image)
        {
            ValidateImage(image);

            if (!ModelState.IsValid)
            {
                await PopulateCategoriesAsync();
                return View(command);
            }

            try
            {
                if (image is not null && image.Length > 0)
                    command = command with { ImageFile = image.OpenReadStream() };

                var createdProduct = await _catalogServices.RegisterProductAsync(command);
                if (createdProduct is null)
                {
                    await PopulateCategoriesAsync();
                    ModelState.AddModelError(string.Empty, (Loc.IsEn ? "Failed to create product." : "فشل إنشاء المنتج."));
                    return View(command);
                }

                TempData["Success"] = (Loc.IsEn ? $"Product '{createdProduct.Name}' created successfully." : $"تم إنشاء المنتج «{createdProduct.Name}» بنجاح.");
                return RedirectToAction(nameof(Details), new { id = createdProduct.Id });
            }
            catch (Exception ex) when (ex is ArgumentNullException || ex is ArgumentException || ex is ArgumentOutOfRangeException || ex is KeyNotFoundException)
            {
                await PopulateCategoriesAsync();
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(command);
            }
        }

        // GET: /Catalog/Products/Edit/{id}
        // UseCase: RetrieveProduct + UpdateProductCommand (GET - load existing)
        [HttpGet("Edit/{id:guid}")]
        public async Task<IActionResult> Edit(Guid id)
        {
            if (id == Guid.Empty)
                return Error();

            try
            {
                var product = await _catalogServices.RetrieveProductAsync(id);
                ViewBag.Title = (Loc.IsEn ? "Edit product" : "تعديل منتج");

                await PopulateCategoriesAsync();
                return View(new UpdateProductCommand
                {
                    ProductId = product.Id,
                    Name = product.Name,
                    CategoryId = product.CategoryId,
                    SellingPrice = product.Price,
                    Barcode = product.Barcode,
                    ImagePath = product.ImagePath
                });
            }
            catch (Exception ex) when (ex is KeyNotFoundException or AggregateException)
            {
                return RedirectToAction(nameof(Handler), new { HandlerText = (Loc.IsEn ? "Product not found." : "المنتج غير موجود."), Title = (Loc.IsEn ? "Not found" : "غير موجود") });
            }
        }

        // POST: /Catalog/Products/Edit
        // UseCase: UpdateProductCommand
        [HttpPost("Edit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UpdateProductCommand command, IFormFile? image)
        {
            ValidateImage(image);

            if (!ModelState.IsValid)
            {
                await PopulateCategoriesAsync();
                return View(command);
            }

            try
            {
                if (image is not null && image.Length > 0)
                    command = command with { ImageFile = image.OpenReadStream() };

                var result = await _catalogServices.UpdateProductAsync(command);
                TempData["Success"] = (Loc.IsEn ? $"Product '{result.Name}' updated successfully." : $"تم تحديث المنتج «{result.Name}» بنجاح.");
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            catch (KeyNotFoundException ex)
            {
                await PopulateCategoriesAsync();
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(command);
            }
            catch (ArgumentException ex)
            {
                await PopulateCategoriesAsync();
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(command);
            }
        }

        // POST: /Catalog/Products/Activate/{id}
        // UseCase: ActivateProductCommand
        [HttpPost("Activate/{id:guid}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Activate(Guid id)
        {
            if (id == Guid.Empty)
            {
                TempData["Error"] = (Loc.IsEn ? "Product ID is required." : "معرّف المنتج مطلوب.");
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var result = await _catalogServices.ActivateProductAsync(new ActivateProductCommand(id));
                TempData["Success"] = (Loc.IsEn ? $"Product '{result.Name}' activated." : $"تم تفعيل المنتج «{result.Name}».");
            }
            catch (Exception ex) when (ex is KeyNotFoundException || ex is ArgumentException)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /Catalog/Products/Deactivate/{id}
        // UseCase: DeactivateProductCommand
        [HttpPost("Deactivate/{id:guid}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(Guid id)
        {
            if (id == Guid.Empty)
            {
                TempData["Error"] = (Loc.IsEn ? "Product ID is required." : "معرّف المنتج مطلوب.");
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var result = await _catalogServices.DeactivateProductAsync(new DeactivateProductCommand(id));
                TempData["Success"] = (Loc.IsEn ? $"Product '{result.Name}' deactivated." : $"تم إيقاف المنتج «{result.Name}».");
            }
            catch (Exception ex) when (ex is KeyNotFoundException || ex is ArgumentException)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: /Catalog/Products/Image/{productId}
        // Serves the stored image (local disk or S3) or the fixed placeholder when the product has none.
        [HttpGet("Image/{productId:guid}")]
        public async Task<IActionResult> GetProductImage(Guid productId, CancellationToken cancellationToken)
        {
            if (productId == Guid.Empty)
                return BadRequest("Product ID is required.");

            Stream? imageStream;
            try
            {
                imageStream = await _catalogServices.GetProductImageAsync(productId, cancellationToken);
            }
            catch (FileNotFoundException)
            {
                imageStream = null;
            }

            if (imageStream is null)
                return PlaceholderImage();

            await using (imageStream)
            {
                var buffer = new MemoryStream();
                await imageStream.CopyToAsync(buffer, cancellationToken);
                buffer.Position = 0;

                var contentType = ImageContentType.Detect(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, ImageContentType.HeaderLength)));
                if (contentType == ImageContentType.Fallback)
                    return PlaceholderImage();

                return File(buffer, contentType);
            }
        }

        [HttpGet("Handler")]
        public IActionResult Handler(string handlerText, string title)
        {
            ViewBag.Title = title;
            return View(handlerText);
        }

        [HttpGet("Error")]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        private IActionResult PlaceholderImage()
        {
            var path = Path.Combine(_environment.WebRootPath, "images", "products", "placeholder.svg");
            return PhysicalFile(path, "image/svg+xml");
        }

        private async Task PopulateCategoriesAsync()
        {
            try
            {
                var categories = await _catalogServices.ListCategoriesAsync();
                ViewBag.Categories = new SelectList(categories, "Id", "Name");
            }
            catch
            {
                ViewBag.Categories = new SelectList(Enumerable.Empty<object>(), "Id", "Name");
            }
        }

        // Allowed product image types and size cap (shared by Create and Edit).
        private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif", ".svg" };
        private const long MaxImageBytes = 5 * 1024 * 1024; // 5 MB

        private void ValidateImage(IFormFile? image)
        {
            if (image is null || image.Length == 0)
                return; // image is optional

            var extension = Path.GetExtension(image.FileName).ToLowerInvariant();
            if (!AllowedImageExtensions.Contains(extension))
            {
                ModelState.AddModelError("image", Loc.IsEn
                    ? "Unsupported image type. Use JPG, PNG, WEBP, GIF, or SVG."
                    : "نوع الصورة غير مدعوم. استخدم JPG أو PNG أو WEBP أو GIF أو SVG.");
            }

            if (image.Length > MaxImageBytes)
            {
                ModelState.AddModelError("image", Loc.IsEn
                    ? "Image is too large. Maximum size is 5 MB."
                    : "حجم الصورة كبير جداً. الحد الأقصى 5 ميجابايت.");
            }
        }
    }
}
