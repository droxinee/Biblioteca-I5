using Biblioteca.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

public class OrdersController : Controller
{
    private readonly LibraryContext _context;

    public OrdersController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Orders
    public async Task<IActionResult> Index(int? customerId)
    {
        ViewData["CustomerID"] = new SelectList(
            _context.Customer, "CustomerID", "Name", customerId);

        var orders = _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsQueryable();

        if (customerId.HasValue)
            orders = orders.Where(o => o.CustomerID == customerId);

        return View(await orders
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync());
    }

    // GET: Orders/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
            return NotFound();

        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .FirstOrDefaultAsync(o => o.OrderID == id);

        if (order == null)
            return NotFound();

        return View(order);
    }

    // GET: Orders/Create
    public IActionResult Create()
    {
        PopulateLists();

        return View(new Order
        {
            OrderDate = DateTime.Today
        });
    }

    // POST: Orders/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("CustomerID,BookID,OrderDate")] Order order)
    {
        await ValidateOrder(order);

        if (ModelState.IsValid)
        {
            _context.Add(order);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        PopulateLists(order);
        return View(order);
    }

    // GET: Orders/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
            return NotFound();

        var order = await _context.Order.FindAsync(id);

        if (order == null)
            return NotFound();

        PopulateLists(order);

        return View(order);
    }

    // POST: Orders/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int? id,
        [Bind("OrderID,CustomerID,BookID,OrderDate")] Order order)
    {
        if (id != order.OrderID)
            return NotFound();

        await ValidateOrder(order);

        if (ModelState.IsValid)
        {
            var existing = await _context.Order.FindAsync(id);

            if (existing == null)
                return NotFound();

            existing.CustomerID = order.CustomerID;
            existing.BookID = order.BookID;
            existing.OrderDate = order.OrderDate;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        PopulateLists(order);
        return View(order);
    }

    // GET: Orders/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
            return NotFound();

        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .FirstOrDefaultAsync(o => o.OrderID == id);

        if (order == null)
            return NotFound();

        return View(order);
    }

    // POST: Orders/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null)
            return NotFound();

        var order = await _context.Order.FindAsync(id);

        if (order == null)
            return NotFound();

        _context.Order.Remove(order);
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    private void PopulateLists(Order? order = null)
    {
        ViewData["CustomerID"] = new SelectList(
            _context.Customer, "CustomerID", "Name",
            order?.CustomerID);

        ViewData["BookID"] = new SelectList(
            _context.Book, "ID", "Title",
            order?.BookID);
    }

    private async Task ValidateOrder(Order order)
    {
        ModelState.Remove(nameof(Order.Customer));
        ModelState.Remove(nameof(Order.Book));

        if (!await _context.Customer.AnyAsync(
            c => c.CustomerID == order.CustomerID))
        {
            ModelState.AddModelError(
                "CustomerID", "Cititor invalid.");
        }

        if (!await _context.Book.AnyAsync(
            b => b.ID == order.BookID))
        {
            ModelState.AddModelError(
                "BookID", "Carte invalidă.");
        }
    }
}