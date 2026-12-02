using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;

public class CustomersController : Controller
{
    private readonly LibraryContext _context;

    public CustomersController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Customers
    public async Task<IActionResult> Index()
    {
        return View(await _context.Customer.ToListAsync());
    }

    // GET: Customers/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
            return NotFound();

        var customer = await _context.Customer
            .Include(c => c.Orders)
            .FirstOrDefaultAsync(c => c.CustomerID == id);

        if (customer == null)
            return NotFound();

        return View(customer);
    }

    // GET: Customers/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: Customers/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Name,Adress,BirthDate")] Customer customer)
    {
        ModelState.Remove(nameof(Customer.Orders));

        if (ModelState.IsValid)
        {
            _context.Add(customer);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        return View(customer);
    }

    // GET: Customers/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
            return NotFound();

        var customer = await _context.Customer.FindAsync(id);

        if (customer == null)
            return NotFound();

        return View(customer);
    }

    // POST: Customers/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int? id,
        [Bind("CustomerID,Name,Adress,BirthDate")] Customer customer)
    {
        if (id != customer.CustomerID)
            return NotFound();

        ModelState.Remove(nameof(Customer.Orders));

        if (ModelState.IsValid)
        {
            var existing = await _context.Customer.FindAsync(id);

            if (existing == null)
                return NotFound();

            existing.Name = customer.Name;
            existing.Adress = customer.Adress;
            existing.BirthDate = customer.BirthDate;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        return View(customer);
    }

    // GET: Customers/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
            return NotFound();

        var customer = await _context.Customer
            .FirstOrDefaultAsync(c => c.CustomerID == id);

        if (customer == null)
            return NotFound();

        return View(customer);
    }

    // POST: Customers/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null)
            return NotFound();

        var customer = await _context.Customer.FindAsync(id);

        if (customer == null)
            return NotFound();

        if (await _context.Order.AnyAsync(
            o => o.CustomerID == id))
        {
            ModelState.AddModelError(
                "", "Cititorul are comenzi asociate și nu poate fi șters.");

            return View("Delete", customer);
        }

        _context.Customer.Remove(customer);
        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}